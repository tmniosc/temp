using System.Drawing.Drawing2D;
using System.Globalization;

namespace LineCameraLab;

/// <summary>
/// A number box in the noir theme: black field, thin grey border, two arrows drawn on the right (the system
/// NumericUpDown keeps its light grey buttons whatever its colours). Arrows, wheel and Up / Down keys step it.
/// </summary>
public sealed class NoirNumber : Control
{
    private const int ArrowW = 16;

    private readonly TextBox _box = new()
    {
        BorderStyle = BorderStyle.None,
        BackColor = Noir.Black,
        ForeColor = Noir.Head,
        TextAlign = HorizontalAlignment.Left,
    };
    private decimal _value;
    private int _hover;                             // 0 none, 1 the up arrow, 2 the down arrow
    private bool _dim;

    public decimal Minimum { get; set; } = 0;
    public decimal Maximum { get; set; } = 100;
    public decimal Increment { get; set; } = 1;
    public int DecimalPlaces { get; set; }

    public event EventHandler? ValueChanged;

    public NoirNumber()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Noir.Black;
        Height = 24;
        Controls.Add(_box);
        _box.Leave += (_, _) => Commit();
        _box.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { Commit(); e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Up) { Step(+1); e.Handled = true; }
            else if (e.KeyCode == Keys.Down) { Step(-1); e.Handled = true; }
        };
        _box.MouseWheel += (_, e) => Step(Math.Sign(e.Delta));
        _box.GotFocus += (_, _) => Invalidate();
        _box.LostFocus += (_, _) => Invalidate();
        ShowValue();
    }

    public decimal Value
    {
        get => _value;
        set
        {
            var v = Math.Round(Math.Clamp(value, Minimum, Maximum), DecimalPlaces);
            bool changed = v != _value;
            _value = v;
            ShowValue();
            if (changed) ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Drawn faint: the option it belongs to is not the one chosen. It still takes input.</summary>
    public bool Dim
    {
        get => _dim;
        set
        {
            if (_dim == value) return;
            _dim = value;
            _box.ForeColor = value ? Noir.Faint : Noir.Head;
            Invalidate();
        }
    }

    private void ShowValue() => _box.Text = _value.ToString("F" + DecimalPlaces, CultureInfo.InvariantCulture);

    private void Step(int sign) => Value += sign * Increment;

    // typed text: taken when it parses, put back as it was when it does not
    private void Commit()
    {
        if (decimal.TryParse(_box.Text, NumberStyles.Number, CultureInfo.InvariantCulture, out var v)) Value = v;
        else ShowValue();
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        _box.Font = Font;
        _box.SetBounds(6, (Height - _box.PreferredHeight) / 2 + 1, Width - ArrowW - 9, _box.PreferredHeight);
    }

    private Rectangle Arrows => new(Width - ArrowW - 1, 1, ArrowW, Height - 2);

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Noir.Black);
        var a = Arrows;
        int mid = a.Y + a.Height / 2;
        using (var line = new Pen(Noir.Line)) g.DrawLine(line, a.X - 1, 1, a.X - 1, Height - 2);
        if (_hover > 0)
            using (var lit = new SolidBrush(Noir.Line))
                g.FillRectangle(lit, _hover == 1 ? new Rectangle(a.X, a.Y, a.Width, mid - a.Y) : new Rectangle(a.X, mid, a.Width, a.Bottom - mid));
        g.SmoothingMode = SmoothingMode.AntiAlias;
        int cx = a.X + a.Width / 2;
        var arrow = _dim ? Noir.LineStrong : Noir.Muted;
        using (var up = new SolidBrush(_hover == 1 ? Noir.Head : arrow))
            g.FillPolygon(up, new PointF[] { new(cx - 4, mid - 3), new(cx + 4, mid - 3), new(cx, mid - 7) });
        using (var down = new SolidBrush(_hover == 2 ? Noir.Head : arrow))
            g.FillPolygon(down, new PointF[] { new(cx - 4, mid + 3), new(cx + 4, mid + 3), new(cx, mid + 7) });
        g.SmoothingMode = SmoothingMode.Default;
        using var edge = new Pen(_box.Focused || _hover > 0 ? Noir.Muted : _dim ? Noir.Line : Noir.LineStrong);
        g.DrawRectangle(edge, 0, 0, Width - 1, Height - 1);
    }

    private int ArrowAt(Point p) => !Arrows.Contains(p) ? 0 : p.Y < Height / 2 ? 1 : 2;

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int h = ArrowAt(e.Location);
        if (h != _hover) { _hover = h; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = 0;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        int h = ArrowAt(e.Location);
        if (h == 0 || e.Button != MouseButtons.Left) return;
        Commit();
        Step(h == 1 ? +1 : -1);
    }

    protected override void OnMouseWheel(MouseEventArgs e) => Step(Math.Sign(e.Delta));
}

/// <summary>
/// A radio button in the noir theme: a grey ring, white with a white dot when chosen, the text white when chosen
/// and grey when not (the flat system radio draws a plain white disc).
/// </summary>
public sealed class NoirRadio : RadioButton
{
    private bool _hover;

    public NoirRadio()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        Cursor = Cursors.Hand;
        Height = 24;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnCheckedChanged(EventArgs e) { Invalidate(); base.OnCheckedChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Noir.Panel);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        const int d = 12;
        var ring = new Rectangle(1, (Height - d) / 2, d, d);
        using (var pen = new Pen(Checked || _hover ? Noir.Head : Noir.Muted, 1.2f)) g.DrawEllipse(pen, ring);
        if (Checked)
            using (var dot = new SolidBrush(Noir.Head)) g.FillEllipse(dot, ring.X + 3, ring.Y + 3, d - 6, d - 6);
        g.SmoothingMode = SmoothingMode.Default;
        TextRenderer.DrawText(g, Text, Checked ? Noir.Bold : Noir.Body, new Rectangle(d + 8, 0, Width - d - 8, Height),
            Checked || _hover ? Noir.Head : Noir.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
    }
}
