using System.Globalization;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using FilmVision.Util;
using OpenCvSharp;
using OpenCvSharp.WpfExtensions;

namespace FilmVision.Dialogs;

/// <summary>
/// What another Pixel Size, or another encoder Line Factor, would do to the picture, without scanning again. Both set
/// how many lines the camera makes per mm of belt, so only the length along the belt changes: by the value the
/// picture was scanned with over the one typed. Squares of a size in mm are drawn over it; where a square printed on
/// the film matches them, the value is right.
/// </summary>
public partial class ScalePreviewWindow : System.Windows.Window
{
    private readonly Mat _frame;                 // the picture, as the camera read it
    private readonly int _scale;                 // camera pixels per pixel of _frame
    private readonly string _what;               // "Pixel Size" or "Line Factor"
    private readonly double _scanned;            // the value it was scanned with
    private readonly double? _squaresPixel;      // mm per px for the squares; null: the value typed is a Pixel Size
    private readonly Action<double> _use;
    private readonly DispatcherTimer _redraw = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private bool _ready;                         // the boxes fire while InitializeComponent builds them: not before this

    /// <param name="what">"Pixel Size" (mm / px) or "Line Factor"; the window's title and its box</param>
    /// <param name="squaresPixel">mm per px the squares are drawn with; null when the value is the Pixel Size itself</param>
    public ScalePreviewWindow(BitmapSource frame, int scale, string what, double scanned, double value, double? squaresPixel,
                              bool encoder, Action<double> use)
    {
        InitializeComponent();
        _frame = BitmapSourceConverter.ToMat(frame);
        _scale = Math.Max(1, scale);
        _what = what;
        _scanned = scanned;
        _squaresPixel = squaresPixel;
        _use = use;
        Title = what + " Preview";
        ValueLabel.Text = squaresPixel == null ? what + " (mm / px)" : what;
        Viewer.SourceScale = _scale;
        ValueBox.Text = value.ToString("0.####", CultureInfo.InvariantCulture);
        // only what helps: a frame scanned without the encoder is not to scale along the belt
        StretchText.ToolTip = encoder ? null
            : "Scanned without the encoder: not to scale along the belt. Turn Use Encoder on, Apply, capture again.";
        _redraw.Tick += (_, _) => { _redraw.Stop(); Draw(); };
        Closed += (_, _) => _frame.Dispose();
        _ready = true;
        Draw();
    }

    private void Value_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        if (!_ready) return;
        _redraw.Stop();
        _redraw.Start();
    }

    private void Grid_Changed(object sender, RoutedEventArgs e)
    {
        if (_ready) Draw();
    }

    private bool Read(out double value, out double squareMm)
    {
        squareMm = 0;
        return double.TryParse(ValueBox.Text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value) && value > 0
            && double.TryParse(GridBox.Text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out squareMm) && squareMm > 0;
    }

    private void Draw()
    {
        if (!Read(out double value, out double squareMm))
        {
            StretchText.Text = $"{_what} and Squares must be numbers above zero";
            return;
        }

        // the lines per mm of belt go as 1 / Pixel Size and as 1 / Line Factor: scanned with one, typed the other
        double stretch = _scanned / value;
        double pixel = _squaresPixel ?? value;
        int lines = (int)Math.Clamp(Math.Round(_frame.Rows * stretch), 1, 60000);
        using var stretched = new Mat();
        Cv2.Resize(_frame, stretched, new OpenCvSharp.Size(_frame.Cols, lines), 0, 0, InterpolationFlags.Linear);
        Mat oriented = ViewOrientation.Orient(stretched);            // the picture itself when no turn is set
        using Mat shown = ReferenceEquals(oriented, stretched) ? stretched.Clone() : oriented;
        using Mat colour = shown.Channels() == 1 ? shown.CvtColor(ColorConversionCodes.GRAY2BGR) : shown.Clone();

        // squares of squareMm: the same number of pixels both ways, now that along the belt is at `pixel` too
        double cell = squareMm / pixel / _scale;
        bool squares = GridCheck.IsChecked == true;
        if (squares && cell >= 4)
        {
            var line = new Scalar(255, 220, 0);                     // cyan
            for (double x = 0; x < colour.Cols; x += cell) Cv2.Line(colour, new OpenCvSharp.Point((int)x, 0), new OpenCvSharp.Point((int)x, colour.Rows - 1), line, 1);
            for (double y = 0; y < colour.Rows; y += cell) Cv2.Line(colour, new OpenCvSharp.Point(0, (int)y), new OpenCvSharp.Point(colour.Cols - 1, (int)y), line, 1);
        }

        Viewer.Source = ImageTools.ToBitmapSource(colour);
        StretchText.Text = $"scanned with {_what} {_scanned.ToString("0.####", CultureInfo.InvariantCulture)}  ·  along the belt x{stretch:0.###}"
            + (!squares ? "" : cell >= 4 ? $"  ·  squares {squareMm:0.##} mm = {cell * _scale:0} px" : "  ·  squares too small to draw");
    }

    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        if (Read(out double value, out _)) _use(value);
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (!Read(out double value, out _)) return;
        _use(value);
        Close();
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
