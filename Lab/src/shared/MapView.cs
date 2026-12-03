using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace LineCameraLab;

/// <summary>
/// The map: the picture of the layer shown; over the Regions and Groups views, the ink of every region coloured
/// (nothing filled round it): in the Regions view one colour a region, the picked one white. A Shot (a picture the
/// backend drew: an alignment, a heat map, a defect card) is shown in place of all that, zoomed and panned the same.
/// Wheel zooms about the cursor, drag pans, a click picks an object, a double click fits the picture.
/// </summary>
public sealed class MapView : Control
{
    private Scene? _scene;
    private Bitmap? _shot;
    private Size _shotSize;                 // kept: the owner may dispose a shot before letting go of it
    private float _scale = 1f;
    private PointF _offset;                 // screen position of picture pixel (0, 0)
    private bool _fitted;                   // still showing the whole picture: refit when resized
    private Point _down, _last;
    private bool _dragging;

    private int _object = -1;
    private HashSet<int> _marked = new();                 // more regions picked (a list's Ctrl / Shift), drawn as the picked one

    /// <summary>Region id, -1 = none. Shaded stronger than the others.</summary>
    public int SelectedObject
    {
        get => _object;
        set { _object = value; Invalidate(); }
    }

    /// <summary>Regions picked together with the picked one (a list's Ctrl / Shift selection), drawn white too.</summary>
    public IEnumerable<int> Marked
    {
        get => _marked;
        set { _marked = new HashSet<int>(value); Invalidate(); }
    }
    public string Placeholder { get; set; } = "Starting Python worker...";   // shown while there is no picture

    /// <summary>Whether a click picks a region; off where the stage shown has nothing to do with regions.</summary>
    public bool Picking { get; set; } = true;

    /// <summary>A region was clicked (its id), or empty film (-1).</summary>
    public event Action<int>? ObjectClicked;

    /// <summary>A right click: drop the pick.</summary>
    public event Action? ClearClicked;

    public MapView()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        BackColor = Noir.Black;
    }

    public Scene? Scene
    {
        get => _scene;
        set
        {
            bool fresh = !ReferenceEquals(_scene, value);
            _scene = value;
            if (fresh && _shot is null) Fit();
            Invalidate();
        }
    }

    /// <summary>A picture shown in place of the scene, with no regions over it; null shows the scene again. The
    /// caller owns it. A picture of another size than the one shown is fitted; one of the same size keeps the zoom,
    /// so two steps can be compared at one place.</summary>
    public Bitmap? Shot
    {
        get => _shot;
        set
        {
            var before = Extent;
            _shot = value;
            _shotSize = value?.Size ?? Size.Empty;
            if (Extent != before) Fit();
            Invalidate();
        }
    }

    /// <summary>The size of what is drawn: the shot, else the scene.</summary>
    private Size Extent => _shot is not null ? _shotSize : _scene is null ? Size.Empty : new Size(_scene.Width, _scene.Height);

    public void Fit() => ZoomTo(new Rectangle(Point.Empty, Extent), fit: true);

    /// <summary>Show this part of the picture, with a margin round it.</summary>
    public void ZoomTo(Rectangle area, bool fit = false)
    {
        if (area.IsEmpty) return;
        if (ClientSize.Width < 20 || ClientSize.Height < 20)
        {
            _fitted |= fit;                                          // minimised: fitted once it has a size
            return;
        }
        if (!fit) area.Inflate(Math.Max(20, area.Width / 4), Math.Max(20, area.Height / 4));
        _scale = Math.Min((ClientSize.Width - 16f) / area.Width, (ClientSize.Height - 16f) / area.Height);
        _offset = new PointF(ClientSize.Width / 2f - (area.X + area.Width / 2f) * _scale,
                             ClientSize.Height / 2f - (area.Y + area.Height / 2f) * _scale);
        _fitted = fit;
        Invalidate();
    }

    private PointF ToScreen(float x, float y) => new(_offset.X + x * _scale, _offset.Y + y * _scale);
    private Point ToPicture(Point s) => new((int)Math.Floor((s.X - _offset.X) / _scale), (int)Math.Floor((s.Y - _offset.Y) / _scale));

    private RectangleF ToScreen(Rectangle r)
    {
        var p = ToScreen(r.X, r.Y);
        return new RectangleF(p.X, p.Y, r.Width * _scale, r.Height * _scale);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (_fitted) Fit();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        if ((_shot ?? _scene?.Picture) is not { } pic)
        {
            TextRenderer.DrawText(g, Placeholder, Font, ClientRectangle, Noir.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        // only the part of the picture that is on screen: a whole 8192 px frame per paint is slow in GDI+
        var tl = ToPicture(Point.Empty);
        var br = ToPicture(new Point(ClientSize.Width, ClientSize.Height));
        var src = Rectangle.Intersect(new Rectangle(0, 0, pic.Width, pic.Height),
                                      Rectangle.FromLTRB(tl.X - 1, tl.Y - 1, br.X + 2, br.Y + 2));
        if (!src.IsEmpty)
        {
            g.InterpolationMode = _scale >= 1 ? InterpolationMode.NearestNeighbor : InterpolationMode.Bilinear;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(pic, ToScreen(src), src, GraphicsUnit.Pixel);
        }
        g.PixelOffsetMode = PixelOffsetMode.Default;
        g.InterpolationMode = InterpolationMode.Default;

        if (_shot is not null || _scene is null)
        {
            // a shot is drawn as it is
        }
        else if (_scene.Shown == Layer.Regions)
        {
            // the ink of every region in its own colour, the picked one white
            using var tint = new ImageAttributes();
            for (int k = 0; k < _scene.Objects.Length; k++)
            {
                var o = _scene.Objects[k];
                if (_scene.Removed.Contains(o.Info.Id)) continue;
                DrawInk(g, o, o.Info.Id == _object || _marked.Contains(o.Info.Id) ? Noir.Head : Scene.RegionColour(k), tint);
            }
            g.PixelOffsetMode = PixelOffsetMode.Default;
            g.InterpolationMode = InterpolationMode.Default;
        }
        else if (_scene.Shown == Layer.Groups)
            PaintGroups(g);

        string zoom = $"{_scale * 100:0.#} %   ·   wheel: zoom, drag: pan, " + (_shot is null ? "click: pick, right click: clear, " : "")
            + "double click: fit";
        TextRenderer.DrawText(g, zoom, Font, new Point(8, ClientSize.Height - 22), Noir.Muted);
    }

    /// <summary>
    /// The Groups view: the ink itself coloured, nothing filled round it. Nothing picked: the ink of every group
    /// in the group's colour with its tag (G1, G2... biggest first; a region like no other is a group of its own).
    /// One picked: its ink
    /// white, every other region's ink on a heat map by how alike it is to the picked one (dark blue 0 to red 1),
    /// with the similarity on it. The colour bar is in the corner, picked or not.
    /// </summary>
    private void PaintGroups(Graphics g)
    {
        var scene = _scene!;
        if (scene.Groups is null) return;
        int shared = scene.SharedGroups;
        bool picked = _object >= 0 && _object < scene.Objects.Length;
        var tags = new List<(string Text, PointF At, Color Colour)>();
        using var tint = new ImageAttributes();
        foreach (var o in scene.Kept)
        {
            int id = o.Info.Id, group = scene.GroupOf(id);
            bool inGroup = group >= 0 && group < shared;
            Color colour = inGroup ? Scene.RegionColour(group) : Color.FromArgb(120, 120, 120);
            if (picked)
            {
                double s = scene.Similarity(_object, id);
                colour = id == _object ? Noir.Head : double.IsNaN(s) ? Color.FromArgb(70, 70, 70) : Heat(s);
            }

            DrawInk(g, o, colour, tint);

            var at = ToScreen(o.Box.X, o.Box.Y);
            if (picked && id != _object)
                tags.Add(($"{scene.Similarity(_object, id):0.00}", at, colour));
            else if (inGroup)
                tags.Add(($"G{group + 1}", at, Scene.RegionColour(group)));
        }
        g.PixelOffsetMode = PixelOffsetMode.Default;
        g.InterpolationMode = InterpolationMode.Default;

        // the tags last, so no region is shaded over them: black card, coloured text
        foreach (var (text, at, colour) in tags)
        {
            var size = TextRenderer.MeasureText(g, text, Noir.Small);
            var r = new Rectangle((int)at.X, (int)at.Y - size.Height - 1, size.Width, size.Height);
            using (var back = new SolidBrush(Color.FromArgb(200, Noir.Black))) g.FillRectangle(back, r);
            TextRenderer.DrawText(g, text, Noir.Small, r, colour, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        // always there in this view, so the scale is known before a region is clicked
        HeatLegend(g, picked ? $"similarity to #{_object}" : "similarity: click a region");
    }

    /// <summary>A region's own ink in a colour, where it lies in the picture (skipped when off screen).</summary>
    private void DrawInk(Graphics g, SceneObject o, Color colour, ImageAttributes tint)
    {
        var dest = ToScreen(o.Box);
        if (!dest.IntersectsWith(new RectangleF(0, 0, ClientSize.Width, ClientSize.Height))) return;
        g.InterpolationMode = _scale >= 1 ? InterpolationMode.NearestNeighbor : InterpolationMode.Bilinear;
        g.PixelOffsetMode = PixelOffsetMode.Half;                    // as the picture under it, so the two line up
        // the white ink times the colour: a colour matrix scales R, G, B
        tint.SetColorMatrix(new ColorMatrix(new[]
        {
            new[] { colour.R / 255f, 0, 0, 0, 0 },
            new[] { 0, colour.G / 255f, 0, 0, 0 },
            new[] { 0, 0, colour.B / 255f, 0, 0 },
            new[] { 0f, 0, 0, 1, 0 },
            new[] { 0f, 0, 0, 0, 1 },
        }));
        var corners = new[] { dest.Location, new PointF(dest.Right, dest.Top), new PointF(dest.Left, dest.Bottom) };
        g.DrawImage(o.InkBitmap, corners, new RectangleF(0, 0, o.Box.Width, o.Box.Height), GraphicsUnit.Pixel, tint);
    }

    // a turbo-like heat map, with a dark blue start that still shows on the black film
    private static readonly (float At, Color Colour)[] HeatStops =
    {
        (0.00f, Color.FromArgb(40, 50, 140)), (0.25f, Color.FromArgb(40, 140, 250)), (0.45f, Color.FromArgb(30, 220, 180)),
        (0.65f, Color.FromArgb(170, 245, 60)), (0.82f, Color.FromArgb(250, 185, 40)), (1.00f, Color.FromArgb(235, 45, 30)),
    };

    /// <summary>The heat map colour of a value 0..1: dark blue, blue, cyan, green, yellow, red.</summary>
    public static Color Heat(double value)
    {
        float v = (float)Math.Clamp(value, 0, 1);
        for (int i = 1; i < HeatStops.Length; i++)
        {
            var (a, ca) = HeatStops[i - 1];
            var (b, cb) = HeatStops[i];
            if (v > b) continue;
            float f = (v - a) / (b - a);
            return Color.FromArgb((int)(ca.R + (cb.R - ca.R) * f), (int)(ca.G + (cb.G - ca.G) * f), (int)(ca.B + (cb.B - ca.B) * f));
        }
        return HeatStops[^1].Colour;
    }

    /// <summary>The colour bar of the heat map, bottom right above the footer: 0 to 1 with its title.</summary>
    private void HeatLegend(Graphics g, string title)
    {
        const int w = 220, h = 10;
        int x = ClientSize.Width - w - 16, y = ClientSize.Height - 46;
        using (var back = new SolidBrush(Color.FromArgb(210, Noir.Black)))
            g.FillRectangle(back, x - 8, y - 22, w + 16, h + 42);
        for (int i = 0; i < w; i++)
            using (var pen = new Pen(Heat(i / (double)(w - 1))))
                g.DrawLine(pen, x + i, y, x + i, y + h);
        using (var edge = new Pen(Noir.LineStrong)) g.DrawRectangle(edge, x - 1, y - 1, w + 1, h + 1);
        TextRenderer.DrawText(g, title, Noir.Small, new Point(x - 2, y - 19), Noir.Text);
        TextRenderer.DrawText(g, "0", Noir.Small, new Point(x - 2, y + h + 2), Noir.Muted);
        TextRenderer.DrawText(g, "0.5", Noir.Small, new Point(x + w / 2 - 9, y + h + 2), Noir.Muted);
        TextRenderer.DrawText(g, "1", Noir.Small, new Point(x + w - 8, y + h + 2), Noir.Muted);
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (Extent.IsEmpty) return;
        float f = e.Delta > 0 ? 1.25f : 0.8f;
        float next = Math.Clamp(_scale * f, 0.02f, 40f);
        // keep the picture pixel under the cursor where it is
        _offset = new PointF(e.X - (e.X - _offset.X) * next / _scale, e.Y - (e.Y - _offset.Y) * next / _scale);
        _scale = next;
        _fitted = false;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        Focus();
        _down = _last = e.Location;
        _dragging = false;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        if (!_dragging && Math.Abs(e.X - _down.X) + Math.Abs(e.Y - _down.Y) > 4) _dragging = true;
        if (!_dragging) return;
        _offset = new PointF(_offset.X + e.X - _last.X, _offset.Y + e.Y - _last.Y);
        _last = e.Location;
        _fitted = false;
        Invalidate();
    }

    /// <summary>What a click does (automation calls it too): a left click on region id (-1: empty film), or a
    /// right click when clear is true. The form's handlers run as for the mouse.</summary>
    public void PerformPick(int id, bool clear = false)
    {
        if (clear) ClearClicked?.Invoke();
        else if (_scene is not null && Picking) ObjectClicked?.Invoke(id);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && !_dragging && _scene is not null && _shot is null && Picking) ObjectClicked?.Invoke(HitTest(e.Location));
        if (e.Button == MouseButtons.Right) ClearClicked?.Invoke();
        _dragging = false;
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e) => Fit();

    /// <summary>The region under the cursor: one whose ink is hit first, else the smallest box round the point
    /// (with a few screen pixels of slack, so a one pixel trace can be clicked when zoomed out).</summary>
    private int HitTest(Point screen)
    {
        var p = ToPicture(screen);
        var ink = _scene!.Kept.FirstOrDefault(o => o.IsInk(p));
        if (ink is not null) return ink.Info.Id;
        int slack = (int)Math.Ceiling(4 / _scale);
        return _scene.Kept
            .Where(o => Rectangle.Inflate(o.Box, slack, slack).Contains(p))
            .OrderBy(o => o.Box.Width * o.Box.Height)
            .Select(o => o.Info.Id).DefaultIfEmpty(-1).First();
    }
}
