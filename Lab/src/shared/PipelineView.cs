namespace LineCameraLab;

/// <summary>
/// The steps from the picture to the groups as a vertical pipeline: one box a stage, top to bottom.
/// Click a stage to show it on the map; the shown one is a white card with black text (the docs' card-head).
/// </summary>
public sealed class PipelineView : Control
{
    private const int BoxH = 44, Gap = 6;

    private readonly List<(string Title, string Detail)> _stages = new();
    private int _selected;
    private int _hover = -1;

    /// <summary>A stage was clicked (its index).</summary>
    public event Action<int>? StageClicked;

    public PipelineView()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Noir.Panel;
        Cursor = Cursors.Hand;
    }

    public void AddStage(string title, string detail = "")
    {
        _stages.Add((title, detail));
        Height = PreferredHeight;
        Invalidate();
    }

    /// <summary>Another set of stages in place of the ones shown (a window whose steps depend on what is picked),
    /// stage `selected` shown. Raises nothing: the caller shows what the stage holds.</summary>
    public void SetStages(IEnumerable<(string Title, string Detail)> stages, int selected = 0)
    {
        _stages.Clear();
        _stages.AddRange(stages);
        _selected = Math.Clamp(selected, 0, Math.Max(0, _stages.Count - 1));
        _hover = -1;
        Height = PreferredHeight;
        Invalidate();
    }

    public int PreferredHeight => _stages.Count * BoxH + Math.Max(0, _stages.Count - 1) * Gap + 2;

    public const int ColumnWidth = 236;

    /// <summary>The pipeline in a column of its own docked left of the map, under its heading; each of `parts` (a
    /// heading and its controls, at most ColumnWidth wide) below it. The pipeline and the parts share the height
    /// equally, each scrolling on its own when it overflows.</summary>
    public Panel InColumn(params (string Title, Control[] Body)[] parts) => InColumn(null, parts);

    /// <summary>As above, the height shared by `shares` (the pipeline's first, then each part's; equal when null).</summary>
    public Panel InColumn(float[]? shares, params (string Title, Control[] Body)[] parts)
    {
        Width = ColumnWidth;
        Margin = new Padding(0, 0, 0, 4);
        var all = new[] { ("Pipeline", new Control[] { this }) }.Concat(parts).ToArray();
        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = all.Length, BackColor = Noir.Panel, Padding = new Padding(0, 0, 0, 8),
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        float total = shares?.Sum() ?? all.Length;
        for (int i = 0; i < all.Length; i++)
        {
            var (title, body) = all[i];
            float share = shares is not null && i < shares.Length ? shares[i] : 1f;
            table.RowStyles.Add(new RowStyle(SizeType.Percent, 100f * share / total));
            var flow = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = new Padding(12, 4, 12, 4),
                Margin = new Padding(0),
                AutoScroll = true,
                BackColor = Noir.Panel,
            };
            flow.Controls.Add(Noir.CardHead(title, ColumnWidth));
            flow.Controls.AddRange(body);
            table.Controls.Add(flow);
        }
        var column = new Panel { Dock = DockStyle.Left, Width = ColumnWidth + 25, BackColor = Noir.Panel };
        column.Controls.Add(new Panel { Dock = DockStyle.Right, Width = 1, BackColor = Noir.LineStrong });   // the line before the map
        column.Controls.Add(table);
        table.BringToFront();                                         // the fill docks last, in the room left
        Noir.Apply(column);
        return column;
    }

    public void SetDetail(int stage, string detail)
    {
        _stages[stage] = (_stages[stage].Title, detail);
        Invalidate();
    }

    public int Selected
    {
        get => _selected;
        set { _selected = value; Invalidate(); }
    }

    private Rectangle Box(int i) => new(0, i * (BoxH + Gap), ClientSize.Width - 1, BoxH);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        using var title = new Font("Segoe UI Semibold", 9.5f);
        using var detail = new Font("Segoe UI", 8.5f);
        for (int i = 0; i < _stages.Count; i++)
        {
            var r = Box(i);
            bool on = i == _selected, hover = i == _hover && !on;
            using (var fill = new SolidBrush(on ? Noir.Paper : Noir.Black)) g.FillRectangle(fill, r);
            using (var edge = new Pen(on ? Noir.Paper : hover ? Noir.Head : Noir.LineStrong)) g.DrawRectangle(edge, r);
            // a marker bar on the left of every stage, solid on the one shown
            using (var bar = new SolidBrush(on ? Noir.Black : Noir.LineStrong)) g.FillRectangle(bar, r.X + 1, r.Y + 1, 4, r.Height - 1);
            TextRenderer.DrawText(g, _stages[i].Title.ToUpperInvariant(), title, new Rectangle(r.X + 14, r.Y + 4, r.Width - 20, 20),
                on ? Noir.Black : Noir.Head, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, _stages[i].Detail, detail, new Rectangle(r.X + 14, r.Y + 23, r.Width - 20, 18),
                on ? ColorTranslator.FromHtml("#3a3a3a") : Noir.Muted, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        }
    }

    private int StageAt(Point p)
    {
        for (int i = 0; i < _stages.Count; i++)
            if (Box(i).Contains(p)) return i;
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int h = StageAt(e.Location);
        if (h == _hover) return;
        _hover = h;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = -1;
        Invalidate();
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        int i = StageAt(e.Location);
        if (i < 0 || e.Button != MouseButtons.Left) return;
        PerformStageClick(i);
    }

    /// <summary>What a click on stage i does (automation calls it too): select it and raise StageClicked.</summary>
    public void PerformStageClick(int i)
    {
        if (i < 0 || i >= _stages.Count) throw new ArgumentOutOfRangeException(nameof(i), $"stage {i}: there are {_stages.Count}");
        Selected = i;
        StageClicked?.Invoke(i);
    }

    /// <summary>The stages as shown: title and detail line.</summary>
    public IEnumerable<(string Title, string Detail)> Stages => _stages;
}
