using FilmVision.Core;
using FilmVision.Models;

namespace FilmVision.Devices;

/// <summary>Live values of the conveyor I/O read from the camera.</summary>
public sealed class IoStatus
{
    public bool Valid { get; init; }
    public long EncoderCounter { get; init; }
    /// <summary>Raw external trigger frequency seen by the frequency converter input (Hz).</summary>
    public long TriggerLineRate { get; init; }
    /// <summary>Line trigger frequency after the converter (Hz).</summary>
    public long ResultingTriggerLineRate { get; init; }
    /// <summary>Actual acquisition line rate (Hz).</summary>
    public long ResultingLineRate { get; init; }
    public long LineStatusAll { get; init; }
    /// <summary>Electrical level of the photo sensor line. Idle is High with the no-resistor wiring.</summary>
    public bool Line0High { get; init; }
    /// <summary>Name of the line the sensor is configured on (Line0 by default).</summary>
    public string SensorLine { get; init; } = "Line0";
    /// <summary>True while the photo sensor sees a product (its line pulled Low).</summary>
    public bool SensorActive { get; init; }
    /// <summary>Belt speed from the encoder pulse rate (mm/s), 0 when the belt stands still.</summary>
    public double BeltSpeedMmS { get; init; }
    /// <summary>Belt travel since the encoder counter was reset (mm).</summary>
    public double EncoderDistanceMm { get; init; }
    /// <summary>Current exposure time (us), 0 when unreadable.</summary>
    public double ExposureUs { get; init; }
    /// <summary>Longest exposure that still fits one line period at the current line rate (us), 0 when stopped.</summary>
    public double MaxExposureUs { get; init; }
    /// <summary>True when the exposure is longer than one line period: the camera drops lines and the image compresses.</summary>
    public bool ExposureTooLong => MaxExposureUs > 0 && ExposureUs > MaxExposureUs;
    public long ProductCount { get; init; }
    /// <summary>False when Encoder Source A/B are not assigned on the camera (counter cannot move).</summary>
    public bool EncoderConfigured { get; init; }
    /// <summary>Encoder counts per second measured from the counter change between two polls.</summary>
    public double CountsPerSecond { get; init; }
}

/// <summary>
/// Encoder + photo sensor logic on top of the camera's GenICam features.
///
/// Encoder A/B -> Line1 / Line3 -> Encoder module -> (frequency converter) -> LineStart trigger:
/// one image line per pixel of belt travel, so the image never stretches when the belt speed changes
/// and nothing is captured while the belt stands still.
///
/// Photo sensor -> Line0 -> FrameBurstStart trigger: one frame per product.
/// </summary>
public static class ConveyorIo
{
    private const string Cat = "IO";

    // Counter history for the speed measurement (shared by everything that samples the encoder).
    private const double SpeedWindowSeconds = 4.0;
    private static readonly object SpeedLock = new();
    private static readonly Queue<(double time, double travel)> SpeedSamples = new();
    private static readonly System.Diagnostics.Stopwatch SpeedClock = System.Diagnostics.Stopwatch.StartNew();
    private static bool _haveLastCounter;
    private static long _lastCounter;
    private static long _lastDelta;
    private static double _lastCounterTime;
    private static double _totalTravel;
    private static long _counterModulus;          // counter range (EncoderCounterMax + 1), 0 = unknown
    private static double _modulusReadTime = -1e9;

    /// <summary>
    /// Belt movement accumulated since the program started, in encoder counts. It only ever grows (direction is
    /// ignored) and is immune to the camera counter wrapping at EncoderCounterMax, so differences of this value
    /// are true travel.
    /// </summary>
    public static double TotalTravelCounts
    {
        get { lock (SpeedLock) { return _totalTravel; } }
    }

    /// <summary>
    /// Add one counter sample: unwrap it against the previous one, accumulate the travel and return the count
    /// rate as the slope of the travel over a sliding window. The sample time is taken around the counter read
    /// (the midpoint of the request), so the time other reads take does not leak into the result.
    /// </summary>
    private static double MeasureCountRate(long counter, double sampleTime)
    {
        lock (SpeedLock)
        {
            if (_haveLastCounter && sampleTime - _lastCounterTime <= SpeedWindowSeconds)
            {
                long delta = counter - _lastCounter;
                if (_counterModulus > 1)
                {
                    // The camera counter wraps (0 <-> EncoderCounterMax): take the short way round.
                    delta %= _counterModulus;
                    if (delta > _counterModulus / 2) delta -= _counterModulus;
                    else if (delta < -_counterModulus / 2) delta += _counterModulus;
                }
                else if (Math.Abs(delta) > 10 * Math.Abs(_lastDelta) + 1000)
                {
                    // Counter range unknown and the value jumped: a wrap, not belt travel. Skip this one sample.
                    _lastDelta = delta;
                    delta = 0;
                }
                else
                {
                    _lastDelta = delta;
                }
                _totalTravel += Math.Abs(delta);
            }
            else
            {
                SpeedSamples.Clear();
            }

            _haveLastCounter = true;
            _lastCounter = counter;
            _lastCounterTime = sampleTime;

            SpeedSamples.Enqueue((sampleTime, _totalTravel));
            while (SpeedSamples.Count > 2 && sampleTime - SpeedSamples.Peek().time > SpeedWindowSeconds)
            {
                SpeedSamples.Dequeue();
            }

            (double firstTime, double firstTravel) = SpeedSamples.Peek();
            double span = sampleTime - firstTime;
            if (span < 0.5) return 0;
            return (_totalTravel - firstTravel) / span;
        }
    }

    /// <summary>Counter range of the camera's encoder counter, re-read once a minute (0 when it cannot be read).</summary>
    private static void RefreshCounterModulus(LineScanCamera cam)
    {
        double now = SpeedClock.Elapsed.TotalSeconds;
        lock (SpeedLock)
        {
            if (now - _modulusReadTime < 60) return;
            _modulusReadTime = now;
        }

        long modulus = cam.TryGetInt("EncoderCounterMax", out long max) && max > 0 ? max + 1 : 0;
        lock (SpeedLock)
        {
            if (modulus != _counterModulus)
            {
                _counterModulus = modulus;
                AppLog.Info(Cat, modulus > 0 ? $"Encoder counter wraps at {modulus - 1}" : "Encoder counter range unknown (EncoderCounterMax not readable)");
            }
        }
    }

    /// <summary>
    /// Read the encoder counter once and return the belt speed from the sliding-window slope.
    /// Used by the fast Manual-page poll; every call adds a sample, so the estimate gets steadier.
    /// </summary>
    public static bool SampleEncoder(LineScanCamera cam, ConveyorIoConfig cfg, out long counter, out double countsPerSecond, out double mmPerSecond)
    {
        RefreshCounterModulus(cam);
        double t0 = SpeedClock.Elapsed.TotalSeconds;
        bool ok = cam.TryGetInt("EncoderCounter", out counter);
        double sampleTime = (t0 + SpeedClock.Elapsed.TotalSeconds) / 2.0;
        countsPerSecond = ok ? MeasureCountRate(counter, sampleTime) : 0;
        mmPerSecond = countsPerSecond * cfg.MmPerCount;
        return ok;
    }

    // ------------------------------------------------------------------ live status

    public static IoStatus ReadStatus(LineScanCamera cam, ConveyorIoConfig cfg)
    {
        if (!cam.IsConnected) return new IoStatus();

        double t0 = SpeedClock.Elapsed.TotalSeconds;
        bool haveCounter = cam.TryGetInt("EncoderCounter", out long counter);
        double counterTime = (t0 + SpeedClock.Elapsed.TotalSeconds) / 2.0;
        cam.TryGetInt("TriggerLineRate", out long trigRate);
        cam.TryGetInt("ResultingTriggerLineRate", out long resultingTrig);
        cam.TryGetInt("ResultingLineRate", out long lineRate);
        bool haveStatus = cam.TryGetInt("LineStatusAll", out long status);

        // Sensor level: read the configured line directly (bit order of LineStatusAll is not documented).
        string sensorLine = string.IsNullOrWhiteSpace(cfg.SensorLine) ? "Line0" : cfg.SensorLine;
        bool? level = cam.ReadLineLevels(sensorLine)[sensorLine];
        bool haveLevel = level != null;
        bool sensorHigh = level ?? (haveStatus && (status & 0x1) != 0);

        cam.TryGetFloat("ExposureTime", out float exposure);
        long effectiveRate = resultingTrig > 0 ? resultingTrig : lineRate;

        bool encoderConfigured = cam.TryGetEnum("EncoderSourceA", out string sourceA, out _)
                                 && !string.Equals(sourceA, "NA", StringComparison.OrdinalIgnoreCase)
                                 && !string.IsNullOrEmpty(sourceA);
        // The camera's own measurement (frequency converter input) is exact when the converter is in use;
        // otherwise fall back to the counter slope.
        double countRate = trigRate > 0 ? trigRate : (haveCounter ? MeasureCountRate(counter, counterTime) : 0);

        double mmPerCount = cfg.MmPerCount;
        return new IoStatus
        {
            Valid = true,
            EncoderConfigured = encoderConfigured,
            CountsPerSecond = countRate,
            ExposureUs = exposure,
            MaxExposureUs = effectiveRate > 0 ? 1_000_000.0 / effectiveRate : 0,
            EncoderCounter = counter,
            TriggerLineRate = trigRate,
            ResultingTriggerLineRate = resultingTrig,
            ResultingLineRate = lineRate,
            LineStatusAll = status,
            Line0High = sensorHigh,
            SensorLine = sensorLine,
            SensorActive = (haveLevel || haveStatus) && (sensorHigh == cfg.SensorActiveHigh),
            BeltSpeedMmS = countRate * mmPerCount,
            EncoderDistanceMm = counter * mmPerCount,
            ProductCount = cam.ProductCount
        };
    }

    public static bool ResetEncoderCounter(LineScanCamera cam)
    {
        bool ok = cam.Execute("EncoderCounterReset");
        // The counter jumps to zero: the next sample starts a new history instead of counting as belt travel.
        lock (SpeedLock) { _haveLastCounter = false; }
        return ok;
    }

    /// <summary>Result of a timed encoder measurement with the belt running.</summary>
    public sealed class RateMeasurement
    {
        public bool Ok { get; init; }
        public string Error { get; init; } = "";
        /// <summary>Average counts per second over the whole window.</summary>
        public double CountsPerSecond { get; init; }
        /// <summary>Slowest / fastest one-second slice, to judge how steady the belt is.</summary>
        public double MinCountsPerSecond { get; init; }
        public double MaxCountsPerSecond { get; init; }
        public double Seconds { get; init; }
        public long Counts { get; init; }
        /// <summary>Speed variation between the slices in percent of the average.</summary>
        public double VariationPercent => CountsPerSecond > 0 ? (MaxCountsPerSecond - MinCountsPerSecond) / CountsPerSecond * 100.0 : 0;
    }

    /// <summary>
    /// Measure the encoder count rate for the given time (blocking - call from a worker thread).
    /// The counter is read with a timestamp taken around each read; the average uses the first and last
    /// sample, the min / max use the slices in between. progress(secondsElapsed, countsPerSecondSoFar).
    /// </summary>
    public static RateMeasurement MeasureEncoderRate(LineScanCamera cam, double seconds, Action<double, double>? progress = null)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();

        bool Read(out double time, out long counter)
        {
            double t0 = clock.Elapsed.TotalSeconds;
            bool ok = cam.TryGetInt("EncoderCounter", out counter);
            time = (t0 + clock.Elapsed.TotalSeconds) / 2.0;
            return ok;
        }

        if (!Read(out double startTime, out long startCounter))
        {
            return new RateMeasurement { Error = "EncoderCounter cannot be read: " + LineScanCamera.ErrorText(cam.LastReadCode) };
        }

        double lastTime = startTime;
        long lastCounter = startCounter;
        double min = double.MaxValue, max = 0;
        while (clock.Elapsed.TotalSeconds < seconds)
        {
            Thread.Sleep(500);
            if (!Read(out double time, out long counter))
            {
                return new RateMeasurement { Error = "EncoderCounter read failed during the measurement: " + LineScanCamera.ErrorText(cam.LastReadCode) };
            }

            double slice = Math.Abs(counter - lastCounter) / Math.Max(time - lastTime, 1e-6);
            min = Math.Min(min, slice);
            max = Math.Max(max, slice);
            lastTime = time;
            lastCounter = counter;
            progress?.Invoke(time - startTime, Math.Abs(counter - startCounter) / Math.Max(time - startTime, 1e-6));
        }

        long counts = Math.Abs(lastCounter - startCounter);
        double span = lastTime - startTime;
        if (counts == 0 || span <= 0)
        {
            return new RateMeasurement { Error = "The encoder counter did not change. Is the belt running and the encoder turning (5 V power, A/B wires)?", Seconds = span };
        }

        return new RateMeasurement
        {
            Ok = true,
            CountsPerSecond = counts / span,
            MinCountsPerSecond = min == double.MaxValue ? 0 : min,
            MaxCountsPerSecond = max,
            Seconds = span,
            Counts = counts
        };
    }

    // ------------------------------------------------------------------ encoder -> line trigger

    /// <summary>
    /// Route the encoder into the line trigger so that one line = one pixel of belt travel.
    /// Returns the list of failed steps (empty = success) and a human summary of the ratio used.
    /// </summary>
    public static List<string> ApplyEncoderLineTrigger(LineScanCamera cam, ConveyorIoConfig cfg, out string summary)
    {
        var errors = new List<string>();
        summary = "";
        if (!cam.IsConnected)
        {
            errors.Add("Camera is not connected");
            return errors;
        }

        // The encoder is not wired or not wanted: the camera makes the lines itself at a fixed rate, so a
        // frame fills without any belt signal at all (user request 2026-10-14).
        if (!cfg.UseEncoder)
        {
            bool grabbingNow = cam.IsGrabbing;
            cam.StopGrab();
            Check(cam.SetTrigger("LineStart", "Off", null), "Line trigger off", cam, errors);
            long internalRate = Math.Max(1, cfg.InternalLineRateHz);
            Check(cam.SetBool("AcquisitionLineRateEnable", true), "AcquisitionLineRateEnable=true", cam, errors);
            Check(cam.SetInt("AcquisitionLineRate", internalRate), $"AcquisitionLineRate={internalRate}", cam, errors);
            if (grabbingNow) cam.StartGrab();
            summary = $"Encoder NOT used: the camera makes the lines itself at {internalRate} Hz and the belt is not watched "
                    + $"(the scale is right only at a belt speed of {internalRate * cfg.PixelSizeMm:F1} mm/s)";
            AppLog.Info(Cat, errors.Count == 0 ? summary : $"Internal line rate applied with {errors.Count} error(s)");
            return errors;
        }

        double mmPerCount = cfg.MmPerCount;
        // the camera makes EncoderLineFactor of the lines per count it is set to (0.75 measured): it is set to the
        // lines wanted divided by it, so a line is one Pixel Size of belt
        double wanted = EncoderMath.LinesPerCount(mmPerCount, cfg.PixelSizeMm);
        double factor = cfg.EncoderLineFactor > 0 ? cfg.EncoderLineFactor : 1;
        double linesPerCount = wanted / factor;
        if (linesPerCount <= 0)
        {
            errors.Add("Encoder mm/count or pixel size is not set");
            return errors;
        }

        string lineA = string.IsNullOrWhiteSpace(cfg.EncoderLineA) ? "Line1" : cfg.EncoderLineA;
        string lineB = string.IsNullOrWhiteSpace(cfg.EncoderLineB) ? "Line3" : cfg.EncoderLineB;
        if (lineA == lineB)
        {
            errors.Add("Encoder A and B must be on different lines");
            return errors;
        }
        if (lineA == cfg.SensorLine || lineB == cfg.SensorLine)
        {
            errors.Add($"Encoder line {(lineA == cfg.SensorLine ? lineA : lineB)} is also the photo sensor line");
            return errors;
        }

        bool wasGrabbing = cam.IsGrabbing;
        cam.StopGrab();

        // 1. Encoder inputs: RS422 differential on the configured lines
        foreach (string line in new[] { lineA, lineB })
        {
            if (cam.SetEnumFuzzy("LineSelector", line))
            {
                Check(cam.SetEnumFuzzy("LineMode", "Input"), $"{line} LineMode=Input", cam, errors);
                Check(cam.SetEnumFuzzy("LineFormat", "Differential"), $"{line} LineFormat=Differential", cam, errors);
            }
            else errors.Add($"LineSelector={line}: {cam.LastError}");
        }

        // 2. Encoder module
        Check(cam.SetEnumFuzzy("EncoderSourceA", lineA), $"EncoderSourceA={lineA}", cam, errors);
        Check(cam.SetEnumFuzzy("EncoderSourceB", lineB), $"EncoderSourceB={lineB}", cam, errors);
        if (!cam.SetEnumFuzzy("EncoderTriggerMode", cfg.EncoderForwardOnly ? "ForwardOnly" : "AnyDirection"))
            AppLog.Warn(Cat, "EncoderTriggerMode not applied: " + cam.LastError);
        if (!cam.SetEnumFuzzy("EncoderCounterMode", "FollowDirection"))
            AppLog.Warn(Cat, "EncoderCounterMode not applied: " + cam.LastError);

        // 3. Ratio: one count -> linesPerCount lines. Exactly 1 needs no converter.
        string lineSource;
        if (cfg.EncoderDirectBench)
        {
            lineSource = "EncoderModuleOut";
            summary = $"BENCH: 1 line per count straight from Encoder Module Out (converter skipped; image scale {mmPerCount:F4} mm/line, not {cfg.PixelSizeMm} mm)";
        }
        else if (Math.Abs(linesPerCount - 1.0) < 0.005)
        {
            lineSource = "EncoderModuleOut";
            summary = $"{mmPerCount:F4} mm/count = 1 line/count -> Line trigger directly from Encoder Module Out";
        }
        else
        {
            (long mul, long pre, long post, double achieved) = EncoderMath.ConverterFor(linesPerCount);
            Check(cam.SetEnumFuzzy("InputSource", "EncoderModuleOut"), "FrequencyConverter InputSource=EncoderModuleOut", cam, errors);
            if (!cam.SetEnumFuzzy("SignalAlignment", "RisingEdge")) AppLog.Warn(Cat, "SignalAlignment not applied: " + cam.LastError);
            Check(cam.SetInt("PreDivider", pre), $"PreDivider={pre}", cam, errors);
            Check(cam.SetInt("Multiplier", mul), $"Multiplier={mul}", cam, errors);
            Check(cam.SetInt("PostDivider", post), $"PostDivider={post}", cam, errors);
            lineSource = "FrequencyConverter";
            double errPct = (achieved - linesPerCount) / linesPerCount * 100.0;
            summary = $"{mmPerCount:F4} mm/count -> {wanted:F4} lines/count wanted / Line Factor {factor:0.###} = {linesPerCount:F4} set -> Multiplier {mul} / PreDivider {pre} / PostDivider {post} = {achieved:F4} ({errPct:+0.00;-0.00}% length error)";
        }

        // 4. Line trigger from the encoder path; internal line-rate cap off
        if (cam.SetEnumFuzzy("TriggerSelector", "LineStart"))
        {
            Check(cam.SetEnumFuzzy("TriggerMode", "On"), "LineStart TriggerMode=On", cam, errors);
            Check(cam.SetEnumFuzzy("TriggerSource", lineSource), $"LineStart TriggerSource={lineSource}", cam, errors);
            if (!cam.SetEnumFuzzy("TriggerActivation", "RisingEdge")) AppLog.Warn(Cat, "LineStart TriggerActivation not applied: " + cam.LastError);
        }
        else errors.Add("TriggerSelector=LineStart: " + cam.LastError);
        cam.SetBool("AcquisitionLineRateEnable", false);

        if (wasGrabbing) cam.StartGrab();

        AppLog.Info(Cat, errors.Count == 0 ? "Encoder line trigger applied: " + summary : $"Encoder line trigger applied with {errors.Count} error(s)");
        return errors;
    }

    // ------------------------------------------------------------------ photo sensor -> frame trigger

    /// <summary>
    /// One frame per product from the photo sensor on Line0. With the no-resistor wiring the line idles
    /// High and goes Low while the sensor sees the product, so Edge mode triggers on the falling edge and
    /// Level mode keeps the frame open while the line is Low.
    /// </summary>
    public static List<string> ApplySensorFrameTrigger(LineScanCamera cam, ConveyorIoConfig cfg, out string summary)
    {
        var errors = new List<string>();
        summary = "";
        if (!cam.IsConnected)
        {
            errors.Add("Camera is not connected");
            return errors;
        }

        long lines = EncoderMath.LinesFor(cfg.ProductLengthMm, cfg.PixelSizeMm, cfg.HeightMarginPercent);
        if (lines <= 0 || cfg.ProductLengthMm <= 0)
        {
            errors.Add("Product length or pixel size is not set");
            return errors;
        }

        string sensorLine = string.IsNullOrWhiteSpace(cfg.SensorLine) ? "Line0" : cfg.SensorLine;
        if (cfg.UseEncoder && (sensorLine == cfg.EncoderLineA || sensorLine == cfg.EncoderLineB))
        {
            errors.Add($"Sensor line {sensorLine} is also an encoder line");
            return errors;
        }
        if (string.Equals(cfg.SensorType, "PNP", StringComparison.OrdinalIgnoreCase) && sensorLine != "Line0" && sensorLine != "Line4")
        {
            errors.Add($"A PNP (24 V output) sensor is only allowed on Line0 or Line4, not {sensorLine} - camera I/O could be damaged");
            return errors;
        }

        bool wasGrabbing = cam.IsGrabbing;
        cam.StopGrab();

        // 1. Sensor input
        if (cam.SetEnumFuzzy("LineSelector", sensorLine))
        {
            Check(cam.SetEnumFuzzy("LineMode", "Input"), $"{sensorLine} LineMode=Input", cam, errors);
            Check(cam.SetEnumFuzzy("LineFormat", "SingleEnded"), $"{sensorLine} LineFormat=SingleEnded", cam, errors);
        }
        else errors.Add($"LineSelector={sensorLine}: " + cam.LastError);

        // 2. Frame height = product length (+ margin), limited by the camera
        if (cam.TryGetInt("HeightMax", out long heightMax) && heightMax > 0 && lines > heightMax)
        {
            errors.Add($"Frame needs {lines} lines but the camera allows {heightMax} at the current pixel format - product will be cut. Use Pixel Format BayerRG8 (20000 lines) or a shorter product length");
            lines = heightMax;
        }
        Check(cam.SetHeight(lines), $"Height={lines}", cam, errors);
        cam.SetInt("AcquisitionBurstFrameCount", 1);

        // 3. Frame trigger
        bool level = string.Equals(cfg.SensorMode, "Level", StringComparison.OrdinalIgnoreCase);
        bool softwareDelay = false;
        bool delayApplied = true;
        double cameraDelayMaxMs = 0;
        if (cam.SetEnumFuzzy("TriggerSelector", "FrameBurstStart"))
        {
            Check(cam.SetEnumFuzzy("TriggerMode", "On"), "FrameBurstStart TriggerMode=On", cam, errors);

            // Start delay (the sensor sits before the scan line). The camera's own trigger delay is exact but
            // short - TriggerDelay is in microseconds while LineDelayEnable is off, 0 .. 10 ms on this model.
            // A longer delay is timed by the PC: trigger source Software, fired after the sensor edge event.
            cam.SetBool("LineDelayEnable", false);
            double delayUs = Math.Max(0, cfg.SensorDelayMs) * 1000.0;
            if (cam.TryGetFloat("TriggerDelay", out _, out _, out float delayMaxUs))
            {
                cameraDelayMaxMs = delayMaxUs / 1000.0;
                softwareDelay = delayUs > delayMaxUs;
            }
            if (softwareDelay && level)
            {
                errors.Add($"Frame Mode Level is not possible with a start delay above {cameraDelayMaxMs:F0} ms (the PC starts the frame then). Use Frame Mode Edge - the delay was not applied");
                softwareDelay = false;
                delayUs = 0;
                delayApplied = false;
            }

            if (softwareDelay)
            {
                Check(cam.SetEnumFuzzy("TriggerSource", "Software"), "FrameBurstStart TriggerSource=Software", cam, errors);
                cam.SetFloat("TriggerDelay", 0);
            }
            else
            {
                Check(cam.SetEnumFuzzy("TriggerSource", sensorLine), $"FrameBurstStart TriggerSource={sensorLine}", cam, errors);
                // Product level decides the polarity: product = LOW -> LevelLow / FallingEdge, product = HIGH -> LevelHigh / RisingEdge.
                string activation = level
                    ? (cfg.SensorActiveHigh ? "LevelHigh" : "LevelLow")
                    : (cfg.SensorActiveHigh ? "RisingEdge" : "FallingEdge");
                Check(cam.SetEnumFuzzy("TriggerActivation", activation), $"FrameBurstStart TriggerActivation={activation}", cam, errors);
                // A level trigger has no delay on this camera: TriggerDelay is not accessible then. With no
                // delay wanted that is nothing to report; with one, Edge mode is the way to have it.
                if (!(level && delayUs == 0) && !cam.SetFloat("TriggerDelay", (float)delayUs) && delayUs > 0)
                {
                    errors.Add(level
                        ? $"Start delay {cfg.SensorDelayMs} ms is not possible in Frame Mode Level (the camera has no delay for a level trigger: {cam.LastError}). Use Frame Mode Edge, or a delay of 0"
                        : $"Start delay {cfg.SensorDelayMs} ms could not be set: {cam.LastError}");
                    delayApplied = false;
                }
            }
        }
        else errors.Add("TriggerSelector=FrameBurstStart: " + cam.LastError);

        if (level && !cam.SetEnumFuzzy("PartialImageOutputMode", "PartialImageOutput"))
            AppLog.Warn(Cat, "PartialImageOutputMode not applied: " + cam.LastError);

        SoftwareDelayMs = softwareDelay ? cfg.SensorDelayMs : 0;
        cam.ProductMode = true;
        cam.ResetProductCount();

        if (wasGrabbing) cam.StartGrab();

        string productLevel = cfg.SensorActiveHigh ? "HIGH" : "LOW";
        summary = level
            ? $"Level mode on {sensorLine}: frame open while the line is {productLevel} (product), ends when it returns; max {lines} lines ({cfg.ProductLengthMm} mm + {cfg.HeightMarginPercent}%)" + (cfg.UseEncoder ? ". Lines advance only with encoder pulses" : $". Lines advance at the camera's internal {Math.Max(1, cfg.InternalLineRateHz)} Hz")
            : $"Edge mode on {sensorLine}: frame starts when the line goes {productLevel} and captures exactly {lines} lines ({cfg.ProductLengthMm} mm + {cfg.HeightMarginPercent}%)";
        if (cfg.SensorDelayMs > 0 && delayApplied)
        {
            summary += softwareDelay
                ? $". Start delayed by {cfg.SensorDelayMs} ms, timed by the PC (software trigger; the camera's own delay ends at {cameraDelayMaxMs:F0} ms)"
                : $". Start delayed by {cfg.SensorDelayMs} ms (camera trigger delay)";
            if (level)
            {
                summary += ". WARNING: in Level mode the frame may end when the sensor clears, before the product tail reaches the scan line - check the tail in the image, use Edge mode if it is cut";
            }
        }

        AppLog.Info(Cat, errors.Count == 0 ? "Sensor frame trigger applied: " + summary : $"Sensor frame trigger applied with {errors.Count} error(s)");
        return errors;
    }

    // Live view: the camera sends short frames (a fifth of a second, never under 256 lines, never over its largest
    // Height) and the Manual page slides them into a window of Lines per Frame, the product frame's own height.
    private const double LiveChunkSeconds = 0.2;
    private const long LiveMinHeight = 256;
    private const long LiveFallbackHeight = 512;                // the line rate or the Height range cannot be read

    /// <summary>Camera lines the live window holds: Lines per Frame (Product Length / Pixel Size x (1 + margin)) when it started.</summary>
    public static long LiveWindowLines { get; private set; }

    /// <summary>The live view takes its lines from the encoder (Use Encoder on), one per Pixel Size of belt: to scale.</summary>
    public static bool LiveToScale { get; private set; }

    /// <summary>
    /// Start delay timed by the PC, in milliseconds; 0 = the camera handles the delay itself. Set when the
    /// configured delay is longer than the camera's own trigger delay allows (this model: 10 ms): the frame
    /// trigger source is then Software and <see cref="CaptureMonitor"/> fires it after the sensor edge event.
    /// </summary>
    public static double SoftwareDelayMs { get; private set; }

    /// <summary>
    /// True while the live view is on (free run with a short frame). Applying a camera profile ends it, because
    /// that rewrites the frame height and the triggers.
    /// </summary>
    public static bool LiveViewActive { get; internal set; }

    /// <summary>The camera setup as it was before live view started; null when nothing is remembered.</summary>
    private static CameraProfile? _beforeLive;

    /// <summary>
    /// Manual mode: the frame is started by the operator pressing a button instead of by the photo sensor.
    /// The lines still come from the encoder, so the belt has to move for the frame to fill - this only
    /// replaces WHEN the frame begins (user request 2026-10-02).
    /// </summary>
    public static bool ManualTriggerActive { get; internal set; }

    private static CameraProfile? _beforeManual;

    /// <summary>
    /// Live view for focus and lighting: sensor and encoder triggers off, internal line rate, and a short frame
    /// so the picture refreshes about twice per second. Nothing is saved; the caller returns to normal capture
    /// by applying the camera profile it had before.
    /// </summary>
    public static List<string> StartLiveView(LineScanCamera cam, out string summary)
    {
        var errors = new List<string>();
        summary = "";
        if (!cam.IsConnected)
        {
            errors.Add("Camera is not connected");
            return errors;
        }

        // The setup to come back to is kept HERE, not on the page that started live view: whichever page
        // switches it off has to find it (user 2026-10-02 - unchecking on the Test page left the camera live
        // because the Manual page held the profile).
        _beforeLive = CameraProfileStore.Capture(cam);

        cam.StopGrab();
        Check(cam.SetTrigger("FrameBurstStart", "Off", null), "Frame trigger off", cam, errors);

        // the window is the product frame's Lines per Frame; a chunk never longer than the window
        ConveyorIoConfig io = AppSettings.Current.Io;
        LiveWindowLines = Math.Max(16, EncoderMath.LinesFor(io.ProductLengthMm, io.PixelSizeMm, io.HeightMarginPercent));
        long most = cam.TryGetInt("Height", out _, out _, out long max, out _) && max >= LiveMinHeight ? max : LiveFallbackHeight;
        long top = Math.Min(most, LiveWindowLines);
        long height = Math.Min(LiveFallbackHeight, top);
        long lineRate = 0;
        string lines;
        LiveToScale = io.UseEncoder;                                   // else to scale only at Belt Speed
        if (LiveToScale)
        {
            // lines from the encoder, as a product frame takes them: one line per Pixel Size of belt, so the picture
            // is to scale; it only moves while the belt does. An eighth of the window a chunk, so it slides smoothly.
            errors.AddRange(ApplyEncoderLineTrigger(cam, io, out string how));
            height = Math.Clamp(LiveWindowLines / 8 / 16 * 16, Math.Min(16, top), Math.Min(LiveMinHeight, top));
            lines = "lines from the encoder (" + how + ")";
        }
        else
        {
            // no encoder: the camera's own rate, Belt Speed / Pixel Size, so a line is still one Pixel Size of film
            // at that speed and the live picture is to scale as long as the belt runs at it
            Check(cam.SetTrigger("LineStart", "Off", null), "Line trigger off", cam, errors);
            cam.SetBool("AcquisitionLineRateEnable", true);
            Check(cam.SetInt("AcquisitionLineRate", io.InternalLineRateHz), $"AcquisitionLineRate={io.InternalLineRateHz}", cam, errors);
            if (cam.TryGetInt("ResultingLineRate", out lineRate) && lineRate > 0)
                height = Math.Clamp((long)(lineRate * LiveChunkSeconds) / 16 * 16, Math.Min(16, top), Math.Min(LiveMinHeight, top));
            lines = $"{lineRate} Hz from the camera = Belt Speed {io.BeltSpeedMmS:0.#} mm/s / Pixel Size {io.PixelSizeMm:0.####} mm";
        }
        Check(cam.SetHeight(height), $"Height={height}", cam, errors);

        cam.ProductMode = false;
        SoftwareDelayMs = 0;
        LiveViewActive = true;
        if (!cam.StartGrab()) errors.Add("Start Grab: " + cam.LastError);

        summary = $"Live view: {height} lines per frame, a window of {LiveWindowLines} lines (Lines per Frame), {lines}; the sensor ignored";
        AppLog.Info(Cat, errors.Count == 0 ? summary : $"Live view started with {errors.Count} error(s): {string.Join(" | ", errors)}");
        return errors;
    }

    /// <summary>
    /// Manual mode on: the frame trigger listens to the software trigger instead of the photo sensor. The line
    /// trigger is left alone, so a frame still scans the board as the belt carries it past.
    /// </summary>
    public static List<string> StartManualTrigger(LineScanCamera cam)
    {
        var errors = new List<string>();
        if (!cam.IsConnected)
        {
            errors.Add("Camera is not connected");
            return errors;
        }

        _beforeManual = CameraProfileStore.Capture(cam);
        bool wasGrabbing = cam.IsGrabbing;
        cam.StopGrab();                                                   // Height cannot change while grabbing

        errors.AddRange(ApplyManualFrameTrigger(cam, AppSettings.Current.Io));
        if ((wasGrabbing || !cam.IsGrabbing) && !cam.StartGrab()) errors.Add("Start Grab: " + cam.LastError);

        AppLog.Info(Cat, errors.Count == 0 ? "Manual mode: the frame starts when Start is pressed"
                                           : $"Manual mode started with {errors.Count} error(s): {string.Join(" | ", errors)}");
        return errors;
    }

    /// <summary>
    /// The frame trigger becomes the software trigger (Capture on the Manual page): one frame a press, as long as
    /// the longest product (+ margin), its lines as before (encoder, or the internal rate). The grab must be
    /// stopped (Height). Used by Manual trigger and by a profile applied with no sensor.
    /// </summary>
    internal static List<string> ApplyManualFrameTrigger(LineScanCamera cam, ConveyorIoConfig cfg)
    {
        var errors = new List<string>();
        // One frame a press, as long as the longest product (+ margin), whatever the profile left: with no
        // sensor the frame has nothing else to end it. The lines come as before (encoder, or the internal rate).
        long lines = EncoderMath.LinesFor(cfg.ProductLengthMm, cfg.PixelSizeMm, cfg.HeightMarginPercent);
        if (cam.TryGetInt("HeightMax", out long heightMax) && heightMax > 0 && lines > heightMax)
        {
            errors.Add($"Frame needs {lines} lines but the camera allows {heightMax}: the product will be cut");
            lines = heightMax;
        }
        if (lines > 0) Check(cam.SetHeight(lines), $"Height={lines}", cam, errors);
        cam.SetInt("AcquisitionBurstFrameCount", 1);
        if (cam.SetEnumFuzzy("TriggerSelector", "FrameBurstStart"))
        {
            Check(cam.SetEnumFuzzy("TriggerMode", "On"), "Frame trigger mode = On", cam, errors);
            // A level activation (the sensor's Level mode) belongs to a line: while it is set the camera does not
            // offer Software as a source (0x80000004). A software trigger is an edge, so the edge goes first.
            if (!cam.SetEnumFuzzy("TriggerActivation", "RisingEdge")) AppLog.Warn(Cat, "Frame TriggerActivation=RisingEdge not applied: " + cam.LastError);
            Check(cam.SetEnumFuzzy("TriggerSource", "Software"), "Frame trigger = Software", cam, errors);
        }
        else errors.Add("TriggerSelector=FrameBurstStart: " + cam.LastError);
        cam.ProductMode = true;
        // NO start delay (user 2026-10-05): the delay exists to cover the distance from the photo sensor to
        // the scan line, and the button has no such distance - the board is already under the camera when the
        // operator presses it. A press during a capture is still queued; it simply goes as soon as the camera
        // is free instead of at a moment of its own (CaptureMonitor.PendingProduct.WhenFree).
        SoftwareDelayMs = 0;
        ManualTriggerActive = true;
        return errors;
    }

    /// <summary>Manual mode off: the setup from before it is put back, so the sensor starts frames again.</summary>
    public static List<string> StopManualTrigger(LineScanCamera cam)
    {
        var errors = new List<string>();
        CameraProfile? profile = _beforeManual ?? CameraProfileStore.Load();
        _beforeManual = null;
        ManualTriggerActive = false;

        if (profile == null)
        {
            errors.Add("There is no saved setup to return to. Use Device > Save, then Apply To Camera.");
            AppLog.Warn(Cat, "Manual mode stopped with nothing to restore: the camera is left as it is");
            return errors;
        }

        errors = CameraProfileStore.Apply(cam, profile, AppSettings.Current.Io);
        AppLog.Info(Cat, errors.Count == 0 ? "Manual mode off, the camera setup is back"
                                           : $"Manual mode stopped with {errors.Count} error(s): {string.Join(" | ", errors)}");
        return errors;
    }

    /// <summary>
    /// Leaves live view: the setup from before it is put back, or the saved profile when there is none. The
    /// flag is cleared whatever happens, so a camera that cannot be restored is not reported as still live.
    /// </summary>
    public static List<string> StopLiveView(LineScanCamera cam)
    {
        var errors = new List<string>();
        CameraProfile? profile = _beforeLive ?? CameraProfileStore.Load();
        _beforeLive = null;

        if (profile == null)
        {
            LiveViewActive = false;
            errors.Add("There is no saved setup to return to. Use Device > Save, then Apply To Camera.");
            AppLog.Warn(Cat, "Live view stopped with nothing to restore: the camera is left as it is");
            return errors;
        }

        errors = CameraProfileStore.Apply(cam, profile, AppSettings.Current.Io);   // this clears LiveViewActive
        LiveViewActive = false;
        AppLog.Info(Cat, errors.Count == 0 ? "Live view stopped, the camera setup is back"
                                           : $"Live view stopped with {errors.Count} error(s): {string.Join(" | ", errors)}");
        return errors;
    }

    /// <summary>Back to free run: both triggers off, internal line rate control on, product counting off.</summary>
    public static List<string> DisableAll(LineScanCamera cam)
    {
        var errors = new List<string>();
        if (!cam.IsConnected)
        {
            errors.Add("Camera is not connected");
            return errors;
        }

        bool wasGrabbing = cam.IsGrabbing;
        cam.StopGrab();
        Check(cam.SetTrigger("FrameBurstStart", "Off", null), "Frame trigger off", cam, errors);
        Check(cam.SetTrigger("LineStart", "Off", null), "Line trigger off", cam, errors);
        cam.SetBool("AcquisitionLineRateEnable", true);
        cam.ProductMode = false;
        SoftwareDelayMs = 0;
        if (wasGrabbing) cam.StartGrab();
        AppLog.Info(Cat, "Free run restored (encoder / sensor triggers off)");
        return errors;
    }

    private static void Check(bool ok, string what, LineScanCamera cam, List<string> errors)
    {
        if (!ok) errors.Add($"{what}: {cam.LastError}");
    }
}
