using System.Drawing.Imaging;
using System.Text.Json;

namespace LineCameraLab;

/// <summary>
/// The pictures the backend drew, as bitmaps for the map. The backend writes them to %TEMP%\LineCameraLab and hands
/// back their paths; it writes the same names again on the next run, so Clear drops what was read before.
/// </summary>
public sealed class Shots : IDisposable
{
    private readonly Dictionary<string, Bitmap> _read = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The names and paths of the last run's pictures, in the order the backend gave them.</summary>
    public IReadOnlyList<(string Name, string Path)> Pictures { get; private set; } = Array.Empty<(string, string)>();

    /// <summary>A run's pictures ({name: path}) take the place of the last run's: whoever shows one of those lets
    /// go of it first.</summary>
    public void Set(JsonElement pictures)
    {
        Dispose();
        Pictures = pictures.ValueKind == JsonValueKind.Object
            ? pictures.EnumerateObject().Select(p => (p.Name, p.Value.GetString() ?? "")).ToArray()
            : Array.Empty<(string, string)>();
    }

    /// <summary>One more picture of this run (drawn when it was asked for).</summary>
    public void Add(string name, string path) => Pictures = Pictures.Append((name, path)).ToArray();

    public string? PathOf(string name) => Pictures.FirstOrDefault(p => p.Name == name).Path;

    /// <summary>The picture is still one of these, not disposed: a read that finished after the pictures were replaced
    /// hands back one already gone.</summary>
    public bool Holds(Bitmap bmp) => _read.ContainsValue(bmp);

    /// <summary>The picture of that name, read off the UI thread the first time; null if there is none.</summary>
    public async Task<Bitmap?> GetAsync(string name)
    {
        string? path = PathOf(name);
        if (string.IsNullOrEmpty(path)) return null;
        if (_read.TryGetValue(path, out var bmp)) return bmp;
        bmp = await Task.Run(() => Read(path));
        if (_read.TryGetValue(path, out var other)) { bmp.Dispose(); return other; }    // read twice at once
        _read[path] = bmp;
        return bmp;
    }

    /// <summary>A picture as a premultiplied bitmap (the fastest for GDI+ to draw), the file not kept open.</summary>
    public static Bitmap Read(string path)
    {
        using var stream = new MemoryStream(File.ReadAllBytes(path));
        using var src = Image.FromStream(stream);
        var bmp = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppPArgb);
        using var g = Graphics.FromImage(bmp);
        g.DrawImage(src, new Rectangle(0, 0, src.Width, src.Height));
        return bmp;
    }

    /// <summary>Drops every picture; whoever shows one lets go of it first.</summary>
    public void Dispose()
    {
        foreach (var bmp in _read.Values) bmp.Dispose();
        _read.Clear();
        Pictures = Array.Empty<(string, string)>();
    }
}

/// <summary>
/// A row of radio buttons, one a picture of the stage shown (coarse, fine, before / after...): the one checked is on
/// the map. Radios share the bar, so WinForms keeps one checked; each is named "view.&lt;name&gt;" for automation.
/// </summary>
public sealed class ViewBar : FlowLayoutPanel
{
    private bool _filling;

    /// <summary>A view was picked (its name).</summary>
    public event Action<string>? ViewPicked;

    public ViewBar(int width)
    {
        Width = width;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        MaximumSize = new Size(width, 0);
        WrapContents = true;
        Margin = new Padding(0, 2, 0, 4);
    }

    public string? Selected => Controls.OfType<RadioButton>().FirstOrDefault(r => r.Checked)?.Tag as string;

    /// <summary>The views to choose from (name, text), the one named `pick` checked (else the first). Raises
    /// ViewPicked for it, as a click would.</summary>
    public void SetViews(IEnumerable<(string Name, string Text)> views, string? pick = null)
    {
        _filling = true;
        // a radio that takes the focus checks itself: disposing the focused one would hand it to the next
        if (ContainsFocus && FindForm() is { } form) form.ActiveControl = null;
        SuspendLayout();
        foreach (Control c in Controls.Cast<Control>().ToArray()) c.Dispose();
        Controls.Clear();
        foreach (var (name, text) in views)
        {
            var r = new NoirRadio
            {
                Text = text, Tag = name, Name = "view." + name, Margin = new Padding(0, 0, 6, 0),
                Width = TextRenderer.MeasureText(text, Noir.Bold).Width + 26,      // bold when checked: room for it
            };
            r.CheckedChanged += (_, _) => { if (r.Checked && !_filling) ViewPicked?.Invoke(name); };
            Controls.Add(r);
        }
        var radios = Controls.OfType<RadioButton>().ToList();
        var chosen = radios.FirstOrDefault(r => (string)r.Tag! == pick) ?? radios.FirstOrDefault();
        if (radios.Count == 1) radios[0].Visible = false;              // one picture: nothing to choose, just shown
        if (chosen is not null) chosen.Checked = true;
        ResumeLayout();
        _filling = false;
        if (chosen is not null) ViewPicked?.Invoke((string)chosen.Tag!);
    }
}

/// <summary>Reading the backend's JSON replies for the side panel.</summary>
public static class Reply
{
    public static string Str(this JsonElement e, string key) =>
        e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : "";

    public static int Int(this JsonElement e, string key) =>
        e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : 0;

    public static double Num(this JsonElement e, string key) =>
        e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : double.NaN;

    /// <summary>The value under key, if it is there and not null.</summary>
    public static JsonElement? Get(this JsonElement e, string key) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(key, out var v) && v.ValueKind != JsonValueKind.Null ? v : null;

    /// <summary>A transform as the aligner reports it: turn, scale and shift.</summary>
    public static string Transform(JsonElement? t) => t is { } v
        ? $"turn {v.Num("turn"):0.###}°, scale {v.Num("scale"):0.####}, shift ({v.Num("dx"):0.##}, {v.Num("dy"):0.##}) px"
        : "none";

    /// <summary>An alignment in lines: coarse, first fit, second pass, what was kept.</summary>
    public static string Alignment(JsonElement a)
    {
        string nl = Environment.NewLine;
        return $"coarse: {a.Int("coarseKept")}/{a.Int("coarseTried")} anchors kept, {Transform(a.Get("coarse"))}" + nl
            + $"first fit: {Transform(a.Get("firstFit"))}" + nl
            + $"second pass: {Transform(a.Get("secondFit"))}" + nl
            + $"final: {a.Int("used")}/{a.Int("tried")} anchors, residual {a.Num("residual"):0.00} px, score {a.Num("score"):0.000}";
    }
}
