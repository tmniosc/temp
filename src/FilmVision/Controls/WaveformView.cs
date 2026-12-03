using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace FilmVision.Controls;

/// <summary>
/// The camera's input lines as square waves over the last seconds, the newest on the right, like an oscilloscope:
/// one row a line (HIGH up, LOW down, grey where it could not be read) and a row for the belt speed. Fed with the
/// Manual page's polls (every 50 ms) and, for the sensor line, with the camera's own edge events, which land at
/// the moment they happened. Everything is called on the UI thread.
/// </summary>
public sealed class WaveformView : FrameworkElement
{
    /// <summary>How much time the picture spans: ten divisions, from 1 s to 2 ms a division.</summary>
    public double WindowSeconds => Spans[_zoom];

    private static readonly double[] Spans = { 10, 5, 2, 1, 0.5, 0.2, 0.1, 0.05, 0.02 };
    private const double KeptSeconds = 11;                             // the widest span and a little: zooming out shows the past
    private int _zoom;
    private bool _stopped;
    private DateTime _stoppedAt;

    /// <summary>Stopped, the picture holds what it showed (nothing added, nothing dropped); zooming still works on it.</summary>
    public bool Stopped
    {
        get => _stopped;
        set
        {
            if (value == _stopped) return;
            _stopped = value;
            _stoppedAt = DateTime.Now;
            InvalidateVisual();
        }
    }

    /// <summary>One step in (+1, less time across) or out (-1); returns the new time per division as text.</summary>
    public string Zoom(int step)
    {
        _zoom = Math.Clamp(_zoom + step, 0, Spans.Length - 1);
        InvalidateVisual();
        return Time(WindowSeconds / 10) + " / div";
    }

    private static string Time(double s) =>
        s >= 1 ? $"{s:0.##} s" : $"{s * 1000:0.##} ms";

    private static readonly string[] Lines = { "Line0", "Line1", "Line3", "Line4" };
    private readonly Dictionary<string, List<(DateTime T, bool? High)>> _levels = Lines.ToDictionary(l => l, _ => new List<(DateTime, bool?)>());
    private readonly List<(DateTime T, double MmS)> _speed = new();
    private readonly Dictionary<string, string> _labels = Lines.ToDictionary(l => l, l => l);

    private static readonly Brush Back = Freeze(new SolidColorBrush(Color.FromRgb(0x12, 0x16, 0x1C)));
    private static readonly Pen Grid = Freeze(new Pen(Freeze(new SolidColorBrush(Color.FromRgb(0x2A, 0x31, 0x3B))), 1));
    private static readonly Pen HighPen = Freeze(new Pen(Freeze(new SolidColorBrush(Color.FromRgb(0x3D, 0xD6, 0x8C))), 1));
    private static readonly Pen UnknownPen = Freeze(new Pen(Freeze(new SolidColorBrush(Color.FromRgb(0x6B, 0x74, 0x80))), 1) { DashStyle = DashStyles.Dash });
    private static readonly Brush BandBrush = Freeze(new SolidColorBrush(Color.FromArgb(0x50, 0x3D, 0xD6, 0x8C)));
    private static readonly Pen SpeedPen = Freeze(new Pen(Freeze(new SolidColorBrush(Color.FromRgb(0x5B, 0x9B, 0xF0))), 1));
    private static readonly Brush Text = Freeze(new SolidColorBrush(Color.FromRgb(0xC9, 0xD1, 0xD9)));
    private static readonly Brush Muted = Freeze(new SolidColorBrush(Color.FromRgb(0x7D, 0x87, 0x93)));
    private static readonly Typeface Face = new(new FontFamily(new Uri("pack://application:,,,/"), "./Assets/Fonts/#JetBrains Mono"),
                                                FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

    private static T Freeze<T>(T f) where T : Freezable { f.Freeze(); return f; }

    /// <summary>A line's name on the left (its pins, and what it is used for).</summary>
    public void SetLabel(string line, string label)
    {
        if (_labels.ContainsKey(line)) _labels[line] = label;
    }

    /// <summary>One poll: the levels read (null = not read) and the belt speed (null = no encoder).</summary>
    public void AddSample(DateTime t, IReadOnlyDictionary<string, bool?> levels, double? mmPerSecond)
    {
        if (_stopped) return;
        foreach (string line in Lines)
            Add(line, t, levels.TryGetValue(line, out bool? v) ? v : null);
        if (mmPerSecond is double s) _speed.Add((t, s));
        Trim(t);
        InvalidateVisual();
    }

    /// <summary>The edges the camera reported, each at the time it came; one redraw for all of them.</summary>
    public void AddEdges(IEnumerable<(DateTime T, string Line, bool High)> edges)
    {
        if (_stopped) return;
        foreach (var (t, line, high) in edges)
            if (_levels.ContainsKey(line)) Add(line, t, high);
        InvalidateVisual();
    }

    private void Add(string line, DateTime t, bool? high)
    {
        var list = _levels[line];
        if (list.Count > 0 && list[^1].High == high) return;       // a change point only when the level changes
        list.Add((t, high));
    }

    private void Trim(DateTime now)
    {
        DateTime oldest = now.AddSeconds(-KeptSeconds);
        foreach (var list in _levels.Values)
        {
            int keep = list.FindLastIndex(p => p.T < oldest);         // the last point before the window gives its start level
            if (keep > 0) list.RemoveRange(0, keep);
        }
        int s = _speed.FindIndex(p => p.T >= oldest);
        if (s > 0) _speed.RemoveRange(0, s - 1);
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 50 || h < 50) return;
        dc.DrawRectangle(Back, null, new Rect(0, 0, w, h));

        double dpiScale = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        // the names column as wide as the longest name (the mono font is wider than Consolas was)
        double left = Math.Max(118, Lines.Max(l => Label(_labels[l], Text, 11, dpiScale).Width) + 16);
        const double right = 8, top = 6, bottom = 18;
        double plotW = w - left - right;
        int rows = Lines.Length + 1;
        double rowH = (h - top - bottom) / rows;
        DateTime now = _stopped ? _stoppedAt : DateTime.Now;
        double X(DateTime t) => left + plotW * (1 - (now - t).TotalSeconds / WindowSeconds);
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        // ten divisions, the time ago under every second one
        for (int d = 0; d <= 10; d++)
        {
            double x = left + plotW * (1 - d / 10.0);
            dc.DrawLine(Grid, new Point(x, top), new Point(x, h - bottom));
            if (d % 2 == 0)
            {
                var text = Label(d == 0 ? "now" : "-" + Time(d * WindowSeconds / 10), Muted, 10, dpi);
                dc.DrawText(text, new Point(Math.Min(x - text.Width / 2, w - right - text.Width), h - bottom + 2));
            }
        }

        for (int r = 0; r < Lines.Length; r++)
        {
            string line = Lines[r];
            double yHigh = top + r * rowH + rowH * 0.2, yLow = top + (r + 1) * rowH - rowH * 0.2;
            dc.DrawText(Label(_labels[line], Text, 11, dpi), new Point(6, (yHigh + yLow) / 2 - 7));
            dc.DrawLine(Grid, new Point(left, top + (r + 1) * rowH), new Point(w - right, top + (r + 1) * rowH));

            var pts = _levels[line];
            for (int i = 0; i < pts.Count; i++)
            {
                double x0 = Math.Max(left, X(pts[i].T));
                // edges closer than a pixel (an encoder: hundreds a second) cannot be told apart: one band over them
                int k = i;
                while (k + 1 < pts.Count && pts[k].High != null && pts[k + 1].High != null && X(pts[k + 1].T) - X(pts[k].T) < 1.5) k++;
                if (k - i >= 2)
                {
                    double xe = Math.Max(left, X(pts[k].T));
                    if (xe > left) dc.DrawRectangle(BandBrush, null, new Rect(x0, yHigh, Math.Max(1, xe - x0), yLow - yHigh));
                    i = k - 1;
                    continue;
                }
                double x1 = i + 1 < pts.Count ? Math.Max(left, X(pts[i + 1].T)) : left + plotW;
                if (x1 <= left) continue;
                bool? level = pts[i].High;
                double y = level == true ? yHigh : yLow;
                dc.DrawLine(level == null ? UnknownPen : HighPen, new Point(x0, level == null ? (yHigh + yLow) / 2 : y),
                            new Point(x1, level == null ? (yHigh + yLow) / 2 : y));
                if (i + 1 < pts.Count && level != null && pts[i + 1].High != null && pts[i + 1].High != level)
                    dc.DrawLine(HighPen, new Point(x1, yHigh), new Point(x1, yLow));     // the edge itself
            }
            dc.DrawText(Label(pts.Count == 0 || pts[^1].High == null ? "N/A" : pts[^1].High == true ? "HIGH" : "LOW", Muted, 10, dpi),
                        new Point(6, (yHigh + yLow) / 2 + 6));
        }

        // the belt speed, scaled to the largest value in the window
        double sTop = top + Lines.Length * rowH + rowH * 0.15, sBottom = top + rows * rowH - rowH * 0.15;
        double max = Math.Max(1, _speed.Count > 0 ? _speed.Max(p => p.MmS) : 1);
        dc.DrawText(Label("Belt mm/s", Text, 11, dpi), new Point(6, (sTop + sBottom) / 2 - 7));
        dc.DrawText(Label(_speed.Count == 0 ? "no encoder" : $"{_speed[^1].MmS:0.0} (max {max:0})", Muted, 10, dpi),
                    new Point(6, (sTop + sBottom) / 2 + 6));
        if (_speed.Count > 1)
        {
            var geo = new StreamGeometry();
            using (var g = geo.Open())
            {
                bool first = true;
                foreach (var (t, v) in _speed)
                {
                    double x = X(t);
                    if (x < left) continue;
                    var p = new Point(x, sBottom - (sBottom - sTop) * v / max);
                    if (first) { g.BeginFigure(p, false, false); first = false; } else g.LineTo(p, true, false);
                }
            }
            geo.Freeze();
            dc.DrawGeometry(null, SpeedPen, geo);
        }
    }

    private static FormattedText Label(string s, Brush b, double size, double dpi) =>
        new(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, size, b, dpi);
}
