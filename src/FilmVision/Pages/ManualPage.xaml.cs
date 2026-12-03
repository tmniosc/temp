using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using FilmVision.Core;
using FilmVision.Util;
using FilmVision.Devices;
using FilmVision.Models;
using MvCameraControl;

namespace FilmVision.Pages;

/// <summary>
/// Manual page: live conveyor I/O on the left (belt speed, photo sensor, input lines) and the capture test on the
/// right - what the camera is doing in the sensor -> delay -> capture -> frame sequence, plus the last frame.
/// View Live switches the camera to a continuous picture and back; Save Frame writes the last frame as PNG.
/// </summary>
public partial class ManualPage : UserControl
{
    private readonly LineScanCamera _cam = LineScanCamera.Instance;
    private readonly CaptureMonitor _monitor = CaptureMonitor.Instance;
    private readonly DispatcherTimer _statsTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly DispatcherTimer _ioTimer = new() { Interval = TimeSpan.FromMilliseconds(50) };   // a poll takes ~17 ms
    private int _tracePoll;                        // IoTrace keeps one poll in four (every 200 ms, as before)
    // line edges from the camera, kept here until the next tick: a running encoder sends hundreds a second, and
    // one Dispatcher call (and one redraw) for each of them froze the page
    private readonly System.Collections.Concurrent.ConcurrentQueue<(DateTime At, string Line, bool Rising)> _edges = new();

    private bool _ioBusy;
    private bool _statsBusy;
    private bool _liveBusy;
    private int _saving;
    private int _ioPollCount;
    private string _encoderConfigNote = "";
    private System.Windows.Media.Imaging.BitmapSource? _rawShown;   // last frame as the camera read it (before the mirror)

    /// <summary>What the capture test shows now, as the camera read it (the live window while View Live slides), and
    /// camera pixels per pixel of it: the Device page's Pixel Size preview checks this picture.</summary>
    internal static System.Windows.Media.Imaging.BitmapSource? ShownPicture { get; private set; }
    internal static int ShownScale { get; private set; } = 1;
    private static ManualPage? _current;                  // the one Manual page, for ShownGray

    /// <summary>
    /// What the page shows, at full resolution in grey, for the Model page's camera button: the live window during
    /// View Live (and after Stop Live until a frame replaces it), else the camera's last frame. The caller owns it.
    /// </summary>
    internal static OpenCvSharp.Mat? ShownGray(out string source, out string error)
    {
        error = "";
        if (_current?.LiveWindowCopy() is OpenCvSharp.Mat window)
        {
            source = $"Live {DateTime.Now:HH:mm:ss}";
            if (window.Channels() == 1) return window;
            var gray = new OpenCvSharp.Mat();
            OpenCvSharp.Cv2.CvtColor(window, gray, OpenCvSharp.ColorConversionCodes.BGR2GRAY);
            window.Dispose();
            return gray;
        }
        source = $"Camera {DateTime.Now:HH:mm:ss}";
        return AppState.CaptureGray(out error, out _);
    }

    // the live window at full resolution, for Save Frame: the camera's chunks one under another, as the window shows them
    private OpenCvSharp.Mat? _liveFull;
    private readonly object _liveFullLock = new();

    // View Live slides: the last ConveyorIo.LiveWindowLines camera lines in display lines, the newest at the bottom
    private byte[]? _liveRoll;
    private int _liveRollLines;                 // filled so far (up to the window)
    private int _liveRollWidth;
    private PixelFormat _liveRollFormat;

    public ManualPage()
    {
        InitializeComponent();
        _current = this;

        _cam.StateChanged += OnStateChanged;
        _cam.FrameReady += OnFrameReady;
        ViewOrientation.Changed += () => Dispatcher.BeginInvoke(() =>
        {
            if (_rawShown != null) TestViewer.Source = ViewOrientation.ForDisplay(_rawShown);
        });
        _statsTimer.Tick += (_, _) => RefreshStats();
        _statsTimer.Start();
        _ioTimer.Tick += (_, _) => { DrainEdges(); UpdateCaptureButton(); RefreshIoLive(); };
        _cam.CameraEvent += OnLineEdge;            // the sensor line's edges, at once (the camera sends them)
        _ioTimer.Start();

        _monitor.Configure(AppSettings.Current.Io, EncoderMath.LinesFor(AppSettings.Current.Io.ProductLengthMm, AppSettings.Current.Io.PixelSizeMm, AppSettings.Current.Io.HeightMarginPercent));
        ApplyState(_cam.State);
    }

    // ------------------------------------------------------------------ fast I/O poll (5 Hz)

    /// <summary>
    /// Belt speed from the encoder, photo sensor level and every input line. The GigE reads run on a worker
    /// thread, the busy flag is released in a finally block so one failed poll cannot stop the polling, and
    /// every poll is written to Debug\IoTrace_yyyyMMdd.csv.
    /// </summary>
    private void RefreshIoLive()
    {
        // polled whatever page is shown, so the waveform has no gap when the operator comes back
        if (_ioBusy || _liveBusy) return;
        if (!_cam.IsConnected)
        {
            IoNoteText.Text = "camera not connected";
            ShowNotConnected();
            return;
        }

        // A frame is being captured: no camera reads at all, only redraw the state from camera events.
        if (!_monitor.PollingAllowed)
        {
            ShowCapture(_monitor.Snapshot());
            return;
        }

        _ioBusy = true;
        Task.Run(() =>
        {
            var watch = Stopwatch.StartNew();
            bool haveCounter = false, haveStatus = false;
            long counter = 0, rate = 0, status = 0, lineRate = 0;
            double countsPerSecond = 0, mmPerSecond = 0;
            Dictionary<string, bool?> levels = new();
            string note = "";
            try
            {
                haveCounter = ConveyorIo.SampleEncoder(_cam, AppSettings.Current.Io, out counter, out countsPerSecond, out mmPerSecond);
                int counterCode = _cam.LastReadCode;
                _cam.TryGetInt("TriggerLineRate", out rate);
                haveStatus = _cam.TryGetInt("LineStatusAll", out status);
                _cam.TryGetInt("ResultingLineRate", out lineRate);
                // Each line is selected and read individually: LineStatusAll bit order is not documented for this model.
                levels = _cam.ReadLineLevels("Line0", "Line1", "Line3", "Line4");
                if (!haveCounter) note = "counter read failed " + LineScanCamera.ErrorText(counterCode);

                // Feed the capture sequence monitor with this sample.
                string sensorLine = AppSettings.Current.Io.SensorLine;
                if (haveCounter && levels.TryGetValue(sensorLine, out bool? sensorLevel) && sensorLevel != null)
                {
                    _monitor.OnSample(sensorLevel.Value == AppSettings.Current.Io.SensorActiveHigh, counter, countsPerSecond);
                }

                // Every ~5 s record how the camera's encoder module is configured, so a frozen counter can be
                // told apart from "sources not assigned" (NA) in the trace.
                if (_ioPollCount++ % 25 == 0)
                {
                    string a = _cam.TryGetEnum("EncoderSourceA", out string sa, out _) ? sa : "?";
                    string b = _cam.TryGetEnum("EncoderSourceB", out string sb, out _) ? sb : "?";
                    _encoderConfigNote = $"encA={a} encB={b}";
                }
                note = string.IsNullOrEmpty(note) ? _encoderConfigNote : note + " " + _encoderConfigNote;
            }
            catch (Exception ex)
            {
                note = "poll exception " + ex.GetType().Name + ": " + ex.Message;
            }
            finally
            {
                watch.Stop();
                static string L(Dictionary<string, bool?> d, string k) => d.TryGetValue(k, out bool? v) ? (v == null ? "NA" : v.Value ? "H" : "L") : "NA";
                if (_tracePoll++ % 4 == 0) IoTrace.Write(_cam.State.ToString(), _cam.IsGrabbing, haveCounter, counter, countsPerSecond, mmPerSecond, rate, lineRate,
                    L(levels, "Line0"), L(levels, "Line1"), L(levels, "Line3"), L(levels, "Line4"), status, watch.Elapsed.TotalMilliseconds, _cam.LastReadCode, note);

                bool hc = haveCounter, hs = haveStatus;
                long c = counter, st = status;
                double cps = countsPerSecond, mms = mmPerSecond;
                Dictionary<string, bool?> lv = levels;
                string n = note;
                Dispatcher.BeginInvoke(() =>
                {
                    _ioBusy = false;
                    try
                    {
                        ShowIoLive(hc, c, cps, mms, hs, st, lv, n);
                        ShowCapture(_monitor.Snapshot());
                    }
                    catch (Exception ex)
                    {
                        AppLog.Error("IO", "Manual page update failed", ex);
                    }
                });
            }
        });
    }

    private void ShowIoLive(bool haveCounter, long counter, double countsPerSecond, double mmPerSecond,
        bool haveStatus, long status, Dictionary<string, bool?> levels, string note)
    {
        ConveyorIoConfig cfg = AppSettings.Current.Io;
        Wave.SetLabel("Line0", "Line0 03/04" + Use("Line0", cfg));
        Wave.SetLabel("Line1", "Line1 09/10" + Use("Line1", cfg));
        Wave.SetLabel("Line3", "Line3 06/07" + Use("Line3", cfg));
        Wave.SetLabel("Line4", "Line4 08/12" + Use("Line4", cfg));
        Wave.AddSample(DateTime.Now, levels, cfg.UseEncoder && haveCounter ? mmPerSecond : null);

        // one line for what the waves do not say
        string encoder = !cfg.UseEncoder ? $"Encoder  not used ({cfg.InternalLineRateHz} Hz internal line rate)"
            : !haveCounter ? "Encoder  READ FAIL " + note
            : _encoderConfigNote.Contains("encA=NA") || _encoderConfigNote.Contains("encB=NA")
                ? $"Encoder  counter {counter:N0}, not set up: Device > Apply To Camera"
                : $"Encoder  counter {counter:N0}, {countsPerSecond:N0} counts/s, {mmPerSecond:F1} mm/s";
        levels.TryGetValue(cfg.SensorLine, out bool? sensor);
        string sensorText = !cfg.UseSensor ? "Sensor   not used (Capture button)"
            : sensor == null ? $"Sensor   {cfg.SensorLine} not read"
            : $"Sensor   {cfg.SensorLine} {(sensor.Value == cfg.SensorActiveHigh ? "product detected" : "idle")}";
        IoNoteText.Text = encoder + Environment.NewLine + sensorText;
        IoNoteText.Foreground = cfg.UseEncoder && !haveCounter ? (Brush)FindResource("RedBrush") : (Brush)FindResource("MutedBrush");
    }

    /// <summary>What a line is used for, after its name on the waveform.</summary>
    private static string Use(string line, ConveyorIoConfig cfg) =>
        cfg.UseSensor && cfg.SensorLine == line ? "  sensor"
        : cfg.UseEncoder && cfg.EncoderLineA == line ? "  enc A"
        : cfg.UseEncoder && cfg.EncoderLineB == line ? "  enc B" : "";

    /// <summary>
    /// An edge event from the camera ("Line0FallingEdge"...), on the SDK's thread: only queued, with the time it came.
    /// </summary>
    private void OnLineEdge(string name)
    {
        bool rising = name.EndsWith("RisingEdge", StringComparison.OrdinalIgnoreCase);
        if (!rising && !name.EndsWith("FallingEdge", StringComparison.OrdinalIgnoreCase)) return;
        if (_edges.Count > 20000) return;                              // the page is not being drawn: drop, never grow
        _edges.Enqueue((DateTime.Now, name[..^(rising ? "RisingEdge".Length : "FallingEdge".Length)], rising));
    }

    /// <summary>The edges queued since the last tick: onto the waveform in one go.</summary>
    private void DrainEdges()
    {
        if (_edges.IsEmpty) return;
        var batch = new List<(DateTime, string, bool)>();
        while (_edges.TryDequeue(out var e)) batch.Add(e);
        Wave.AddEdges(batch);
    }

    private void TimeDivOut_Click(object sender, RoutedEventArgs e) => TimeDivText.Text = Wave.Zoom(-1);

    private void TimeDivIn_Click(object sender, RoutedEventArgs e) => TimeDivText.Text = Wave.Zoom(+1);

    private void WaveRun_Click(object sender, RoutedEventArgs e)
    {
        Wave.Stopped = !Wave.Stopped;
        WaveRunIcon.Icon = Wave.Stopped ? FontAwesome.Sharp.IconChar.Play : FontAwesome.Sharp.IconChar.Pause;
        WaveRunButton.ToolTip = Wave.Stopped ? "Run the waveform again" : "Stop the waveform (hold what it shows)";
    }

    // ------------------------------------------------------------------ capture test (right side)

    private void ShowNotConnected()
    {
        PhaseBanner.Background = (Brush)FindResource("MutedBrush");
        PhaseTitle.Text = "CAMERA NOT CONNECTED";
        PhaseDetail.Text = _cam.StateMessage;
        PhaseProgress.Value = 0;
        MainWindow.Of(this)?.ShowCaptureWarning("");
    }

    /// <summary>Banner, progress bar and the four step tiles for the current point of the capture sequence.</summary>
    private void ShowCapture(CaptureSnapshot s)
    {
        string brush = s.Phase switch
        {
            CapturePhase.Delay => "AmberBrush",
            CapturePhase.Capturing => "GreenBrush",
            CapturePhase.Transfer => "AccentBrush",
            CapturePhase.Done => "AccentBrush",
            CapturePhase.Aborted => "RedBrush",
            _ => "MutedBrush"
        };
        if (s.Paused) brush = "RedBrush";

        bool live = ConveyorIo.LiveViewActive && _cam.IsGrabbing;
        if (live) brush = "AccentBrush";

        PhaseBanner.Background = (Brush)FindResource(brush);
        PhaseTitle.Text = !_cam.IsGrabbing ? "GRAB STOPPED" : live ? "LIVE VIEW" : s.Title;
        PhaseDetail.Text = !_cam.IsGrabbing ? "Press Start Grab."
            : live ? (ConveyorIo.LiveToScale ? "Lines from the encoder: to scale, moves with the belt. Stop Live to go back."
                                             : $"Lines at Belt Speed / Pixel Size: to scale while the belt runs at {AppSettings.Current.Io.BeltSpeedMmS:0.#} mm/s. Stop Live to go back.")
            : s.Detail;
        UpdateLiveButton();
        PhaseProgress.Value = s.Progress < 0 ? 0 : s.Progress * 100.0;
        MainWindow.Of(this)?.ShowCaptureWarning(s.Warning);         // lines dropped, a product lost: in the footer

        Step1Text.Text = s.SensorStep;
        Step2Text.Text = s.DelayStep;
        Step3Text.Text = s.CaptureStep;
        Step4Text.Text = s.FrameStep;
        MarkStep(Step1Border, s.ActiveStep == 1);
        MarkStep(Step2Border, s.ActiveStep == 2);
        MarkStep(Step3Border, s.ActiveStep == 3);
        MarkStep(Step4Border, s.ActiveStep == 4);
    }

    private void MarkStep(Border border, bool active)
    {
        border.BorderBrush = (Brush)FindResource(active ? "AccentBrush" : "BorderBrush");
        border.BorderThickness = new Thickness(active ? 3 : 1);
    }

    private void OnFrameReady(FrameInfo frame)
    {
        // on the grab thread, before the next chunk replaces this one: the full-resolution live window grows by it
        SlideLiveFull();
        Dispatcher.BeginInvoke(() =>
        {
            TestViewer.SourceScale = frame.DisplayScale;
            bool live = ConveyorIo.LiveViewActive;
            if (!live) _liveRoll = null;                                // the next View Live starts an empty window
            _rawShown = live ? SlideLive(frame) : frame.Bitmap;
            ShownPicture = _rawShown;
            ShownScale = frame.DisplayScale;
            TestViewer.Source = ViewOrientation.ForDisplay(_rawShown);
            TestImageInfo.Text = live
                ? $"Live   last {_liveRollLines * frame.DisplayScale} of {ConveyorIo.LiveWindowLines} lines (Lines per Frame)   {frame.Width} px   {frame.PixelFormat}   {DateTime.Now:HH:mm:ss.fff}"
                : $"Frame #{frame.FrameNumber}   {frame.Width} x {frame.Height}" + (frame.LineFill > 1.001 ? $" (filled x{frame.LineFill:F2})" : "") + $"   {frame.PixelFormat}   {DateTime.Now:HH:mm:ss.fff}";

            // Live view frames (two per second, not to scale) are never auto-saved.
            if (AutoSaveCheck.IsChecked == true && !ConveyorIo.LiveViewActive)
            {
                SaveAsync(ImageFormatType.Png);
            }
        });
    }

    /// <summary>
    /// View Live as a sliding window: the short frame just come is put under what was shown, and the oldest lines
    /// go once the window (Live View Window, Setting) is full, so the film moves through the picture.
    /// </summary>
    private unsafe System.Windows.Media.Imaging.BitmapSource SlideLive(FrameInfo frame)
    {
        System.Windows.Media.Imaging.BitmapSource b = frame.Bitmap;
        int width = b.PixelWidth, height = b.PixelHeight;
        int stride = (width * b.Format.BitsPerPixel + 7) / 8;
        int window = (int)Math.Max(height, ConveyorIo.LiveWindowLines / Math.Max(1, frame.DisplayScale));
        if (_liveRoll == null || _liveRollWidth != width || _liveRollFormat != b.Format || _liveRoll.Length != stride * window)
        {
            _liveRoll = new byte[stride * window];
            _liveRollLines = 0;
            _liveRollWidth = width;
            _liveRollFormat = b.Format;
        }

        int keep = Math.Min(_liveRollLines, window - height);          // the newest of the lines shown so far
        if (keep < _liveRollLines) Array.Copy(_liveRoll, (_liveRollLines - keep) * stride, _liveRoll, 0, keep * stride);
        b.CopyPixels(new Int32Rect(0, 0, width, height), _liveRoll, stride, keep * stride);
        _liveRollLines = keep + height;

        System.Windows.Media.Imaging.BitmapSource shown;
        fixed (byte* p = _liveRoll)
        {
            shown = System.Windows.Media.Imaging.BitmapSource.Create(width, _liveRollLines, b.DpiX, b.DpiY, b.Format, b.Palette,
                (IntPtr)p, _liveRollLines * stride, stride);
        }
        shown.Freeze();
        return shown;
    }

    // ------------------------------------------------------------------ frame saving

    private void Snap_Click(object sender, RoutedEventArgs e)
    {
        SaveAsync(ImageFormatType.Png);
    }

    /// <summary>
    /// View Live: the chunk just come (full resolution, BGR) put under the full-resolution window, the oldest lines
    /// dropped past Lines per Frame, so Save Frame saves the whole window as it is shown, not the last chunk.
    /// </summary>
    private void SlideLiveFull()
    {
        if (!ConveyorIo.LiveViewActive)
        {
            lock (_liveFullLock) { _liveFull?.Dispose(); _liveFull = null; }
            return;
        }
        using OpenCvSharp.Mat? chunk = _cam.GetLastFrameBgr(out _, out _);
        if (chunk == null || chunk.Empty()) return;
        int window = (int)Math.Max(chunk.Rows, ConveyorIo.LiveWindowLines);
        lock (_liveFullLock)
        {
            OpenCvSharp.Mat? old = _liveFull;
            if (old != null && (old.Cols != chunk.Cols || old.Type() != chunk.Type())) { old.Dispose(); old = null; }
            int keep = old == null ? 0 : Math.Min(old.Rows, window - chunk.Rows);
            var next = new OpenCvSharp.Mat(keep + chunk.Rows, chunk.Cols, chunk.Type());
            if (keep > 0)
            {
                using OpenCvSharp.Mat tail = old!.RowRange(old.Rows - keep, old.Rows);
                using OpenCvSharp.Mat top = next.RowRange(0, keep);
                tail.CopyTo(top);
            }
            using (OpenCvSharp.Mat bottom = next.RowRange(keep, keep + chunk.Rows)) chunk.CopyTo(bottom);
            old?.Dispose();
            _liveFull = next;
        }
    }

    /// <summary>
    /// The full-resolution live window while it is what the page shows: during View Live, and after Stop Live until the
    /// next frame comes (it can take tens of seconds); a copy the caller owns, null once a frame replaced it.
    /// </summary>
    private OpenCvSharp.Mat? LiveWindowCopy()
    {
        lock (_liveFullLock) return _liveFull?.Clone();
    }

    private void SaveAsync(ImageFormatType type)
    {
        // Encoding a full-resolution line scan frame can take seconds; never block the UI,
        // and never let two saves run at the same time.
        if (Interlocked.CompareExchange(ref _saving, 1, 0) != 0)
        {
            return;
        }

        SaveStatusText.Text = "Saving...";
        SaveStatusText.Foreground = (Brush)FindResource("MutedBrush");
        string folder = AppSettings.Current.SaveFolder;

        OpenCvSharp.Mat? window = LiveWindowCopy();                   // the live window shown: all of it, not its last chunk
        Task.Run(() =>
        {
            bool ok;
            string path = "", error = "";
            if (window != null)
            {
                using (window)
                {
                    try
                    {
                        System.IO.Directory.CreateDirectory(folder);
                        path = System.IO.Path.Combine(folder, $"LineScan_{DateTime.Now:yyyyMMdd_HHmmss_fff}_Live.png");
                        ok = OpenCvSharp.Cv2.ImWrite(path, window);
                        if (ok) AppLog.Info("CAMERA", $"Live window saved ({window.Cols} x {window.Rows}): {path}");
                        else error = "could not write " + path;
                    }
                    catch (Exception ex)
                    {
                        ok = false;
                        error = ex.Message;
                    }
                }
            }
            else ok = _cam.SaveLastFrame(folder, type, out path, out error);
            Dispatcher.BeginInvoke(() =>
            {
                SaveStatusText.Text = ok ? "Saved: " + System.IO.Path.GetFileName(path) : "Save failed: " + error;
                SaveStatusText.Foreground = ok ? (Brush)FindResource("GreenBrush") : (Brush)FindResource("RedBrush");
                Interlocked.Exchange(ref _saving, 0);
            });
        });
    }

    // ------------------------------------------------------------------ acquisition numbers (every 2 s)

    private void RefreshStats()
    {
        if (!IsVisible || _statsBusy || _liveBusy) return;
        if (!_cam.IsConnected)
        {
            StatsText.Text = "-";
            return;
        }
        if (!_monitor.PollingAllowed) return;

        _statsBusy = true;
        Task.Run(() =>
        {
            IoStatus io = new();
            bool haveHeight = false;
            long height = 0;
            try
            {
                io = ConveyorIo.ReadStatus(_cam, AppSettings.Current.Io);
                haveHeight = _cam.TryGetInt("Height", out height);
                if (haveHeight) _monitor.Configure(AppSettings.Current.Io, height);
            }
            catch (Exception ex)
            {
                AppLog.Error("IO", "Status read failed", ex);
            }
            finally
            {
                IoStatus s = io;
                bool hh = haveHeight;
                long h = height;
                Dispatcher.BeginInvoke(() =>
                {
                    _statsBusy = false;
                    ShowStats(s, hh, h);
                });
            }
        });
    }

    private void ShowStats(IoStatus io, bool haveHeight, long height)
    {
        double expectedPeriod = io.ResultingLineRate > 0 && haveHeight ? height / (double)io.ResultingLineRate : 0;
        string age = _cam.LastFrameTime == DateTime.MinValue ? "none yet" : $"{(DateTime.Now - _cam.LastFrameTime).TotalSeconds:F1} s ago";
        string size = _cam.LastFrameWidth > 0 ? $"{_cam.LastFrameWidth} x {_cam.LastFrameHeight} {_cam.LastPixelFormat}" : "no frame yet";
        string exposure = io.ExposureTooLong
            ? $"{io.ExposureUs:F0} us  TOO LONG (max {io.MaxExposureUs:F0} us at this speed)"
            : $"{io.ExposureUs:F0} us" + (io.MaxExposureUs > 0 ? $"  (max {io.MaxExposureUs:F0} us)" : "");

        string mode = ConveyorIo.LiveViewActive ? "live view" : ConveyorIo.ManualTriggerActive ? "capture button" : _cam.ProductMode ? "sensor trigger" : "free run";
        StatsText.Text = string.Join(Environment.NewLine,
            $"Line rate     {io.ResultingLineRate:N0} Hz",
            $"Exposure      {exposure}",
            $"Mode          {mode}",
            $"Frames        {_cam.FrameCount:N0}",
            $"Products      {io.ProductCount}",
            $"Lost packets  {_cam.LastLostPackets}",
            $"Last frame    {age}" + (expectedPeriod > 0 ? $"  (one frame = {expectedPeriod:F1} s)" : ""),
            $"Frame size    {size}");
        StatsText.Foreground = io.ExposureTooLong || _cam.LastLostPackets > 0 ? (Brush)FindResource("RedBrush") : (Brush)FindResource("TextBrush");
    }

    // ------------------------------------------------------------------ state / buttons

    private void OnStateChanged(CameraState state, string message)
    {
        Dispatcher.BeginInvoke(() => ApplyState(state));
    }

    private void ApplyState(CameraState state)
    {
        bool connected = state == CameraState.Connected || state == CameraState.Grabbing;
        StartGrabButton.IsEnabled = state == CameraState.Connected;
        StopGrabButton.IsEnabled = state == CameraState.Grabbing;
        ResetEncoderButton.IsEnabled = connected;
        SnapButton.IsEnabled = connected;
        UpdateCaptureButton();
        UpdateLiveButton();
        if (!connected) ShowNotConnected();
    }

    // ------------------------------------------------------------------ live view

    private void UpdateLiveButton()
    {
        if (_liveBusy) return;
        string text = ConveyorIo.LiveViewActive ? "Stop Live" : "View Live";
        if (!Equals(LiveButton.Content, text))
        {
            LiveButton.Content = text;
            LiveButton.Style = (Style)FindResource(ConveyorIo.LiveViewActive ? "DangerButton" : "AccentButton");
        }
        LiveButton.IsEnabled = _cam.IsConnected;
    }

    /// <summary>
    /// View Live: remember the camera setup, then free run with a short frame. Stop Live: put that setup back
    /// (or the saved one when there is nothing remembered). The camera work runs on a worker thread.
    /// </summary>
    private void Live_Click(object sender, RoutedEventArgs e)
    {
        if (_liveBusy || !_cam.IsConnected) return;

        bool start = !ConveyorIo.LiveViewActive;
        _liveBusy = true;
        LiveButton.IsEnabled = false;
        LiveButton.Content = start ? "Starting..." : "Stopping...";

        Task.Run(() =>
        {
            var errors = new List<string>();
            try
            {
                // A poll that is already running switches TriggerSelector, and so does this: let it finish first.
                for (int i = 0; i < 50 && (_ioBusy || _statsBusy); i++) Thread.Sleep(20);

                errors = start ? ConveyorIo.StartLiveView(_cam, out _) : ConveyorIo.StopLiveView(_cam);
                if (!start && _cam.TryGetInt("Height", out long height)) _monitor.Configure(AppSettings.Current.Io, height);
            }
            catch (Exception ex)
            {
                errors.Add(ex.Message);
                AppLog.Error("IO", "Live view switch failed", ex);
            }
            finally
            {
                List<string> shown = errors;
                Dispatcher.BeginInvoke(() =>
                {
                    _liveBusy = false;
                    UpdateLiveButton();
                    if (shown.Count > 0)
                    {
                        MessageBox.Show((start ? "View Live" : "Stop Live") + " - not applied:\n\n- " + string.Join("\n- ", shown), "Film Vision", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                });
            }
        });
    }

    // ------------------------------------------------------------------ manual trigger

    private bool _captureBusy;

    /// <summary>
    /// Capture only with Use Sensor off: with the sensor on it would take the frame trigger from the sensor (Software)
    /// until the next profile applied, so the button is greyed. Checked every tick, as Use Sensor is set on another page.
    /// </summary>
    private void UpdateCaptureButton() =>
        CaptureButton.IsEnabled = _cam.IsConnected && !_captureBusy && !AppSettings.Current.Io.UseSensor;

    /// <summary>
    /// Capture (Manual trigger): one frame starts now instead of at a sensor edge. Live view is left first; the
    /// frame trigger becomes Software (ConveyorIo.StartManualTrigger, once) and the press goes the way the sensor's
    /// edge goes (CaptureMonitor.ProductDetected), so the steps and the picture show as for a product.
    /// </summary>
    private void Capture_Click(object sender, RoutedEventArgs e)
    {
        if (_captureBusy || !_cam.IsConnected || AppSettings.Current.Io.UseSensor) return;
        _captureBusy = true;
        CaptureButton.IsEnabled = false;

        Task.Run(() =>
        {
            var errors = new List<string>();
            string what = "";
            try
            {
                for (int i = 0; i < 50 && (_ioBusy || _statsBusy); i++) Thread.Sleep(20);
                if (ConveyorIo.LiveViewActive) errors.AddRange(ConveyorIo.StopLiveView(_cam));
                if (!ConveyorIo.ManualTriggerActive) errors.AddRange(ConveyorIo.StartManualTrigger(_cam));
                if (_cam.TryGetInt("Height", out long height)) _monitor.Configure(AppSettings.Current.Io, height);
                what = _monitor.ProductDetected("Capture button");
            }
            catch (Exception ex)
            {
                errors.Add(ex.Message);
                AppLog.Error("IO", "Capture (Manual trigger) failed", ex);
            }
            finally
            {
                List<string> shown = errors;
                string said = what;
                Dispatcher.BeginInvoke(() =>
                {
                    _captureBusy = false;
                    UpdateCaptureButton();
                    UpdateLiveButton();
                    SaveStatusText.Text = shown.Count > 0 ? "Capture: " + string.Join(" | ", shown) : "Capture: " + said;
                    SaveStatusText.Foreground = (Brush)FindResource(shown.Count > 0 ? "RedBrush" : "MutedBrush");
                });
            }
        });
    }

    private void StartGrab_Click(object sender, RoutedEventArgs e)
    {
        if (!_cam.StartGrab())
        {
            MessageBox.Show("Start Grab failed: " + _cam.LastError, "Film Vision", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void StopGrab_Click(object sender, RoutedEventArgs e) => _cam.StopGrab();

    private void Reconnect_Click(object sender, RoutedEventArgs e) => _cam.RequestReconnect();

    private void ResetEncoder_Click(object sender, RoutedEventArgs e)
    {
        if (!ConveyorIo.ResetEncoderCounter(_cam))
        {
            MessageBox.Show("Encoder counter reset failed: " + _cam.LastError, "Film Vision", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        _cam.ResetProductCount();
        _monitor.ResetCounters();
        RefreshStats();
    }

}
