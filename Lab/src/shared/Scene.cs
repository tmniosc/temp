using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace LineCameraLab;

/// <summary>One region of the picture as the UI holds it: its box and its own ink.</summary>
public sealed class SceneObject
{
    public required ObjInfo Info { get; init; }
    public required Rectangle Box { get; init; }
    public required byte[] Mask { get; init; }          // Box.Width x Box.Height, 255 = ink

    public bool IsInk(Point p)
    {
        int x = p.X - Box.X, y = p.Y - Box.Y;
        return x >= 0 && y >= 0 && x < Box.Width && y < Box.Height && Mask[y * Box.Width + x] != 0;
    }

    private Bitmap? _ink;

    /// <summary>The region's ink white on clear, cut to its box: the map tints it in a group's colour.</summary>
    public Bitmap InkBitmap => _ink ??= MakeInk();

    private Bitmap MakeInk()
    {
        int w = Box.Width, h = Box.Height;
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, bmp.PixelFormat);
        var row = new int[w];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++) row[x] = Mask[y * w + x] != 0 ? -1 : 0;       // -1: opaque white
            Marshal.Copy(row, 0, data.Scan0 + y * data.Stride, w);
        }
        bmp.UnlockBits(data);
        return bmp;
    }

    public void DisposeInk()
    {
        _ink?.Dispose();
        _ink = null;
    }
}

/// <summary>What the map shows: step 0 (the picture, grey), step 1 (the Otsu ink mask), the regions, or the
/// regions' ink coloured by group (and, with one picked, by how alike each is to it).</summary>
public enum Layer { Original, Ink, Regions, Groups }

/// <summary>
/// The loaded picture and its regions, and the pictures the map draws: the grey picture, the ink mask, and the
/// film darkened (the map colours each region's ink over it).
/// </summary>
public sealed class Scene : IDisposable
{
    // far apart in hue; regions past the twelfth reuse them
    private static readonly Color[] Palette =
    {
        Color.FromArgb(230, 80, 80), Color.FromArgb(80, 160, 245), Color.FromArgb(90, 200, 90),
        Color.FromArgb(240, 205, 60), Color.FromArgb(185, 100, 235), Color.FromArgb(60, 215, 215),
        Color.FromArgb(250, 140, 40), Color.FromArgb(240, 110, 180), Color.FromArgb(165, 215, 60),
        Color.FromArgb(150, 150, 255), Color.FromArgb(205, 165, 115), Color.FromArgb(120, 225, 175),
    };

    public static Color RegionColour(int index) => Palette[index % Palette.Length];

    public required LoadResult Info { get; init; }
    public required SceneObject[] Objects { get; init; }
    public int Width => Info.Width;
    public int Height => Info.Height;

    public Layer Shown { get; set; } = Layer.Regions;

    /// <summary>Regions deleted by hand (their ids): not drawn, not picked, not listed, not grouped or taught.</summary>
    public HashSet<int> Removed { get; } = new();

    /// <summary>The regions still there.</summary>
    public IEnumerable<SceneObject> Kept => Objects.Where(o => !Removed.Contains(o.Info.Id));

    private GroupResult? _groups;
    private int[] _groupOf = Array.Empty<int>();
    private int[] _index = Array.Empty<int>();             // region id -> row of the similarity matrix

    /// <summary>The regions grouped by how alike their pieces are (null until the backend is asked).</summary>
    public GroupResult? Groups
    {
        get => _groups;
        set
        {
            _groups = value;
            _groupOf = Enumerable.Repeat(-1, Objects.Length).ToArray();
            _index = Enumerable.Repeat(-1, Objects.Length).ToArray();
            if (value is null) return;
            for (int g = 0; g < value.Groups.Length; g++)
                foreach (int id in value.Groups[g]) if (id >= 0 && id < _groupOf.Length) _groupOf[id] = g;
            for (int i = 0; i < value.Ids.Length; i++)
                if (value.Ids[i] >= 0 && value.Ids[i] < _index.Length) _index[value.Ids[i]] = i;
        }
    }

    /// <summary>The group of a region, biggest first (-1 before grouping).</summary>
    public int GroupOf(int id) => id >= 0 && id < _groupOf.Length ? _groupOf[id] : -1;

    /// <summary>How many groups there are, a region like no other being a group of its own (0 before grouping).</summary>
    public int SharedGroups => _groups?.Groups.Length ?? 0;

    /// <summary>The pieces of a region, as the grouping saw them.</summary>
    public IEnumerable<PieceInfo> PiecesOf(int id) => _groups?.Pieces.Where(p => p.Region == id) ?? Enumerable.Empty<PieceInfo>();

    /// <summary>How alike two regions' pieces are (0 to 1), NaN before grouping.</summary>
    public double Similarity(int a, int b)
    {
        if (_groups is null || a < 0 || b < 0 || a >= _index.Length || b >= _index.Length) return double.NaN;
        int i = _index[a], j = _index[b];
        return i < 0 || j < 0 ? double.NaN : _groups.Sim[i][j];
    }

    /// <summary>The picture of the layer shown, drawn the first time it is asked for.</summary>
    public Bitmap? Picture => Shown switch
    {
        Layer.Original => _original ??= Grey(_gray),
        Layer.Ink => _inkPicture ??= Grey(_ink),
        _ => _regions ??= RegionsPicture(),                      // Regions and Groups: the map colours the ink
    };

    private byte[] _gray = Array.Empty<byte>();          // the picture, one byte a pixel (step 0)
    private byte[] _ink = Array.Empty<byte>();           // the Otsu ink mask, 255 = ink (step 1)
    private Bitmap? _original, _inkPicture, _regions;

    /// <summary>Decode the picture and the masks. Slow on a big frame: call it off the UI thread.</summary>
    public static Scene Build(LoadResult info)
    {
        var objects = info.Objects.Select(o => new SceneObject
        {
            Info = o,
            Box = new Rectangle(o.Box[0], o.Box[1], o.Box[2], o.Box[3]),
            Mask = DecodeMask(o.Mask, o.Box[2], o.Box[3]),
        }).ToArray();
        var scene = new Scene { Info = info, Objects = objects };
        scene.Groups = null;                                     // sizes the lookups to the regions
        scene._gray = ReadGray(info.Path, info.Width, info.Height);
        scene._ink = DecodeMask(info.InkMask, info.Width, info.Height);
        return scene;
    }

    /// <summary>The film at 35 %, ink dropped as specks grey, the ink of the regions left as film: the map draws it
    /// there in the region's or the group's colour.</summary>
    private Bitmap RegionsPicture()
    {
        var kept = new bool[Width * Height];
        foreach (var o in Kept)
            for (int y = 0; y < o.Box.Height; y++)
                for (int x = 0; x < o.Box.Width; x++)
                    if (o.Mask[y * o.Box.Width + x] != 0) kept[(o.Box.Y + y) * Width + o.Box.X + x] = true;
        var px = new byte[Width * Height * 4];
        for (int i = 0; i < _gray.Length; i++)
        {
            int v = !kept[i] && _ink[i] != 0 ? 110 : _gray[i] * 35 / 100;
            px[i * 4] = (byte)v; px[i * 4 + 1] = (byte)v; px[i * 4 + 2] = (byte)v; px[i * 4 + 3] = 255;
        }
        return ToBitmap(px);
    }

    /// <summary>A one-byte-a-pixel picture as a bitmap the map can draw.</summary>
    private Bitmap Grey(byte[] one)
    {
        var px = new byte[Width * Height * 4];
        for (int i = 0; i < one.Length; i++)
        {
            px[i * 4] = one[i]; px[i * 4 + 1] = one[i]; px[i * 4 + 2] = one[i]; px[i * 4 + 3] = 255;
        }
        return ToBitmap(px);
    }

    private Bitmap ToBitmap(byte[] px)
    {
        var bmp = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);   // PArgb draws fastest in GDI+
        var data = bmp.LockBits(new Rectangle(0, 0, Width, Height), ImageLockMode.WriteOnly, bmp.PixelFormat);
        for (int y = 0; y < Height; y++)
            Marshal.Copy(px, y * Width * 4, data.Scan0 + y * data.Stride, Width * 4);
        bmp.UnlockBits(data);
        return bmp;
    }

    /// <summary>The picture in grey, the way the backend reads it (luminance of the colours).</summary>
    private static byte[] ReadGray(string path, int width, int height)
    {
        using var src = new Bitmap(path);
        if (src.Width != width || src.Height != height)
            throw new InvalidOperationException($"the picture is {src.Width} x {src.Height}, the backend read {width} x {height}");
        var rgb = ReadArgb(src);
        var gray = new byte[width * height];
        for (int i = 0; i < gray.Length; i++)
            gray[i] = (byte)((rgb[i * 4 + 2] * 299 + rgb[i * 4 + 1] * 587 + rgb[i * 4] * 114) / 1000);
        return gray;
    }

    /// <summary>The colour of faint ink on a film's ink mask: ink by the film's own Otsu, not by the golden's.</summary>
    public static readonly Color FaintInk = Color.FromArgb(250, 140, 40);

    /// <summary>A film's picture for the map, and on its ink mask what the two thresholds make of it: Ink pixels are
    /// ink by the golden's threshold, Faint ones only by the film's own Otsu threshold (OwnThreshold).</summary>
    public sealed record FilmShot(Bitmap Picture, int OwnThreshold, long Ink, long Faint);

    /// <summary>Another film beside the golden, as the map draws it: in grey (step 0), or with ink true its ink by
    /// the golden's threshold and polarity (step 1 as teaching counts it, before the film is aligned: bright ink is
    /// above the threshold, dark ink at or below it, as golden.mask) white, and the ink its own Otsu threshold
    /// would count but the golden's does not orange: the print a faint film loses when taught. Slow on a big frame:
    /// off the UI thread.</summary>
    public static FilmShot FilmPicture(string path, int threshold, bool inkIsDark, bool ink)
    {
        using var stream = new MemoryStream(File.ReadAllBytes(path));          // the file is not kept open
        using var src = new Bitmap(stream);
        int w = src.Width, h = src.Height;
        var argb = ReadArgb(src);
        var grey = new byte[w * h];
        for (int i = 0; i < grey.Length; i++)
            grey[i] = (byte)((argb[i * 4 + 2] * 299 + argb[i * 4 + 1] * 587 + argb[i * 4] * 114) / 1000);
        int own = Otsu(grey);
        long inkPx = 0, faintPx = 0;
        var px = new byte[w * h * 4];
        for (int i = 0; i < grey.Length; i++)
        {
            int g = grey[i];
            byte r, gr, b;
            if (!ink) r = gr = b = (byte)g;
            else if (inkIsDark ? g <= threshold : g > threshold) { r = gr = b = 255; inkPx++; }
            else if (inkIsDark ? g <= own : g > own) { (r, gr, b) = (FaintInk.R, FaintInk.G, FaintInk.B); faintPx++; }
            else r = gr = b = 0;
            px[i * 4] = b; px[i * 4 + 1] = gr; px[i * 4 + 2] = r; px[i * 4 + 3] = 255;
        }
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        var data = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, bmp.PixelFormat);
        for (int y = 0; y < h; y++)
            Marshal.Copy(px, y * w * 4, data.Scan0 + y * data.Stride, w * 4);
        bmp.UnlockBits(data);
        return new FilmShot(bmp, own, inkPx, faintPx);
    }

    /// <summary>Otsu's threshold of a grey picture, as OpenCV gives it: the t that best splits the levels into
    /// 0..t and t+1..255 (largest between-class variance, the first one on a tie).</summary>
    public static int Otsu(byte[] grey)
    {
        var hist = new long[256];
        foreach (byte g in grey) hist[g]++;
        double total = grey.Length, sumAll = 0;
        for (int i = 0; i < 256; i++) sumAll += i * (double)hist[i];
        double w0 = 0, sum0 = 0, best = -1;
        int t = 0;
        for (int i = 0; i < 256; i++)
        {
            w0 += hist[i];
            sum0 += i * (double)hist[i];
            double w1 = total - w0;
            if (w0 == 0 || w1 == 0) continue;
            double m0 = sum0 / w0, m1 = (sumAll - sum0) / w1;
            double between = w0 * w1 * (m0 - m1) * (m0 - m1);
            if (between > best) { best = between; t = i; }
        }
        return t;
    }

    private static byte[] DecodeMask(string base64, int w, int h)
    {
        using var ms = new MemoryStream(Convert.FromBase64String(base64));
        using var bmp = new Bitmap(ms);
        if (bmp.Width != w || bmp.Height != h)
            throw new InvalidOperationException($"a mask is {bmp.Width} x {bmp.Height}, its box {w} x {h}");
        var argb = ReadArgb(bmp);
        var mask = new byte[w * h];
        for (int i = 0; i < mask.Length; i++) mask[i] = argb[i * 4 + 2] > 127 ? (byte)255 : (byte)0;
        return mask;
    }

    /// <summary>Any picture as tightly packed BGRA bytes (GDI+ converts grey and indexed PNGs on the way).</summary>
    private static byte[] ReadArgb(Bitmap bmp)
    {
        var data = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        var px = new byte[bmp.Width * bmp.Height * 4];
        for (int y = 0; y < bmp.Height; y++)
            Marshal.Copy(data.Scan0 + y * data.Stride, px, y * bmp.Width * 4, bmp.Width * 4);
        bmp.UnlockBits(data);
        return px;
    }

    /// <summary>Pictures go back to null, so a view still holding this scene draws nothing rather than a disposed bitmap.</summary>
    public void Dispose()
    {
        _original?.Dispose();
        _inkPicture?.Dispose();
        _regions?.Dispose();
        _original = _inkPicture = _regions = null;
        foreach (var o in Objects) o.DisposeInk();
    }
}
