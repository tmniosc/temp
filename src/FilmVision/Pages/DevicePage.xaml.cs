using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using FilmVision.Core;
using FilmVision.Util;
using FilmVision.Devices;
using FilmVision.Models;

namespace FilmVision.Pages;

/// <summary>
/// Device page reduced to what changes on the machine:
/// 1. conveyor / encoder (mm per count), 2. photo sensor position and product length, 3. camera exposure.
/// "Apply To Camera" writes everything, "Save" also stores it so it is applied at every start.
/// </summary>
public partial class DevicePage : UserControl
{
    private readonly LineScanCamera _cam = LineScanCamera.Instance;
    private readonly DispatcherTimer _liveTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private bool _loaded;
    private bool _liveBusy;
    private long _measureStartCount;
    private long _widthMin = 64;
    private long _widthMax = 8192;
    private long _widthInc = 8;
    private bool _autoSetupRunning;

    public DevicePage()
    {
        InitializeComponent();

        LoadConfig();

        // The same switch is on the Model page, and the pages are kept alive - so read it again when shown.
        IsVisibleChanged += (_, _) => { if (IsVisible) ShowViewOrientation(); };

        AppLog.Written += OnAppLogWritten;
        _cam.StateChanged += OnStateChanged;
        _cam.Connected += () => Dispatcher.BeginInvoke(ReadCamera);
        _liveTimer.Tick += (_, _) => UpdateLive();
        _liveTimer.Start();

        SetEnabled(_cam.IsConnected);
        if (_cam.IsConnected) ReadCamera();
        ShowSavedState();
    }

    private void OnStateChanged(CameraState state, string message)
    {
        Dispatcher.BeginInvoke(() => SetEnabled(state == CameraState.Connected || state == CameraState.Grabbing));
    }

    private void SetEnabled(bool connected)
    {
        if (_autoSetupRunning)
        {
            SetBusy(true);
            return;
        }

        ApplyButton.IsEnabled = connected;
        SaveButton.IsEnabled = connected;
        FreeRunButton.IsEnabled = connected;
        bool useEncoder = UseEncoderCheck.IsChecked != false;
        AutoSetupButton.IsEnabled = connected && !_autoSetupRunning && useEncoder;
        MeasureStartButton.IsEnabled = connected && useEncoder && !MeasureStopButton.IsEnabled;
    }

    // ------------------------------------------------------------------ fields <-> config

    private void LoadConfig()
    {
        ConveyorIoConfig io = AppSettings.Current.Io;
        EncoderPprBox.Text = Num(io.EncoderPulsesPerRev);
        EncoderMmPerRevBox.Text = Num(io.EncoderMmPerRev);
        EncoderMmPerCountBox.Text = io.EncoderMmPerCountMeasured.ToString("0.#####", CultureInfo.InvariantCulture);
        EncoderLineFactorBox.Text = Num(io.EncoderLineFactor);
        Select(EncoderLineACombo, io.EncoderLineA);
        Select(EncoderLineBCombo, io.EncoderLineB);
        PixelSizeBox.Text = Num(io.PixelSizeMm);
        BeltStopBox.Text = Num(io.BeltStopAbortSeconds);
        UseEncoderCheck.IsChecked = io.UseEncoder;
        BeltSpeedBox.Text = Num(io.BeltSpeedMmS);

        UseSensorCheck.IsChecked = io.UseSensor;
        StartFreeRunCheck.IsChecked = io.StartInFreeRun;
        Select(SensorLineCombo, io.SensorLine);
        Select(SensorActiveCombo, io.SensorActiveHigh ? "HIGH" : "LOW");
        SensorDelayBox.Text = Num(io.SensorDelayMs);
        Select(SensorModeCombo, io.SensorMode);
        ProductLengthBox.Text = Num(io.ProductLengthMm);
        MarginBox.Text = Num(io.HeightMarginPercent);
        ShowViewOrientation();

        _loaded = true;
        UpdateEncoderEnabled();
        UpdateSensorEnabled();
        UpdateComputed();
    }

    /// <summary>
    /// Everything that only means something with an encoder is greyed out when the encoder is switched off,
    /// and the internal line rate is only editable then (user request 2026-10-14).
    /// </summary>
    private void UpdateEncoderEnabled()
    {
        bool use = UseEncoderCheck.IsChecked == true;
        EncoderPprBox.IsEnabled = use;
        EncoderMmPerRevBox.IsEnabled = use;
        EncoderMmPerCountBox.IsEnabled = use;
        EncoderLineFactorBox.IsEnabled = use;
        LineFactorPreviewButton.IsEnabled = use;
        MeasureDistanceBox.IsEnabled = use;
        EncoderLineACombo.IsEnabled = use;
        EncoderLineBCombo.IsEnabled = use;
        BeltStopBox.IsEnabled = use;
        BeltSpeedBox.IsEnabled = !use;
        SetEnabled(_cam.IsConnected);
    }

    private void UseEncoder_Changed(object sender, RoutedEventArgs e)
    {
        if (!_loaded) return;
        UpdateEncoderEnabled();
        UpdateComputed();
    }

    /// <summary>With no sensor its wiring, delay and frame mode mean nothing: greyed out (the product length stays).</summary>
    private void UpdateSensorEnabled()
    {
        bool use = UseSensorCheck.IsChecked == true;
        SensorLineCombo.IsEnabled = use;
        SensorActiveCombo.IsEnabled = use;
        SensorDelayBox.IsEnabled = use;
        SensorModeCombo.IsEnabled = use;
    }

    private void UseSensor_Changed(object sender, RoutedEventArgs e)
    {
        if (!_loaded) return;
        UpdateSensorEnabled();
        UpdateComputed();
    }

    /// <summary>Boxes -> config. Values that have no control on this page keep what is stored.</summary>
    private ConveyorIoConfig? Collect(out string error)
    {
        error = "";
        if (!Parse(EncoderPprBox.Text, out double ppr) || !Parse(EncoderMmPerRevBox.Text, out double mmPerRev)
            || !Parse(EncoderMmPerCountBox.Text, out double measured) || !Parse(PixelSizeBox.Text, out double pixel)
            || !Parse(EncoderLineFactorBox.Text, out double lineFactor)
            || !Parse(SensorDelayBox.Text, out double delayMs) || !Parse(ProductLengthBox.Text, out double length)
            || !Parse(MarginBox.Text, out double margin) || !Parse(BeltStopBox.Text, out double beltStop) || beltStop < 0
            || !Parse(BeltSpeedBox.Text, out double beltSpeed))
        {
            error = "Every field must be a number";
            return null;
        }
        if (pixel <= 0 || length <= 0)
        {
            error = "Pixel size and product length must be greater than zero";
            return null;
        }
        if (lineFactor <= 0 || lineFactor > 2)
        {
            error = "Line Factor must be above 0 and at most 2 (0.75 on this camera)";
            return null;
        }
        if (delayMs < 0)
        {
            error = "Start delay cannot be negative";
            return null;
        }
        if (UseEncoderCheck.IsChecked != true && beltSpeed <= 0)
        {
            error = "Belt Speed must be above 0 mm/s while the encoder is not used";
            return null;
        }

        ConveyorIoConfig stored = AppSettings.Current.Io;
        return new ConveyorIoConfig
        {
            EncoderPulsesPerRev = ppr,
            EncoderMmPerRev = mmPerRev,
            EncoderCountsPerPulse = stored.EncoderCountsPerPulse,
            EncoderMmPerCountMeasured = measured,
            EncoderLineFactor = lineFactor,
            EncoderForwardOnly = stored.EncoderForwardOnly,
            EncoderDirectBench = false,
            EncoderLineA = Text(EncoderLineACombo, "Line1"),
            EncoderLineB = Text(EncoderLineBCombo, "Line3"),
            SensorLine = Text(SensorLineCombo, "Line0"),
            SensorType = stored.SensorType,
            SensorMode = Text(SensorModeCombo, "Edge"),
            SensorActiveHigh = Text(SensorActiveCombo, "LOW") == "HIGH",
            SensorDelayMs = delayMs,
            PixelSizeMm = pixel,
            ProductLengthMm = length,
            HeightMarginPercent = margin,
            BeltStopAbortSeconds = beltStop,
            UseEncoder = UseEncoderCheck.IsChecked == true,
            UseSensor = UseSensorCheck.IsChecked == true,
            StartInFreeRun = StartFreeRunCheck.IsChecked == true,
            BeltSpeedMmS = beltSpeed
        };
    }

    private void Field_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_loaded) UpdateComputed();
    }

    private void Combo_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loaded) UpdateComputed();
    }

    /// <summary>How much of the belt the scan width covers across the motion (width x pixel size).</summary>
    private void UpdateWidthHint()
    {
        if (!Parse(WidthBox.Text, out double width) || width <= 0 || !Parse(PixelSizeBox.Text, out double pixel) || pixel <= 0)
        {
            WidthHint.Text = $"{_widthMin} .. {_widthMax} px";
            return;
        }

        long applied = ClampWidth((long)width);
        WidthHint.Text = $"{applied * pixel:F0} mm across";
        WidthHint.ToolTip = $"{_widthMin} .. {_widthMax} px; {applied * pixel:F0} mm across, the full sensor {_widthMax * pixel:F0} mm";
    }

    /// <summary>Scan width the sensor accepts: inside its range and a multiple of its step.</summary>
    private long ClampWidth(long width)
    {
        long inc = Math.Max(1, _widthInc);
        long clamped = Math.Clamp(width, _widthMin, _widthMax) / inc * inc;
        return Math.Max(_widthMin, clamped);
    }

    /// <summary>A reduced width is taken from the middle of the sensor, so the field of view keeps its centre.</summary>
    private long CentreOffsetX(long width)
    {
        long inc = _cam.TryGetInt("OffsetX", out _, out _, out _, out long offsetInc) && offsetInc > 0 ? offsetInc : 8;
        return Math.Max(0, (_widthMax - width) / 2) / inc * inc;
    }

    /// <summary>
    /// Picture only, and it takes effect at once: the camera has no usable mirror node (ReverseX is not
    /// accessible on this model), so the frame is flipped where it is shown.
    /// </summary>
    private void MirrorImage_Click(object sender, RoutedEventArgs e)
    {
        AppSettings.Current.Vision.ModelViewMirrored = MirrorImageCheck.IsChecked == true;
        AppSettings.Save();
        ApplyViewOrientation();
    }

    /// <summary>
    /// The operator turns the last frame in the dialog until it stands the way the product reads, and what
    /// they settled on is what every picture uses from then on (user request 2026-10-22).
    /// </summary>
    private void ViewRotation_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Dialogs.ViewOrientationWindow(LineScanCamera.Instance.LastPreview,
                                                      AppSettings.Current.Vision.ModelViewMirrored,
                                                      AppSettings.Current.Vision.ViewRotationQuarters)
        {
            Owner = Window.GetWindow(this)
        };
        if (dialog.ShowDialog() != true) return;

        AppSettings.Current.Vision.ModelViewMirrored = dialog.Mirrored;
        AppSettings.Current.Vision.ViewRotationQuarters = dialog.Quarters;
        AppSettings.Save();
        ApplyViewOrientation();
    }

    /// <summary>Saved already: tell every page, write it to the log and show what it now is.</summary>
    private void ApplyViewOrientation()
    {
        string state = ViewOrientation.Describe(AppSettings.Current.Vision.ModelViewMirrored,
                                                AppSettings.Current.Vision.ViewRotationQuarters);
        AppLog.Info("VIEW", "View orientation = " + state);
        ShowViewOrientation();
        ViewOrientation.NotifyChanged();
        Result("View: " + state + ". Picture only - nothing measured or saved changes.", false);
    }

    private void ShowViewOrientation()
    {
        MirrorImageCheck.IsChecked = AppSettings.Current.Vision.ModelViewMirrored;
        ViewRotationText.Text = ViewOrientation.Describe(AppSettings.Current.Vision.ModelViewMirrored,
                                                         AppSettings.Current.Vision.ViewRotationQuarters);
    }

    private void FullWidth_Click(object sender, RoutedEventArgs e)
    {
        WidthBox.Text = _widthMax.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// A formula beside an fx: its names on the page, its numbers while the mouse is over it or its fx (the row's
    /// StackPanel), back to the names when it leaves.
    /// </summary>
    private static void Formula(TextBlock formula, string names, string numbers)
    {
        if (formula.Parent is not Panel row) return;
        if (row.Tag is not string[])
        {
            row.Background = Brushes.Transparent;    // the gap between fx and the text counts as over it
            row.MouseEnter += (_, _) => formula.Text = ((string[])row.Tag)[1];
            row.MouseLeave += (_, _) => formula.Text = ((string[])row.Tag)[0];
        }
        row.Tag = new[] { names, numbers };
        formula.Text = row.IsMouseOver ? numbers : names;
    }

    /// <summary>What the current numbers mean for the camera: encoder ratio, frame height, start delay.</summary>
    private void UpdateComputed()
    {
        UpdateWidthHint();
        ConveyorIoConfig? io = Collect(out string error);
        if (io == null)
        {
            ComputedText.Text = error;
            return;
        }

        long frameLines = EncoderMath.LinesFor(io.ProductLengthMm, io.PixelSizeMm, io.HeightMarginPercent);
        FrameLinesText.Text = $"{frameLines:N0} lines";
        InternalRateRow.Visibility = io.UseEncoder ? Visibility.Collapsed : Visibility.Visible;
        Formula(InternalRateText, $"= {io.InternalLineRateHz:N0} Hz",
                $"= Belt Speed / Pixel Size = {io.BeltSpeedMmS:0.##} / {io.PixelSizeMm:0.####} = {io.InternalLineRateHz:N0} Hz");
        InternalRateHelp.ToolTip = string.Join(Environment.NewLine,
            "Line rate without the encoder = Belt Speed / Pixel Size",
            $"    = {io.BeltSpeedMmS:0.##} mm/s / {io.PixelSizeMm:0.####} mm = {io.InternalLineRateHz:N0} lines a second",
            "",
            "One line is then one Pixel Size of film, as long as the belt really runs at this speed.",
            "It cannot be above 1 / Exposure Time: a line takes the exposure to make.");
        FrameLinesHelp.ToolTip = FrameLinesExplained(io);
        Formula(FrameLinesFormula, "= Product Length / Pixel Size x (1 + Height Margin)",
                $"= {io.ProductLengthMm:0.##} / {io.PixelSizeMm:0.####} x (1 + {io.HeightMarginPercent / 100:0.###})");
        double perCount = EncoderMath.LinesPerCount(io.MmPerCount, io.PixelSizeMm);
        double lineFactor = io.EncoderLineFactor > 0 ? io.EncoderLineFactor : 1;
        var (encMul, encPre, encPost, encRatio) = EncoderMath.ConverterFor(perCount / lineFactor);
        LinesPerCountText.Text = perCount > 0 ? $"{encRatio:0.####} lines" : "-";      // what the camera is set to (CAM)
        bool measured = io.EncoderMmPerCountMeasured > 0;
        MmPerCountText.Text = $"{io.MmPerCount:0.#####} mm";
        Formula(MmPerCountFormula, measured ? "= Measured mm / count" : "= mm per Revolution / Pulses per Revolution",
                measured ? $"= {io.EncoderMmPerCountMeasured:0.#####}" : $"= {io.EncoderMmPerRev:0.##} / {io.EncoderPulsesPerRev:0}");
        Formula(LinesPerCountFormula, "= mm per Count / Pixel Size / Line Factor",
                $"{(Math.Abs(encRatio - perCount / lineFactor) < 0.00005 ? "=" : "≈")} {io.MmPerCount:0.#####} / {io.PixelSizeMm:0.####} / {lineFactor:0.###}");
        MmPerCountHelp.ToolTip = measured
            ? string.Join(Environment.NewLine,
                $"mm per Count = Measured mm / count = {io.EncoderMmPerCountMeasured:0.#####} mm",
                $"(mm per Revolution / Pulses per Revolution = {io.EncoderMmPerRev:0.##} / {io.EncoderPulsesPerRev:0} = {io.EncoderMmPerRev / Math.Max(1, io.EncoderPulsesPerRev):0.#####} mm is not used while Measured is not 0)")
            : string.Join(Environment.NewLine,
                $"mm per Count = mm per Revolution / Pulses per Revolution = {io.EncoderMmPerRev:0.##} / {io.EncoderPulsesPerRev:0} = {io.MmPerCount:0.#####} mm",
                "(Measure fills Measured mm / count, which is used instead once it is not 0)");
        LinesPerCountHelp.ToolTip = string.Join(Environment.NewLine,
            $"Lines per Count = mm per Count / Pixel Size / Line Factor = {io.MmPerCount:0.#####} / {io.PixelSizeMm:0.####} / {lineFactor:0.###}",
            "",
            "Lines per Count wanted = mm per Count / Pixel Size",
            $"    mm per count = {io.MmPerCount:0.#####} mm" + (io.EncoderMmPerCountMeasured > 0 ? " (measured)" : $" = {io.EncoderMmPerRev:0.##} mm / {io.EncoderPulsesPerRev:0} pulses"),
            $"    = {io.MmPerCount:0.#####} / {io.PixelSizeMm:0.####} = {perCount:0.####} lines a count",
            "",
            $"The camera makes Line Factor {lineFactor:0.###} of what it is set to, so it is set to {perCount:0.####} / {lineFactor:0.###} = {perCount / lineFactor:0.####},",
            "as Multiplier / (PreDivider x PostDivider):",
            $"    {encMul} / ({encPre} x {encPost}) = {encRatio:0.####}, x {lineFactor:0.###} = {encRatio * lineFactor:0.####} lines a count"
                + (perCount > 0 ? $"  ({(encRatio * lineFactor / perCount - 1) * 100:+0.00;-0.00} % length)" : ""),
            "",
            "One line is then one Pixel Size of belt travel, so the picture is to scale at any belt speed.");
        // short, one item a line: the sums themselves are in the fx tooltips
        string frameStart = !io.UseSensor ? "starts on Capture"
            : io.SensorDelayMs > 0 ? $"starts {io.SensorDelayMs:F0} ms after the sensor"
            : "starts on the sensor";

        if (!io.UseEncoder)
        {
            double rate = Math.Max(1, io.InternalLineRateHz);
            ComputedText.Text = string.Join(Environment.NewLine,
                $"Lines   {rate:F0} Hz from the camera, belt not watched",
                $"Frame   {frameLines:N0} lines = {frameLines / rate:F1} s, {frameStart}",
                $"Scale   right only at {rate * io.PixelSizeMm:F1} mm/s");
            return;
        }

        ComputedText.Text = string.Join(Environment.NewLine,
            $"Lines   encoder, {io.MmPerCount:F4} mm/count ({(io.EncoderMmPerCountMeasured > 0 ? "measured" : "from PPR, run Measure")})",
            $"Frame   {frameLines:N0} lines, {frameStart}");
    }

    // ------------------------------------------------------------------ camera section

    private void ReadCamera()
    {
        if (!_cam.IsConnected) return;

        if (_cam.TryGetInt("WidthMax", out long sensorWidth) && sensorWidth > 0) _widthMax = sensorWidth;
        if (_cam.TryGetInt("Width", out long width, out long widthMin, out long widthMax, out long widthInc))
        {
            if (widthMin > 0) _widthMin = widthMin;
            if (widthInc > 0) _widthInc = widthInc;
            if (_widthMax < widthMax) _widthMax = widthMax;
            WidthBox.Text = width.ToString(CultureInfo.InvariantCulture);
        }
        UpdateWidthHint();

        if (_cam.TryGetFloat("ExposureTime", out float exposure, out float min, out float max))
        {
            ExposureBox.Text = exposure.ToString("F0", CultureInfo.InvariantCulture);
            ExposureHint.Text = $"{min:F0} .. {max:F0} us";
            ExposureHint.ToolTip = $"{min:F0} .. {max:F0} us; must be below Pixel Size / belt speed (Max exp. in Result / Live)";
        }

        PreampGainCombo.Items.Clear();
        if (_cam.TryGetEnum("PreampGain", out string gain, out List<string> gains))
        {
            foreach (string g in gains) PreampGainCombo.Items.Add(g);
            PreampGainCombo.SelectedItem = gain;
            PreampGainCombo.IsEnabled = true;
        }
        else
        {
            PreampGainCombo.IsEnabled = false;
        }

        if (_cam.TryGetBool("ReverseScanDirection", out bool reverse)) ReverseScanCheck.IsChecked = reverse;
    }

    // ------------------------------------------------------------------ apply / save

    /// <summary>
    /// Everything on this page -> camera: Bayer8 full width, exposure / gain / direction, encoder line trigger,
    /// photo sensor frame trigger (height and delay from the product and sensor values).
    /// </summary>
    private bool ApplyToCamera(out List<string> errors)
    {
        errors = new List<string>();
        ConveyorIoConfig? io = Collect(out string error);
        if (io == null)
        {
            Result(error, true);
            return false;
        }
        if (!Parse(ExposureBox.Text, out double exposure) || exposure <= 0)
        {
            Result("Exposure Time must be a number greater than zero", true);
            return false;
        }
        if (!Parse(WidthBox.Text, out double widthPx) || widthPx <= 0)
        {
            Result("Scan Width must be a number greater than zero", true);
            return false;
        }

        AppSettings.Current.Io = io;
        AppSettings.Save();
        _cam.RefreshCameraEvents();

        // Start from the live camera so values without a control here (white balance, flat field, ...) are kept.
        CameraProfile profile = CameraProfileStore.Capture(_cam);
        profile.PixelFormat = "BayerRG8";
        profile.Width = ClampWidth((long)widthPx);
        profile.OffsetX = CentreOffsetX(profile.Width);
        profile.ExposureTimeUs = exposure;
        if (PreampGainCombo.SelectedItem is string gain) profile.PreampGain = gain;
        profile.ReverseScanDirection = ReverseScanCheck.IsChecked == true;
        profile.EncoderLineTrigger = true;
        profile.SensorFrameTrigger = io.UseSensor;

        errors = CameraProfileStore.Apply(_cam, profile, io);
        if (_cam.TryGetInt("Height", out long appliedHeight)) CaptureMonitor.Instance.Configure(io, appliedHeight);
        ReadCamera();
        UpdateComputed();
        return true;
    }

    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        if (!ApplyToCamera(out List<string> errors)) return;
        if (errors.Count == 0)
        {
            Result($"Applied at {DateTime.Now:HH:mm:ss}. " + (AppSettings.Current.Io.UseSensor
                ? "Capture runs only while the belt moves and the sensor detects a product."
                : "No sensor: a frame starts when Capture is pressed on the Manual page.") + " Not saved yet: press Save to keep it after a restart.", false);
        }
        else
        {
            ShowErrors(errors);
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!ApplyToCamera(out List<string> errors)) return;
        if (errors.Count > 0)
        {
            ShowErrors(errors);
            return;
        }

        CameraProfile profile = CameraProfileStore.Capture(_cam);
        if (!CameraProfileStore.Save(profile, out string saveError))
        {
            Result("Save failed: " + saveError, true);
            return;
        }

        AppSettings.Current.AutoApplyProfile = true;
        AppSettings.Save();
        bool userSet = CameraProfileStore.SaveToUserSet(_cam);
        Result($"Saved at {DateTime.Now:HH:mm:ss}: applied automatically every time the program starts or the camera reconnects" +
               (userSet ? ", and stored in the camera (UserSet1)." : ". Camera UserSet1 save FAILED: " + _cam.LastError), !userSet);
        ShowSavedState();
    }

    private void FreeRun_Click(object sender, RoutedEventArgs e)
    {
        List<string> errors = ConveyorIo.DisableAll(_cam);
        if (errors.Count == 0)
        {
            Result("Free run: continuous image for focus / lighting setup (encoder and sensor ignored). Press Apply To Camera to return to normal capture. Not saved.", false);
        }
        else
        {
            ShowErrors(errors);
        }
    }

    /// <summary>
    /// Pixel Size previewed on the picture the Manual page shows: stretched along the belt as the value in the box would
    /// scan it, squares in mm over it; OK / Apply put the value back in the box (Apply To Camera then makes it real).
    /// </summary>
    private void PixelPreview_Click(object sender, RoutedEventArgs e)
    {
        ConveyorIoConfig io = AppSettings.Current.Io;
        double pixel = Parse(PixelSizeBox.Text, out double typed) && typed > 0 ? typed : io.PixelSizeMm;
        ScalePreview("Pixel Size", io.PixelSizeMm, pixel, null, v => PixelSizeBox.Text = Num(v));
    }

    /// <summary>The encoder's Line Factor previewed the same way: the squares at the Pixel Size saved.</summary>
    private void LineFactorPreview_Click(object sender, RoutedEventArgs e)
    {
        ConveyorIoConfig io = AppSettings.Current.Io;
        double factor = Parse(EncoderLineFactorBox.Text, out double typed) && typed > 0 ? typed : io.EncoderLineFactor;
        ScalePreview("Line Factor", io.EncoderLineFactor, factor, io.PixelSizeMm, v => EncoderLineFactorBox.Text = Num(v));
    }

    /// <summary>The scale preview on what the Manual page shows now (its live window while View Live slides), else the
    /// camera's last frame.</summary>
    private void ScalePreview(string what, double scanned, double value, double? squaresPixel, Action<double> use)
    {
        System.Windows.Media.Imaging.BitmapSource? frame = ManualPage.ShownPicture ?? _cam.LastPreview;
        if (frame == null)
        {
            Result($"No picture yet: View Live or capture a frame on the Manual page first, then preview {what} on it", true);
            return;
        }
        int scale = ManualPage.ShownPicture != null ? ManualPage.ShownScale
            : (int)Math.Max(1, Math.Round(_cam.LastFrameWidth / (double)Math.Max(1, frame.PixelWidth)));
        new Dialogs.ScalePreviewWindow(frame, scale, what, scanned, value, squaresPixel, AppSettings.Current.Io.UseEncoder, use)
            { Owner = Window.GetWindow(this) }.Show();
    }

    /// <summary>Every parameter the camera has, read from its GenICam description, in a window (not modal: automation clicks on).</summary>
    private async void CameraParams_Click(object sender, RoutedEventArgs e)
    {
        CameraParamsButton.IsEnabled = false;
        Result("Reading every camera parameter...", false);
        try
        {
            List<CameraParameter> parameters = await Task.Run(() => CameraParameters.Read(_cam));
            Result($"{parameters.Count} camera parameters read", false);
            new Dialogs.CameraParametersWindow(parameters, $"{_cam.ModelName}  SN {_cam.SerialNumber}") { Owner = Window.GetWindow(this) }.Show();
        }
        catch (Exception ex)
        {
            Result("Camera parameters not read: " + ex.Message, true);
        }
        finally
        {
            CameraParamsButton.IsEnabled = true;
        }
    }

    private void ShowErrors(List<string> errors)
    {
        Result($"{errors.Count} setting(s) not applied: {string.Join(" | ", errors)}", true);
        MessageBox.Show("Not applied:\n\n- " + string.Join("\n- ", errors), "Film Vision", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private void ShowSavedState()
    {
        CameraProfile? profile = CameraProfileStore.Load();
        StatusText.Text = profile == null
            ? "Nothing saved yet."
            : $"Saved {profile.Saved:yyyy-MM-dd HH:mm}: exposure {profile.ExposureTimeUs:F0} us, {profile.Width} x {profile.Height} {profile.PixelFormat}, encoder {(!AppSettings.Current.Io.UseEncoder ? "not used" : profile.EncoderLineTrigger ? "ON" : "off")}, sensor {(!AppSettings.Current.Io.UseSensor ? "not used (Capture button)" : profile.SensorFrameTrigger ? "ON" : "off")}";
    }

    private void Result(string text, bool isError)
    {
        ResultText.Text = text;
        ResultText.Foreground = (Brush)FindResource(isError ? "RedBrush" : "GreenBrush");
    }

    // ------------------------------------------------------------------ auto setup from the running belt

    private const double AutoSetupSeconds = 5.0;
    /// <summary>
    /// Exposure as a fraction of the line period. At 0.8 (280 us of a 346 us period) the camera made about 30 %
    /// fewer lines than the encoder asked for; the suspected cause is too little room between exposure and the
    /// next line trigger (encoder pulses are not perfectly even). Half the period leaves that room.
    /// </summary>
    private const double ExposureFractionOfMax = 0.5;

    /// <summary>
    /// One button: apply the page (encoder inputs + triggers), measure the encoder rate for 5 s with the belt
    /// running, set the exposure to 80 % of the line period at that speed, then save (JSON + camera UserSet1).
    /// </summary>
    private void AutoSetup_Click(object sender, RoutedEventArgs e)
    {
        if (_autoSetupRunning) return;

        // 1. Encoder inputs and triggers must be in the camera before the counter can be measured.
        if (!ApplyToCamera(out List<string> errors)) return;
        if (errors.Count > 0)
        {
            ShowErrors(errors);
            return;
        }

        ConveyorIoConfig io = AppSettings.Current.Io;
        double linesPerCount = io.EncoderDirectBench ? 1.0 : EncoderMath.LinesPerCount(io.MmPerCount, io.PixelSizeMm);
        if (Math.Abs(linesPerCount - 1.0) >= 0.005)
        {
            linesPerCount = EncoderMath.ConverterFor(linesPerCount).achieved;
        }

        _autoSetupRunning = true;
        SetBusy(true);
        Result($"Auto setup: measuring the belt for {AutoSetupSeconds:F0} s - keep it running at production speed...", false);
        ResultText.Foreground = (Brush)FindResource("AmberBrush");

        Task.Run(() =>
        {
            ConveyorIo.RateMeasurement m = ConveyorIo.MeasureEncoderRate(_cam, AutoSetupSeconds,
                (elapsed, rate) => Dispatcher.BeginInvoke(() =>
                {
                    ResultText.Text = $"Auto setup: measuring... {elapsed:F1} / {AutoSetupSeconds:F0} s   {rate:N0} counts/s   {rate * io.MmPerCount:F1} mm/s";
                }));

            Dispatcher.BeginInvoke(() => FinishAutoSetup(m, io, linesPerCount));
        });
    }

    private void FinishAutoSetup(ConveyorIo.RateMeasurement m, ConveyorIoConfig io, double linesPerCount)
    {
        _autoSetupRunning = false;
        SetBusy(false);

        if (!m.Ok)
        {
            Result("Auto setup failed: " + m.Error, true);
            return;
        }

        double beltSpeed = m.CountsPerSecond * io.MmPerCount;
        double lineRate = m.CountsPerSecond * linesPerCount;
        if (lineRate <= 0)
        {
            Result("Auto setup failed: line rate could not be computed (check mm per revolution and pixel size)", true);
            return;
        }

        // Exposure: the fastest slice decides, so no line is dropped when the belt speeds up a little.
        double fastestLineRate = Math.Max(m.MaxCountsPerSecond, m.CountsPerSecond) * linesPerCount;
        double maxExposure = 1_000_000.0 / fastestLineRate;
        double exposure = Math.Floor(maxExposure * ExposureFractionOfMax / 10.0) * 10.0;
        if (_cam.TryGetFloat("ExposureTime", out _, out float expMin, out float expMax))
        {
            exposure = Math.Max(expMin, Math.Min(expMax, exposure));
        }
        if (exposure < 10) exposure = Math.Max(3, Math.Floor(maxExposure * ExposureFractionOfMax));

        if (!_cam.SetFloat("ExposureTime", (float)exposure))
        {
            Result("Auto setup: exposure could not be set: " + _cam.LastError, true);
            return;
        }
        ExposureBox.Text = exposure.ToString("F0", CultureInfo.InvariantCulture);

        // Save so the result is applied at every start.
        CameraProfile profile = CameraProfileStore.Capture(_cam);
        bool saved = CameraProfileStore.Save(profile, out string saveError);
        AppSettings.Current.AutoApplyProfile = true;
        AppSettings.Save();
        bool userSet = saved && CameraProfileStore.SaveToUserSet(_cam);
        ShowSavedState();

        string steady = m.VariationPercent > 10
            ? $"  WARNING: speed varied {m.VariationPercent:F0}% during the measurement - is the belt steady?"
            : "";
        string source = io.EncoderMmPerCountMeasured > 0 ? "measured mm/count" : "mm/count from pulses x circumference";
        Result($"Auto setup done: {m.CountsPerSecond:N0} counts/s = belt {beltSpeed:F1} mm/s ({source} {io.MmPerCount:F4}), line rate {lineRate:N0} Hz, " +
               $"exposure set to {exposure:F0} us (max {maxExposure:F0} us). " +
               (saved ? (userSet ? "Saved (auto-applied at start + camera UserSet1)." : "Saved to file; camera UserSet1 save failed.") : "NOT saved: " + saveError) + steady,
               !saved || m.VariationPercent > 10);
    }

    private void SetBusy(bool busy)
    {
        bool connected = _cam.IsConnected;
        ApplyButton.IsEnabled = !busy && connected;
        SaveButton.IsEnabled = !busy && connected;
        FreeRunButton.IsEnabled = !busy && connected;
        AutoSetupButton.IsEnabled = !busy && connected;
        MeasureStartButton.IsEnabled = !busy && connected && !MeasureStopButton.IsEnabled;
    }

    // ------------------------------------------------------------------ encoder measurement

    private void MeasureStart_Click(object sender, RoutedEventArgs e)
    {
        if (!_cam.TryGetInt("EncoderCounter", out _measureStartCount))
        {
            Result("EncoderCounter is not readable. Press Apply To Camera first so the encoder inputs are set up.", true);
            return;
        }
        MeasureStartButton.IsEnabled = false;
        MeasureStopButton.IsEnabled = true;
        Result($"Measuring from count {_measureStartCount:N0}: move the belt exactly {MeasureDistanceBox.Text} mm (mark on the belt against a ruler), then press Stop + Compute.", false);
        ResultText.Foreground = (Brush)FindResource("AmberBrush");
    }

    private void MeasureStop_Click(object sender, RoutedEventArgs e)
    {
        MeasureStopButton.IsEnabled = false;
        MeasureStartButton.IsEnabled = _cam.IsConnected;

        if (!Parse(MeasureDistanceBox.Text, out double distance) || distance <= 0)
        {
            Result("Enter the moved distance in mm", true);
            return;
        }
        if (!_cam.TryGetInt("EncoderCounter", out long now))
        {
            Result("EncoderCounter is not readable", true);
            return;
        }

        long delta = Math.Abs(now - _measureStartCount);
        if (delta == 0)
        {
            Result("The counter did not change. Is the encoder turning with the belt, powered (5 V) and applied (Apply To Camera)?", true);
            return;
        }

        double mmPerCount = distance / delta;
        EncoderMmPerCountBox.Text = mmPerCount.ToString("0.#####", CultureInfo.InvariantCulture);
        Result($"{delta:N0} counts for {distance} mm = {mmPerCount:F5} mm per count. Press Apply To Camera, then Save.", false);
    }

    // ------------------------------------------------------------------ live line (camera reads on a worker thread)

    private void UpdateLive()
    {
        if (!IsVisible || _liveBusy) return;
        if (!_cam.IsConnected)
        {
            LiveText.Text = "Live: camera not connected";
            if (MeasureStopButton.IsEnabled)
            {
                MeasureStopButton.IsEnabled = false;
            }
            return;
        }

        if (!CaptureMonitor.Instance.PollingAllowed)
        {
            LiveText.Text = "Capturing a frame - live values paused until it is received.";
            return;
        }

        _liveBusy = true;
        Task.Run(() =>
        {
            IoStatus s = new();
            try
            {
                s = ConveyorIo.ReadStatus(_cam, AppSettings.Current.Io);
            }
            catch (Exception ex)
            {
                AppLog.Error("IO", "Live read failed", ex);
            }
            finally
            {
                IoStatus status = s;
                Dispatcher.BeginInvoke(() =>
                {
                    _liveBusy = false;
                    ShowLive(status);
                });
            }
        });
    }

    private void ShowLive(IoStatus s)
    {
        string belt = !s.EncoderConfigured
            ? "encoder not set up (Apply To Camera)"
            : s.CountsPerSecond > 0 ? $"{s.BeltSpeedMmS:F1} mm/s ({s.CountsPerSecond:N0} counts/s)" : "stopped";
        double pixel = AppSettings.Current.Io.PixelSizeMm;
        double maxExposure = s.BeltSpeedMmS > 0 ? pixel / s.BeltSpeedMmS * 1_000_000.0 : 0;
        bool tooLong = maxExposure > 0 && s.ExposureUs > maxExposure;
        var lines = new List<string>
        {
            $"Belt        {belt}",
            $"Line rate   {s.ResultingLineRate:N0} Hz",
            $"Exposure    {s.ExposureUs:F0} us" + (tooLong ? "  TOO LONG - lower the exposure" : ""),
        };
        if (maxExposure > 0) lines.Add($"Max exp.    {maxExposure:F0} us at this belt speed");
        lines.Add(AppSettings.Current.Io.UseSensor
            ? $"Sensor      {s.SensorLine} {(s.Line0High ? "HIGH" : "LOW")} = {(s.SensorActive ? "PRODUCT" : "clear")}"
            : "Sensor      not used (Capture button)");
        lines.Add($"Products    {s.ProductCount}");
        lines.Add($"Mode        {(ConveyorIo.ManualTriggerActive ? "capture button" : _cam.ProductMode ? (AppSettings.Current.Io.UseEncoder ? "encoder + sensor" : "sensor") : "free run")}");
        LiveText.Text = string.Join(Environment.NewLine, lines);
        LiveText.Foreground = tooLong ? (Brush)FindResource("RedBrush") : (Brush)FindResource("TextBrush");
    }

    // ------------------------------------------------------------------ helpers

    private static string Num(double value) => value.ToString(CultureInfo.InvariantCulture);

    private static bool Parse(string text, out double value) =>
        double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value);

    private static void Select(ComboBox combo, string value)
    {
        foreach (object item in combo.Items)
        {
            if (item is ComboBoxItem cbi && string.Equals(cbi.Content as string, value, StringComparison.OrdinalIgnoreCase))
            {
                combo.SelectedItem = cbi;
                return;
            }
        }
        combo.SelectedIndex = 0;
    }

    private static string Text(ComboBox combo, string fallback) =>
        combo.SelectedItem is ComboBoxItem cbi && cbi.Content is string s ? s : fallback;

    // ------------------------------------------------------------------ the frame's lines, explained

    /// <summary>What fx beside Lines per Frame shows on hover: the sum with the numbers in the boxes now.</summary>
    private string FrameLinesExplained(ConveyorIoConfig io)
    {
        long lines = EncoderMath.LinesFor(io.ProductLengthMm, io.PixelSizeMm, io.HeightMarginPercent);
        double rate = Math.Max(1, io.InternalLineRateHz);
        var text = new List<string>
        {
            "Lines per Frame = Product Length / Pixel Size x (1 + Height Margin)",
            $"    = {io.ProductLengthMm:0.##} mm / {io.PixelSizeMm:0.####} mm x (1 + {io.HeightMarginPercent:0.##} %)",
            $"    = {lines:N0} lines",
            "",
            "Product Length: the longest film, measured along the belt.",
            "Pixel Size: how many mm one pixel covers across the belt. A line is made as long as a pixel is wide, "
                + "so the picture is to scale: one line = Pixel Size of film.",
            "Height Margin: extra lines, so a film a little longer, or a frame that starts a little late, is not cut.",
            "",
            io.UseEncoder
                ? "With the encoder the lines follow the belt, so the frame takes as long as the belt needs to move that far."
                : $"Time for one frame = lines / line rate = {lines:N0} / {rate:0} Hz = {lines / rate:0.0} s.",
        };
        if (io.UseSensor) text.Add("Frame Mode Level ends the frame when the sensor clears; the number above is then the longest it can be.");
        if (_cam.IsConnected && _cam.TryGetInt("HeightMax", out long heightMax) && heightMax > 0)
            text.Add($"The camera takes at most {heightMax:N0} lines a frame; more and the product is cut.");
        return string.Join(Environment.NewLine, text);
    }

    /// <summary>What a click on the servo pill in the header shows.</summary>
    public void ShowServoTab() => ServoTab.IsSelected = true;

    // ------------------------------------------------------------------ the Camera tab's log

    /// <summary>The app log categories of the camera side: the camera, the conveyor I/O, the capture monitor, the camera profile.</summary>
    private static readonly string[] CameraLogCategories = { "[CAMERA", "[IO ", "[CAPTUR", "[PROFIL" };

    private void OnAppLogWritten(string line)
    {
        if (!CameraLogCategories.Any(c => line.Contains(c, StringComparison.Ordinal))) return;
        Dispatcher.BeginInvoke(() =>
        {
            if (CameraLogBox.LineCount > 2000)
            {
                string[] lines = CameraLogBox.Text.Split(Environment.NewLine);
                CameraLogBox.Text = string.Join(Environment.NewLine, lines.Skip(lines.Length - 1000));
            }
            CameraLogBox.AppendText(line + Environment.NewLine);
            if (CameraLogAutoScroll.IsChecked == true) CameraLogBox.ScrollToEnd();
        });
    }

    private void ClearCameraLog_Click(object sender, RoutedEventArgs e) => CameraLogBox.Clear();

    private void CopyCameraLog_Click(object sender, RoutedEventArgs e)
    {
        if (CameraLogBox.Text.Length == 0) return;
        try { Clipboard.SetText(CameraLogBox.Text); }
        catch (Exception ex) { AppLog.Warn("UI", "Copy failed: " + ex.Message); }
    }

}
