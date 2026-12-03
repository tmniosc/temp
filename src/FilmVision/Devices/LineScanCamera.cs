using System.Diagnostics;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FilmVision.Core;
using MvCameraControl;

namespace FilmVision.Devices;

public enum CameraState
{
    Disconnected,
    Searching,
    Connected,
    Grabbing
}

/// <summary>A display-ready frame plus the statistics that belong to it.</summary>
public sealed class FrameInfo
{
    public BitmapSource Bitmap { get; init; } = null!;
    public uint Width { get; init; }
    public uint Height { get; init; }
    public string PixelFormat { get; init; } = "";
    public ulong FrameNumber { get; init; }
    public uint LostPackets { get; init; }
    public int DisplayScale { get; init; }
    public double MeasuredFps { get; init; }
    /// <summary>How many times its lines the frame was given, black ones for those the camera dropped (1 = as it came).</summary>
    public double LineFill { get; init; } = 1;
}

/// <summary>
/// Hikrobot GigE line scan camera (MV-CL084-B1NC family) wrapper on the MvCameraControl .NET SDK.
///
/// Lifecycle: <see cref="Start"/> initialises the SDK and runs a background connect loop that
/// finds the camera, opens it, starts grabbing (optional) and reconnects after a cable pull.
/// The grab thread converts every frame to an 8-bit display bitmap (downscaled so the width
/// stays at or below 4096 px) and keeps a full-resolution clone for saving and for the inspection.
/// </summary>
public sealed class LineScanCamera : IDisposable
{
    public static LineScanCamera Instance { get; } = new();

    private const string Cat = "CAMERA";
    /// <summary>
    /// Widest display bitmap. 8192 px frames are shown at 1/2: one Bayer cell per display pixel, which is what
    /// the zoom on the Test and Manual pages magnifies (at 2048 a solder joint was only 7 px across).
    /// </summary>
    private const int MaxDisplayWidth = 4096;
    private const uint GigEEnumTimeoutMs = 2000;
    private const int ReconnectIntervalMs = 3000;

    /// <summary>
    /// How long the camera keeps its control channel reserved after the last heartbeat. The camera default is
    /// 60 s: when the process is killed (Visual Studio "Stop Debugging", crash, power loss) nothing can open the
    /// camera for a full minute (0x80000203 access denied). 5 s frees it almost at once.
    /// </summary>
    private const int HeartbeatTimeoutMs = 5000;

    private const DeviceTLayerType EnumLayers =
        DeviceTLayerType.MvGigEDevice | DeviceTLayerType.MvUsbDevice | DeviceTLayerType.MvGenTLGigEDevice;

    private readonly object _deviceLock = new();
    private readonly object _frameLock = new();
    private readonly Stopwatch _fpsWatch = new();

    private IDevice? _device;
    private Thread? _connectThread;
    private Thread? _grabThread;
    private IFrameOut? _lastFrame;
    // Lines the camera dropped (CaptureMonitor's frame check, at FrameEnd): the next frame gets this many times its
    // lines, the ones it has as they came and BLACK lines added under them for the missing ones (nothing is made up,
    // nothing moved), so the frame has the height it should and what is missing shows.
    private double _pendingFill = 1;
    private double _lastFill = 1;

    /// <summary>Fill the next frame with black lines to this many times its lines (the lines it should have / the lines it has).</summary>
    public void FillNextFrame(double factor)
    {
        lock (_frameLock) _pendingFill = factor > 1.001 && factor < 20 ? factor : 1;
    }

    /// <summary>The fill given to the last frame (1 = none).</summary>
    public double LastLineFill { get { lock (_frameLock) return _lastFill; } }

    /// <summary>The frame as it came with black lines added for the ones the camera dropped, half above it and half
    /// below so the print stays in the middle, or the frame itself.</summary>
    private static OpenCvSharp.Mat Fill(OpenCvSharp.Mat frame, double fill)
    {
        if (fill <= 1.001) return frame;
        int lines = (int)Math.Round(frame.Height * fill);
        var filled = new OpenCvSharp.Mat(lines, frame.Width, frame.Type(), OpenCvSharp.Scalar.All(0));
        using (OpenCvSharp.Mat middle = filled[new OpenCvSharp.Rect(0, (lines - frame.Height) / 2, frame.Width, frame.Height)]) frame.CopyTo(middle);
        frame.Dispose();
        return filled;
    }

    /// <summary>The display bitmap filled the same way: black lines added, half above it and half below.</summary>
    private static BitmapSource Fill(BitmapSource bitmap, double fill)
    {
        int width = bitmap.PixelWidth, height = bitmap.PixelHeight;
        int stride = (width * bitmap.Format.BitsPerPixel + 7) / 8;
        int lines = (int)Math.Round(height * fill);
        byte[] filled = new byte[stride * lines];                             // black round the lines the camera made
        bitmap.CopyPixels(filled, stride, (lines - height) / 2 * stride);
        BitmapSource result = BitmapSource.Create(width, filled.Length / stride, bitmap.DpiX, bitmap.DpiY, bitmap.Format, bitmap.Palette, filled, stride);
        result.Freeze();
        return result;
    }

    private volatile bool _exit;
    private volatile bool _grabbing;
    private volatile bool _connected;
    private volatile bool _teardownRequested;
    private bool _sdkReady;
    private double _fps;

    private LineScanCamera()
    {
    }

    // ------------------------------------------------------------------ public surface

    /// <summary>Serial number to connect to. Empty = first camera that answers.</summary>
    public string PreferredSerial { get; set; } = "";

    /// <summary>Start grabbing as soon as the camera opens.</summary>
    public bool AutoStartGrab { get; set; } = true;

    public CameraState State { get; private set; } = CameraState.Disconnected;
    public string StateMessage { get; private set; } = "Not started";
    public bool IsConnected => _connected && _device != null;
    public bool IsGrabbing => _grabbing;
    public string LastError { get; private set; } = "";

    /// <summary>SDK return code of the most recent failed parameter read (0 = last read succeeded, -1 = exception / no device).</summary>
    public int LastReadCode { get; private set; }

    public string ModelName { get; private set; } = "";
    public string SerialNumber { get; private set; } = "";
    public string FirmwareVersion { get; private set; } = "";
    public string UserId { get; private set; } = "";
    public string IpAddress { get; private set; } = "";
    public string NicAddress { get; private set; } = "";
    public string SdkVersion { get; private set; } = "";

    public ulong FrameCount { get; private set; }

    /// <summary>True while the frame trigger comes from the photo sensor: every frame is one product.</summary>
    public bool ProductMode { get; set; }

    /// <summary>Frames received since product mode was armed (one frame = one product).</summary>
    public long ProductCount { get; private set; }

    public uint LastLostPackets { get; private set; }
    public uint LastFrameWidth { get; private set; }
    public uint LastFrameHeight { get; private set; }
    public string LastPixelFormat { get; private set; } = "";
    public int TimeoutCount { get; private set; }
    public DateTime LastFrameTime { get; private set; } = DateTime.MinValue;

    /// <summary>The reduced picture of the last frame, as the camera read it. Used by the View Rotation dialog.</summary>
    public BitmapSource? LastPreview { get; private set; }
    public DateTime GrabStartTime { get; private set; } = DateTime.MinValue;

    /// <summary>Raised on a background thread. UI must marshal to its dispatcher.</summary>
    public event Action<CameraState, string>? StateChanged;

    /// <summary>Raised on the grab thread with a frozen bitmap. UI must marshal to its dispatcher.</summary>
    public event Action<FrameInfo>? FrameReady;

    /// <summary>Camera-side event (frame start / frame end / trigger accepted ...), raised on an SDK thread with the event name.</summary>
    public event Action<string>? CameraEvent;

    /// <summary>Raised after the camera is opened and identity has been read.</summary>
    public event Action? Connected;

    public void Start()
    {
        if (_connectThread != null) return;

        try
        {
            SDKSystem.Initialize();
            _sdkReady = true;
            SdkVersion = SafeSdkVersion();
            AppLog.Info(Cat, $"SDK initialized (runtime {SdkVersion})");
        }
        catch (Exception ex)
        {
            AppLog.Error(Cat, "SDK initialize FAILED. The MVS client/runtime must be installed on this PC", ex);
            SetState(CameraState.Disconnected, "SDK runtime missing");
        }

        try { DeviceEnumerator.SetGigEDeviceEnumTimeout(GigEEnumTimeoutMs); } catch { }

        _connectThread = new Thread(ConnectLoop) { IsBackground = true, Name = "CameraConnect" };
        _connectThread.Start();
    }

    /// <summary>Close the current connection (if any) and search again.</summary>
    public void RequestReconnect()
    {
        AppLog.Info(Cat, "Reconnect requested");
        _teardownRequested = true;
    }

    public bool StartGrab()
    {
        if (_grabbing) return true;
        IDevice? dev = _device;
        if (dev == null || !_connected)
        {
            LastError = "Camera is not connected";
            return false;
        }

        int ret;
        lock (_deviceLock)
        {
            try
            {
                dev.Parameters.SetEnumValueByString("AcquisitionMode", "Continuous");
                ret = dev.StreamGrabber.StartGrabbing();
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                AppLog.Error(Cat, "StartGrabbing threw", ex);
                return false;
            }
        }

        if (ret != MvError.MV_OK)
        {
            LastError = ErrorText(ret);
            AppLog.Error(Cat, $"StartGrabbing failed: {LastError}");
            return false;
        }

        _fps = 0;
        _fpsWatch.Restart();
        LastFrameTime = DateTime.MinValue;
        GrabStartTime = DateTime.Now;
        TimeoutCount = 0;
        _grabbing = true;
        _grabThread = new Thread(GrabLoop) { IsBackground = true, Name = "CameraGrab" };
        _grabThread.Start();

        SetState(CameraState.Grabbing, "Grabbing");
        return true;
    }

    public void StopGrab()
    {
        if (!_grabbing) return;
        StopGrabInternal();
        if (_connected)
        {
            SetState(CameraState.Connected, "Grab stopped");
        }
    }

    /// <summary>
    /// Discard the frame the camera is capturing and arm it again: acquisition is stopped (the partial frame is
    /// dropped) and restarted. The state stays Grabbing so the pages do not flicker.
    /// </summary>
    public bool AbortFrame(string reason)
    {
        if (!_grabbing) return false;
        AppLog.Warn(Cat, "Frame aborted: " + reason);
        StopGrabInternal();
        return StartGrab();
    }

    /// <summary>Turn both frame and line trigger off so the camera free-runs at its line rate.</summary>
    public bool SetFreeRun()
    {
        bool ok = SetTrigger("FrameBurstStart", "Off", null);
        ok &= SetTrigger("LineStart", "Off", null);
        return ok;
    }

    /// <summary>Configure one trigger selector (FrameBurstStart or LineStart).</summary>
    public bool SetTrigger(string selector, string mode, string? source)
    {
        if (!SetEnum("TriggerSelector", selector)) return false;
        if (!SetEnum("TriggerMode", mode)) return false;
        if (!string.IsNullOrWhiteSpace(source) && !SetEnum("TriggerSource", source)) return false;
        return true;
    }

    public bool SoftwareTrigger()
    {
        // The software trigger belongs to the frame trigger (FrameBurstStart).
        SetEnum("TriggerSelector", "FrameBurstStart");
        return Execute("TriggerSoftware");
    }

    /// <summary>Save the most recent full-resolution frame. Bayer data is de-mosaiced by the SDK.</summary>
    public bool SaveLastFrame(string folder, ImageFormatType type, out string path, out string error)
    {
        path = "";
        error = "";
        IDevice? dev = _device;
        if (dev == null)
        {
            error = "Camera is not connected";
            return false;
        }

        lock (_frameLock)
        {
            if (_lastFrame == null)
            {
                error = "No frame has been received yet";
                return false;
            }

            try
            {
                Directory.CreateDirectory(folder);
                string ext = type switch
                {
                    ImageFormatType.Bmp => "bmp",
                    ImageFormatType.Png => "png",
                    ImageFormatType.Tiff => "tif",
                    _ => "jpg"
                };
                path = Path.Combine(folder, $"LineScan_{DateTime.Now:yyyyMMdd_HHmmss_fff}_F{_lastFrame.FrameNum}.{ext}");

                if (_lastFill > 1.001)
                {
                    // filled with black lines for dropped ones: saved as it is shown and inspected
                    using OpenCvSharp.Mat? filled = GetLastFrameBgr(out _, out error);
                    if (filled == null) return false;
                    OpenCvSharp.Cv2.ImWrite(path, filled);
                    AppLog.Info(Cat, $"Image saved (filled x{_lastFill:F2} with black lines for dropped ones): {path}");
                    return true;
                }

                var info = new ImageFormatInfo { FormatType = type, JpegQuality = 90 };
                int ret = dev.ImageSaver.SaveImageToFile(path, _lastFrame.Image, info, CFAMethod.Optimal);
                if (ret != MvError.MV_OK)
                {
                    error = ErrorText(ret);
                    AppLog.Error(Cat, $"Save image failed: {error}");
                    return false;
                }

                AppLog.Info(Cat, $"Image saved: {path}");
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                AppLog.Error(Cat, "Save image threw", ex);
                return false;
            }
        }
    }

    /// <summary>
    /// Full-resolution copy of the most recent frame as BGR 8UC3, the form the solder inspection works on.
    /// Bayer data is de-mosaiced by OpenCV. Returns null (with the reason) when no frame has been received or
    /// the pixel format is not supported. The caller owns the returned image.
    /// </summary>
    public OpenCvSharp.Mat? GetLastFrameBgr(out ulong frameNumber, out string error)
    {
        frameNumber = 0;
        error = "";

        lock (_frameLock)
        {
            if (_lastFrame == null)
            {
                error = "No frame has been received yet";
                return null;
            }

            try
            {
                IImage image = _lastFrame.Image;
                frameNumber = _lastFrame.FrameNum;
                int width = (int)image.Width;
                int height = (int)image.Height;

                // OpenCV names a Bayer pattern after the second row, GenICam after the first:
                // GenICam BayerRG (R G / G B) is OpenCV "BayerBG", and so on.
                OpenCvSharp.MatType type = OpenCvSharp.MatType.CV_8UC1;
                OpenCvSharp.ColorConversionCodes? code;
                switch (image.PixelType)
                {
                    case MvGvspPixelType.PixelType_Gvsp_BayerRG8: code = OpenCvSharp.ColorConversionCodes.BayerBG2BGR; break;
                    case MvGvspPixelType.PixelType_Gvsp_BayerGB8: code = OpenCvSharp.ColorConversionCodes.BayerGR2BGR; break;
                    case MvGvspPixelType.PixelType_Gvsp_BayerGR8: code = OpenCvSharp.ColorConversionCodes.BayerGB2BGR; break;
                    case MvGvspPixelType.PixelType_Gvsp_BayerBG8: code = OpenCvSharp.ColorConversionCodes.BayerRG2BGR; break;
                    case MvGvspPixelType.PixelType_Gvsp_Mono8: code = OpenCvSharp.ColorConversionCodes.GRAY2BGR; break;
                    case MvGvspPixelType.PixelType_Gvsp_RGB8_Packed: type = OpenCvSharp.MatType.CV_8UC3; code = OpenCvSharp.ColorConversionCodes.RGB2BGR; break;
                    case MvGvspPixelType.PixelType_Gvsp_BGR8_Packed: type = OpenCvSharp.MatType.CV_8UC3; code = null; break;
                    default:
                        error = "Pixel format " + image.PixelType + " is not supported by the inspection";
                        return null;
                }

                unsafe
                {
                    IntPtr ptr = image.PixelDataPtr;
                    byte[]? managed = ptr == IntPtr.Zero ? image.PixelData : null;
                    fixed (byte* pinned = managed)
                    {
                        IntPtr data = ptr != IntPtr.Zero ? ptr : (IntPtr)pinned;
                        if (data == IntPtr.Zero)
                        {
                            error = "The frame has no pixel data";
                            return null;
                        }

                        // A header over the SDK buffer; the conversion below writes a buffer of its own.
                        using OpenCvSharp.Mat raw = OpenCvSharp.Mat.FromPixelData(height, width, type, data);
                        if (code == null) return Fill(raw.Clone(), _lastFill);

                        var bgr = new OpenCvSharp.Mat();
                        OpenCvSharp.Cv2.CvtColor(raw, bgr, code.Value);
                        return Fill(bgr, _lastFill);
                    }
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                AppLog.Error(Cat, "Frame conversion to BGR failed", ex);
                return null;
            }
        }
    }

    // ------------------------------------------------------------------ parameter access

    public bool TryGetInt(string name, out long value, out long min, out long max, out long inc)
    {
        value = min = max = inc = 0;
        IDevice? dev = _device;
        if (dev == null) return false;
        lock (_deviceLock)
        {
            try
            {
                int ret = dev.Parameters.GetIntValue(name, out IIntValue v);
                LastReadCode = ret;
                if (ret != MvError.MV_OK || v == null) return false;
                value = (long)v.CurValue;
                min = (long)v.Min;
                max = (long)v.Max;
                inc = (long)v.Inc;
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    public bool TryGetInt(string name, out long value) => TryGetInt(name, out value, out _, out _, out _);

    public bool TryGetFloat(string name, out float value, out float min, out float max)
    {
        value = min = max = 0;
        IDevice? dev = _device;
        if (dev == null) return false;
        lock (_deviceLock)
        {
            try
            {
                int ret = dev.Parameters.GetFloatValue(name, out IFloatValue v);
                LastReadCode = ret;
                if (ret != MvError.MV_OK || v == null) return false;
                value = v.CurValue;
                min = v.Min;
                max = v.Max;
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    public bool TryGetFloat(string name, out float value) => TryGetFloat(name, out value, out _, out _);

    public bool TryGetBool(string name, out bool value)
    {
        value = false;
        IDevice? dev = _device;
        if (dev == null) return false;
        lock (_deviceLock)
        {
            try
            {
                int ret = dev.Parameters.GetBoolValue(name, out value);
                LastReadCode = ret;
                return ret == MvError.MV_OK;
            }
            catch
            {
                return false;
            }
        }
    }

    public bool TryGetEnum(string name, out string current, out List<string> entries)
    {
        current = "";
        entries = new List<string>();
        IDevice? dev = _device;
        if (dev == null) return false;
        lock (_deviceLock)
        {
            try
            {
                int ret = dev.Parameters.GetEnumValue(name, out IEnumValue v);
                if (ret != MvError.MV_OK || v == null) return false;
                current = v.CurEnumEntry?.Symbolic ?? "";
                for (int i = 0; i < v.SupportedNum; i++)
                {
                    entries.Add(v.SupportEnumEntries[i].Symbolic);
                }
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    /// <summary>The camera's own GenICam description (the parameter tree MVS shows), as XML text.</summary>
    public bool TryGetGenICamXml(out string xml)
    {
        xml = "";
        IDevice? dev = _device;
        if (dev == null) return false;
        lock (_deviceLock)
        {
            try
            {
                int ret = dev.Parameters.GetGenICamXML(out string data);
                if (ret != MvError.MV_OK || data == null) return false;
                xml = data;
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    /// <summary>A parameter's access now: RW, RO, WO, NA (not available, another setting decides) or NI (not implemented).</summary>
    public bool TryGetNodeAccess(string name, out string access)
    {
        access = "";
        IDevice? dev = _device;
        if (dev == null) return false;
        lock (_deviceLock)
        {
            try
            {
                if (dev.Parameters.GetNodeAccessMode(name, out XmlAccessMode mode) != MvError.MV_OK) return false;
                access = mode switch
                {
                    XmlAccessMode.RW => "RW",
                    XmlAccessMode.RO => "RO",
                    XmlAccessMode.WO => "WO",
                    XmlAccessMode.NA => "NA",
                    XmlAccessMode.NI => "NI",
                    _ => mode.ToString()
                };
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    public bool TryGetString(string name, out string value)
    {
        value = "";
        IDevice? dev = _device;
        if (dev == null) return false;
        lock (_deviceLock)
        {
            try
            {
                int ret = dev.Parameters.GetStringValue(name, out IStringValue v);
                if (ret != MvError.MV_OK || v == null) return false;
                value = v.CurValue ?? "";
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    public bool SetInt(string name, long value) => Apply(name, value.ToString(), p => p.SetIntValue(name, value));

    /// <summary>
    /// The frame Height, rounded UP to the camera's step and kept in its range: the camera takes only a multiple of
    /// its step and refuses anything else with 0x80000102 (Lines per Frame 2451 from Product Length / Pixel Size did).
    /// </summary>
    public bool SetHeight(long lines)
    {
        if (TryGetInt("Height", out _, out long min, out long max, out long inc))
        {
            long step = Math.Max(1, inc);
            long snapped = Math.Clamp((lines + step - 1) / step * step, Math.Max(min, step), Math.Max(min, max / step * step));
            if (snapped != lines) AppLog.Info(Cat, $"Height {lines} -> {snapped} (the camera takes multiples of {step}, {min} .. {max})");
            lines = snapped;
        }
        return SetInt("Height", lines);
    }

    public bool SetFloat(string name, float value) => Apply(name, value.ToString("0.###"), p => p.SetFloatValue(name, value));

    public bool SetBool(string name, bool value) => Apply(name, value.ToString(), p => p.SetBoolValue(name, value));

    public bool SetEnum(string name, string symbolic) => Apply(name, symbolic, p => p.SetEnumValueByString(name, symbolic));

    /// <summary>
    /// Set an enum by meaning rather than exact spelling: "EncoderModuleOut" also matches
    /// "Encoder Module Out" or "Encoder_Module_Out" in the camera's own entry list. On failure
    /// LastError lists what the camera actually offers.
    /// </summary>
    public bool SetEnumFuzzy(string name, string wanted)
    {
        if (!TryGetEnum(name, out string current, out List<string> entries))
        {
            LastError = $"{name} is not available on this camera";
            return false;
        }

        string target = Normalize(wanted);
        string? match = entries.FirstOrDefault(e => e == wanted)
                        ?? entries.FirstOrDefault(e => Normalize(e) == target)
                        ?? entries.FirstOrDefault(e => Normalize(e).Contains(target) || target.Contains(Normalize(e)));
        if (match == null)
        {
            LastError = $"{name}: '{wanted}' not offered. Camera offers: {string.Join(", ", entries)}";
            AppLog.Warn(Cat, LastError);
            return false;
        }

        if (match == current) return true;
        return SetEnum(name, match);
    }

    private static string Normalize(string s) => new string(s.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();

    /// <summary>Set an enum without writing a log line on success (for fast polling that flips a selector).</summary>
    public bool SetEnumQuiet(string name, string symbolic)
    {
        IDevice? dev = _device;
        if (dev == null) return false;
        lock (_deviceLock)
        {
            try { return dev.Parameters.SetEnumValueByString(name, symbolic) == MvError.MV_OK; }
            catch { return false; }
        }
    }

    /// <summary>Electrical level of every I/O line, read one by one through LineSelector / LineStatus.</summary>
    public Dictionary<string, bool?> ReadLineLevels(params string[] lines)
    {
        var result = new Dictionary<string, bool?>();
        foreach (string line in lines)
        {
            bool? level = null;
            if (SetEnumQuiet("LineSelector", line) && TryGetBool("LineStatus", out bool high))
            {
                level = high;
            }
            result[line] = level;
        }
        return result;
    }

    public void ResetProductCount() => ProductCount = 0;

    public bool Execute(string command) => Apply(command, "Execute", p => p.SetCommandValue(command));

    private bool Apply(string name, string shown, Func<IParameters, int> action)
    {
        IDevice? dev = _device;
        if (dev == null)
        {
            LastError = "Camera is not connected";
            return false;
        }

        int ret;
        lock (_deviceLock)
        {
            try
            {
                ret = action(dev.Parameters);
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                AppLog.Error(Cat, $"Set {name} = {shown} threw", ex);
                return false;
            }
        }

        if (ret != MvError.MV_OK)
        {
            LastError = ErrorText(ret);
            AppLog.Warn(Cat, $"Set {name} = {shown} failed: {LastError}");
            return false;
        }

        AppLog.Info(Cat, $"Set {name} = {shown}");
        return true;
    }

    // ------------------------------------------------------------------ connection loop

    private void ConnectLoop()
    {
        while (!_exit)
        {
            if (_teardownRequested)
            {
                TearDownDevice("Disconnected");
            }

            if (!_connected && _sdkReady)
            {
                TryConnect();
            }

            // Wait between attempts, but react quickly to a disconnect.
            for (int waited = 0; waited < ReconnectIntervalMs && !_exit && !_teardownRequested; waited += 100)
            {
                Thread.Sleep(100);
            }
        }
    }

    private void TryConnect()
    {
        SetState(CameraState.Searching, "Searching for camera...");

        List<IDeviceInfo> infos;
        int ret;
        try
        {
            ret = DeviceEnumerator.EnumDevices(EnumLayers, out infos);
        }
        catch (Exception ex)
        {
            AppLog.Error(Cat, "Enumeration threw (SDK runtime problem)", ex);
            SetState(CameraState.Disconnected, "SDK error during search");
            return;
        }

        if (ret != MvError.MV_OK)
        {
            AppLog.Error(Cat, $"Enumeration failed: {ErrorText(ret)}");
            SetState(CameraState.Disconnected, "Search failed: " + ErrorText(ret));
            return;
        }

        if (infos == null || infos.Count == 0)
        {
            SetState(CameraState.Disconnected, "No camera found. Check power, cable, NIC IP and firewall");
            return;
        }

        foreach (IDeviceInfo i in infos)
        {
            AppLog.Info(Cat, "Found: " + Describe(i));
        }

        IDeviceInfo info = infos[0];
        if (!string.IsNullOrWhiteSpace(PreferredSerial))
        {
            IDeviceInfo? match = infos.FirstOrDefault(i => i.SerialNumber == PreferredSerial);
            if (match == null)
            {
                SetState(CameraState.Disconnected, $"Camera with serial {PreferredSerial} not found ({infos.Count} other camera(s) seen)");
                return;
            }
            info = match;
        }

        IDevice dev;
        try
        {
            dev = DeviceFactory.CreateDevice(info);
        }
        catch (Exception ex)
        {
            AppLog.Error(Cat, "CreateDevice threw", ex);
            SetState(CameraState.Disconnected, "Create device failed");
            return;
        }

        ret = dev.Open();
        if (ret != MvError.MV_OK)
        {
            string text = ErrorText(ret);
            AppLog.Error(Cat, $"Open failed: {text}");
            try { dev.Dispose(); } catch { }
            SetState(CameraState.Disconnected, ret == MvError.MV_E_ACCESS_DENIED
                ? "Camera is still reserved by another program or by a previous run that was killed. It frees itself after its heartbeat timeout; retrying..."
                : "Open failed: " + text);
            return;
        }

        if (dev is IGigEDevice gige)
        {
            try
            {
                if (gige.GetOptimalPacketSize(out int packetSize) == MvError.MV_OK)
                {
                    int r = dev.Parameters.SetIntValue("GevSCPSPacketSize", packetSize);
                    AppLog.Info(Cat, r == MvError.MV_OK
                        ? $"Packet size set to {packetSize} bytes"
                        : $"Packet size {packetSize} rejected: {ErrorText(r)}");
                }
            }
            catch (Exception ex)
            {
                AppLog.Warn(Cat, "Packet size negotiation failed: " + ex.Message);
            }
        }

        // Short heartbeat so a killed process does not block the camera for a minute.
        try
        {
            int hb = dev.Parameters.SetIntValue("GevHeartbeatTimeout", HeartbeatTimeoutMs);
            AppLog.Info(Cat, hb == MvError.MV_OK
                ? $"Heartbeat timeout set to {HeartbeatTimeoutMs} ms"
                : $"Heartbeat timeout not set: {ErrorText(hb)}");
        }
        catch (Exception ex)
        {
            AppLog.Warn(Cat, "Heartbeat timeout not set: " + ex.Message);
        }

        dev.DeviceExceptionEvent += OnDeviceException;

        lock (_deviceLock)
        {
            _device = dev;
        }

        ReadIdentity(info);
        SetupCameraEvents(dev);
        _connected = true;
        _teardownRequested = false;
        FrameCount = 0;
        SetState(CameraState.Connected, $"{ModelName} ({SerialNumber}) connected");

        try { Connected?.Invoke(); } catch (Exception ex) { AppLog.Error(Cat, "Connected handler threw", ex); }

        if (AutoStartGrab)
        {
            StartGrab();
        }
    }

    private void ReadIdentity(IDeviceInfo info)
    {
        ModelName = info.ModelName ?? "";
        SerialNumber = info.SerialNumber ?? "";
        UserId = info.UserDefinedName ?? "";
        FirmwareVersion = info.DeviceVersion ?? "";
        IpAddress = "";
        NicAddress = "";

        if (info is IGigEDeviceInfo gigeInfo)
        {
            IpAddress = FormatIp(gigeInfo.CurrentIp);
            NicAddress = FormatIp(gigeInfo.NetExport);
        }

        if (TryGetString("DeviceFirmwareVersion", out string fw) && !string.IsNullOrWhiteSpace(fw))
        {
            FirmwareVersion = fw;
        }

        AppLog.Info(Cat, $"Connected: {ModelName} SN={SerialNumber} FW={FirmwareVersion} IP={IpAddress} NIC={NicAddress}");
    }

    /// <summary>
    /// Enable the camera events the capture monitor uses - frame start / end, trigger, overflow and the edges of
    /// the photo sensor line - and switch every other event off (they persist in the camera until power-off).
    /// Optional: without events the monitor falls back to the encoder-based estimate.
    /// </summary>
    private void SetupCameraEvents(IDevice dev)
    {
        try
        {
            ApplyEventNotifications();
            dev.EventGrabber.DeviceEvent += OnDeviceEvent;
            int ret = dev.EventGrabber.SubscribeAllEvent();
            if (ret != MvError.MV_OK) AppLog.Warn(Cat, "Camera event subscription failed: " + ErrorText(ret));
        }
        catch (Exception ex)
        {
            AppLog.Warn(Cat, "Camera events not available: " + ex.Message);
        }
    }

    /// <summary>Re-apply which events are on (call after the sensor line changes).</summary>
    public void RefreshCameraEvents()
    {
        if (!IsConnected) return;
        try { ApplyEventNotifications(); }
        catch (Exception ex) { AppLog.Warn(Cat, "Camera events not refreshed: " + ex.Message); }
    }

    private void ApplyEventNotifications()
    {
        if (!TryGetEnum("EventSelector", out _, out List<string> events) || events.Count == 0)
        {
            AppLog.Info(Cat, "Camera events: none available");
            return;
        }

        var enabled = new List<string>();
        foreach (string name in events)
        {
            if (!SetEnumQuiet("EventSelector", name)) continue;
            if (!TryGetEnum("EventNotification", out _, out List<string> options)) continue;

            bool wanted = IsWantedEvent(name);
            string? value = wanted
                ? options.FirstOrDefault(o => o.Equals("On", StringComparison.OrdinalIgnoreCase))
                  ?? options.FirstOrDefault(o => o.Contains("On", StringComparison.OrdinalIgnoreCase) && !o.Contains("Off", StringComparison.OrdinalIgnoreCase))
                : options.FirstOrDefault(o => o.Contains("Off", StringComparison.OrdinalIgnoreCase));
            if (value != null && SetEnumQuiet("EventNotification", value) && wanted) enabled.Add(name);
        }

        AppLog.Info(Cat, $"Camera events on: {string.Join(", ", enabled)}   (of {events.Count} offered)");
    }

    private bool IsWantedEvent(string name)
    {
        if (name.Contains("Edge", StringComparison.OrdinalIgnoreCase))
        {
            // Line edge events: every input line, whatever it is used for, so the Manual page's waveform shows each
            // edge (polled 20 times a second a fast line would look slow). Only the sensor line's start a frame
            // (CaptureMonitor, with Use Sensor); a running encoder sends hundreds a second, which the channel takes.
            return name.StartsWith("Line", StringComparison.OrdinalIgnoreCase);
        }
        return name.StartsWith("Frame", StringComparison.OrdinalIgnoreCase)
               || name.Contains("Trigger", StringComparison.OrdinalIgnoreCase)
               || name.Contains("Overflow", StringComparison.OrdinalIgnoreCase);
    }

    private void OnDeviceEvent(object? sender, DeviceEventArgs e)
    {
        try
        {
            string name = e.EventInfo?.EventName ?? "";
            if (name.Length > 0) CameraEvent?.Invoke(name);
        }
        catch
        {
            // Never let a handler break the SDK callback thread.
        }
    }

    private void OnDeviceException(object? sender, DeviceExceptionArgs e)
    {
        if (e.MsgType == DeviceExceptionType.DisConnect)
        {
            AppLog.Error(Cat, "Camera disconnected (cable, power or network)");
            _connected = false;
            _teardownRequested = true;
            SetState(CameraState.Disconnected, "Camera disconnected. Reconnecting...");
        }
    }

    private void TearDownDevice(string reason)
    {
        _connected = false;
        StopGrabInternal();

        IDevice? dev;
        lock (_deviceLock)
        {
            dev = _device;
            _device = null;
        }

        if (dev != null)
        {
            try { dev.DeviceExceptionEvent -= OnDeviceException; } catch { }
            try { dev.EventGrabber.DeviceEvent -= OnDeviceEvent; } catch { }
            try { dev.Close(); } catch { }
            try { dev.Dispose(); } catch { }
            AppLog.Info(Cat, "Device closed: " + reason);
        }

        lock (_frameLock)
        {
            try { _lastFrame?.Dispose(); } catch { }
            _lastFrame = null;
        }

        _teardownRequested = false;
        SetState(CameraState.Disconnected, reason);
    }

    // ------------------------------------------------------------------ grabbing

    private void StopGrabInternal()
    {
        _grabbing = false;
        Thread? t = _grabThread;
        _grabThread = null;
        if (t != null && t != Thread.CurrentThread)
        {
            t.Join(3000);
        }

        IDevice? dev = _device;
        if (dev != null)
        {
            lock (_deviceLock)
            {
                try
                {
                    int ret = dev.StreamGrabber.StopGrabbing();
                    if (ret != MvError.MV_OK)
                    {
                        AppLog.Warn(Cat, $"StopGrabbing returned {ErrorText(ret)}");
                    }
                }
                catch (Exception ex)
                {
                    AppLog.Warn(Cat, "StopGrabbing threw: " + ex.Message);
                }
            }
        }
    }

    private void GrabLoop()
    {
        IDevice? dev = _device;
        while (_grabbing && dev != null && !_exit)
        {
            IFrameOut? frame = null;
            int ret;
            try
            {
                ret = dev.StreamGrabber.GetImageBuffer(1000, out frame);
            }
            catch (Exception ex)
            {
                AppLog.Error(Cat, "GetImageBuffer threw", ex);
                Thread.Sleep(200);
                continue;
            }

            if (ret != MvError.MV_OK || frame == null)
            {
                // Normal for a line scan camera with a long frame (Height / LineRate seconds)
                // or when it waits for an external trigger.
                TimeoutCount++;
                if (_teardownRequested) break;
                continue;
            }

            try
            {
                ProcessFrame(dev, frame);
            }
            catch (Exception ex)
            {
                AppLog.Error(Cat, "Frame processing failed", ex);
            }
            finally
            {
                long bytes = 0;
                try { bytes = (long)frame.Image.Width * frame.Image.Height; } catch { }
                try { dev.StreamGrabber.FreeImageBuffer(frame); } catch { }
                // A 8192 x 10500 frame leaves ~100 MB of garbage (previous clone, display buffers). Frames this
                // large arrive seconds apart, so collecting right away keeps the process small at no visible cost.
                if (bytes > 32L * 1024 * 1024) GC.Collect();
            }
        }
    }

    private void ProcessFrame(IDevice dev, IFrameOut frame)
    {
        IImage image = frame.Image;
        FrameCount++;
        if (ProductMode) ProductCount++;
        LastLostPackets = (uint)frame.LostPacket;
        LastFrameWidth = image.Width;
        LastFrameHeight = image.Height;
        LastPixelFormat = image.PixelType.ToString().Replace("PixelType_Gvsp_", "");
        LastFrameTime = DateTime.Now;

        double seconds = _fpsWatch.Elapsed.TotalSeconds;
        _fpsWatch.Restart();
        if (seconds > 0)
        {
            double instant = 1.0 / seconds;
            _fps = _fps <= 0 ? instant : _fps * 0.7 + instant * 0.3;
        }

        // Keep a full-resolution copy for saving (the SDK buffer is freed right after this call).
        lock (_frameLock)
        {
            try { _lastFrame?.Dispose(); } catch { }
            _lastFrame = frame.Clone() as IFrameOut;
            _lastFill = _pendingFill;
            _pendingFill = 1;
        }
        double fill = _lastFill;
        if (fill > 1.001) AppLog.Info(Cat, $"Frame #{frame.FrameNum}: {image.Height} lines filled x{fill:F2} to {Math.Round(image.Height * fill):F0} with black lines above and below it for the ones the camera dropped");

        Action<FrameInfo>? handler = FrameReady;
        if (handler == null) return;

        int scale = (int)Math.Max(1, Math.Ceiling(image.Width / (double)MaxDisplayWidth));
        BitmapSource bitmap = BuildDisplayBitmap(dev, image, scale);
        if (fill > 1.001) bitmap = Fill(bitmap, fill);
        LastPreview = bitmap;

        handler(new FrameInfo
        {
            Bitmap = bitmap,
            Width = image.Width,
            Height = (uint)Math.Round(image.Height * fill),
            PixelFormat = image.PixelType.ToString().Replace("PixelType_Gvsp_", ""),
            FrameNumber = frame.FrameNum,
            LineFill = fill,
            LostPackets = LastLostPackets,
            DisplayScale = scale,
            MeasuredFps = _fps
        });
    }

    /// <summary>Mono8 is shown as Gray8; everything else is converted to BGR8 by the SDK first.</summary>
    private static BitmapSource BuildDisplayBitmap(IDevice dev, IImage source, int scale)
    {
        // Large Bayer frames: demosaic straight into the small display buffer. Converting 8192 x 10500 to BGR
        // first costs 258 MB per frame and drove the process to several GB.
        if (scale >= 2 && TryBuildBayerPreview(source, scale, out BitmapSource? preview))
        {
            return preview!;
        }

        bool mono = source.PixelType == MvGvspPixelType.PixelType_Gvsp_Mono8;
        IImage image = source;

        if (!mono)
        {
            int ret = dev.PixelTypeConverter.ConvertPixelType(source, out IImage converted, MvGvspPixelType.PixelType_Gvsp_BGR8_Packed);
            if (ret != MvError.MV_OK || converted == null)
            {
                throw new InvalidOperationException("Pixel conversion to BGR8 failed: " + ErrorText(ret));
            }
            image = converted;
        }

        int bytesPerPixel = mono ? 1 : 3;
        int srcWidth = (int)image.Width;
        int srcHeight = (int)image.Height;
        int dstWidth = Math.Max(1, srcWidth / scale);
        int dstHeight = Math.Max(1, srcHeight / scale);
        int srcStride = srcWidth * bytesPerPixel;
        int dstStride = dstWidth * bytesPerPixel;
        byte[] buffer = new byte[dstStride * dstHeight];

        unsafe
        {
            IntPtr ptr = image.PixelDataPtr;
            if (ptr != IntPtr.Zero)
            {
                Downsample((byte*)ptr, buffer, srcStride, dstStride, dstWidth, dstHeight, scale, bytesPerPixel);
            }
            else
            {
                byte[] data = image.PixelData;
                fixed (byte* s = data)
                {
                    Downsample(s, buffer, srcStride, dstStride, dstWidth, dstHeight, scale, bytesPerPixel);
                }
            }
        }

        PixelFormat format = mono ? PixelFormats.Gray8 : PixelFormats.Bgr24;
        BitmapSource bitmap = BitmapSource.Create(dstWidth, dstHeight, 96, 96, format, null, buffer, dstStride);
        bitmap.Freeze();
        return bitmap;
    }

    /// <summary>
    /// Bayer 8-bit -> BGR24 at 1/scale: every output pixel takes one 2x2 Bayer cell (R, two G averaged, B).
    /// Returns false for other pixel types so the caller uses the SDK conversion.
    /// </summary>
    private static bool TryBuildBayerPreview(IImage source, int scale, out BitmapSource? bitmap)
    {
        bitmap = null;
        // Offsets inside the 2x2 cell: (red, green1, green2, blue) as index 0..3 = (0,0) (0,1) (1,0) (1,1)
        int r, g1, g2, b;
        switch (source.PixelType)
        {
            case MvGvspPixelType.PixelType_Gvsp_BayerRG8: r = 0; g1 = 1; g2 = 2; b = 3; break;
            case MvGvspPixelType.PixelType_Gvsp_BayerGB8: g1 = 0; b = 1; r = 2; g2 = 3; break;
            case MvGvspPixelType.PixelType_Gvsp_BayerGR8: g1 = 0; r = 1; b = 2; g2 = 3; break;
            case MvGvspPixelType.PixelType_Gvsp_BayerBG8: b = 0; g1 = 1; g2 = 2; r = 3; break;
            default: return false;
        }

        if (scale % 2 != 0) scale++;            // keep the Bayer phase: step by whole cells
        int srcWidth = (int)source.Width;
        int srcHeight = (int)source.Height;
        int dstWidth = srcWidth / scale;
        int dstHeight = srcHeight / scale;
        if (dstWidth < 1 || dstHeight < 1) return false;

        int dstStride = dstWidth * 3;
        byte[] buffer = new byte[dstStride * dstHeight];

        unsafe
        {
            IntPtr ptr = source.PixelDataPtr;
            byte[]? managed = ptr == IntPtr.Zero ? source.PixelData : null;
            fixed (byte* pinned = managed)
            fixed (byte* d0 = buffer)
            {
                byte* src = ptr != IntPtr.Zero ? (byte*)ptr : pinned;
                if (src == null) return false;

                for (int y = 0; y < dstHeight; y++)
                {
                    byte* row0 = src + (long)y * scale * srcWidth;
                    byte* row1 = row0 + srcWidth;
                    byte* drow = d0 + (long)y * dstStride;
                    for (int x = 0; x < dstWidth; x++)
                    {
                        int sx = x * scale;
                        // cell[0] = (0,0)  cell[1] = (0,1)  cell[2] = (1,0)  cell[3] = (1,1)
                        byte c0 = row0[sx], c1 = row0[sx + 1], c2 = row1[sx], c3 = row1[sx + 1];
                        int red = r == 0 ? c0 : r == 1 ? c1 : r == 2 ? c2 : c3;
                        int blue = b == 0 ? c0 : b == 1 ? c1 : b == 2 ? c2 : c3;
                        int green1 = g1 == 0 ? c0 : g1 == 1 ? c1 : g1 == 2 ? c2 : c3;
                        int green2 = g2 == 0 ? c0 : g2 == 1 ? c1 : g2 == 2 ? c2 : c3;
                        byte* dp = drow + x * 3;
                        dp[0] = (byte)blue;
                        dp[1] = (byte)((green1 + green2) >> 1);
                        dp[2] = (byte)red;
                    }
                }
            }
        }

        BitmapSource result = BitmapSource.Create(dstWidth, dstHeight, 96, 96, PixelFormats.Bgr24, null, buffer, dstStride);
        result.Freeze();
        bitmap = result;
        return true;
    }

    private static unsafe void Downsample(byte* src, byte[] dst, int srcStride, int dstStride, int dstWidth, int dstHeight, int scale, int bpp)
    {
        fixed (byte* d0 = dst)
        {
            for (int y = 0; y < dstHeight; y++)
            {
                byte* srow = src + (long)y * scale * srcStride;
                byte* drow = d0 + (long)y * dstStride;

                if (scale == 1)
                {
                    Buffer.MemoryCopy(srow, drow, dstStride, dstStride);
                }
                else if (bpp == 1)
                {
                    for (int x = 0; x < dstWidth; x++)
                    {
                        drow[x] = srow[x * scale];
                    }
                }
                else
                {
                    for (int x = 0; x < dstWidth; x++)
                    {
                        byte* sp = srow + (long)x * scale * 3;
                        byte* dp = drow + x * 3;
                        dp[0] = sp[0];
                        dp[1] = sp[1];
                        dp[2] = sp[2];
                    }
                }
            }
        }
    }

    // ------------------------------------------------------------------ helpers

    private void SetState(CameraState state, string message)
    {
        State = state;
        StateMessage = message;
        AppLog.Info(Cat, $"State: {state} - {message}");
        try { StateChanged?.Invoke(state, message); } catch (Exception ex) { AppLog.Error(Cat, "StateChanged handler threw", ex); }
    }

    private static string SafeSdkVersion()
    {
        try { return SDKSystem.GetSDKVersion() ?? "unknown"; }
        catch { return "unknown"; }
    }

    private static string Describe(IDeviceInfo info)
    {
        try
        {
            string text = $"{info.TLayerType} {info.ManufacturerName} {info.ModelName} SN={info.SerialNumber} name='{info.UserDefinedName}'";
            if (info is IGigEDeviceInfo gige)
            {
                text += $" ip={FormatIp(gige.CurrentIp)} mask={FormatIp(gige.CurrentSubNetMask)} nic={FormatIp(gige.NetExport)}";
            }
            return text;
        }
        catch (Exception ex)
        {
            return "(device info unreadable: " + ex.Message + ")";
        }
    }

    public static string FormatIp(uint address)
    {
        return $"{(address >> 24) & 0xFF}.{(address >> 16) & 0xFF}.{(address >> 8) & 0xFF}.{address & 0xFF}";
    }

    public static string ErrorText(int code)
    {
        string text = code switch
        {
            MvError.MV_OK => "OK",
            MvError.MV_E_HANDLE => "invalid handle",
            MvError.MV_E_SUPPORT => "not supported by this camera",
            MvError.MV_E_BUFOVER => "buffer full",
            MvError.MV_E_CALLORDER => "wrong call order (stop grabbing first?)",
            MvError.MV_E_PARAMETER => "incorrect parameter / out of range",
            MvError.MV_E_RESOURCE => "resource allocation failed",
            MvError.MV_E_NODATA => "no data (timeout)",
            MvError.MV_E_PRECONDITION => "precondition error",
            MvError.MV_E_VERSION => "version mismatch",
            MvError.MV_E_NOENOUGH_BUF => "insufficient memory",
            MvError.MV_E_UNKNOW => "unknown error",
            MvError.MV_E_GC_GENERIC => "GenICam generic error",
            MvError.MV_E_GC_ACCESS => "node not accessible (locked while grabbing?)",
            MvError.MV_E_ACCESS_DENIED => "access denied (camera used by another program)",
            MvError.MV_E_BUSY => "device busy or network disconnected",
            MvError.MV_E_NETER => "network error",
            _ => "error"
        };
        return $"0x{code:X8} {text}";
    }

    public void Dispose()
    {
        if (_exit) return;
        _exit = true;

        TearDownDevice("Application closing");

        Thread? t = _connectThread;
        _connectThread = null;
        t?.Join(2000);

        if (_sdkReady)
        {
            try { SDKSystem.Finalize(); } catch { }
            _sdkReady = false;
        }
    }
}
