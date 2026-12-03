using FilmVision.Core;

namespace FilmVision.Devices;

public enum CapturePhase
{
    /// <summary>No sensor trigger configured: frames arrive continuously.</summary>
    FreeRun,
    /// <summary>Armed, sensor idle.</summary>
    Waiting,
    /// <summary>Sensor fired; the camera waits the start delay (milliseconds).</summary>
    Delay,
    /// <summary>The camera is capturing lines (between its FrameStart and FrameEnd events).</summary>
    Capturing,
    /// <summary>All lines captured, image still on its way to the PC.</summary>
    Transfer,
    /// <summary>Frame received.</summary>
    Done,
    /// <summary>The belt stopped during a capture: the partial frame was discarded.</summary>
    Aborted
}

/// <summary>What the pages show about the capture sequence.</summary>
public sealed class CaptureSnapshot
{
    public CapturePhase Phase { get; init; }
    public string Title { get; init; } = "";
    public string Detail { get; init; } = "";
    /// <summary>Problem found on the last frame (dropped lines). Empty = none.</summary>
    public string Warning { get; init; } = "";
    /// <summary>0..1, or -1 when there is nothing to show progress for.</summary>
    public double Progress { get; init; } = -1;
    public string SensorStep { get; init; } = "-";
    public string DelayStep { get; init; } = "-";
    public string CaptureStep { get; init; } = "-";
    public string FrameStep { get; init; } = "-";
    /// <summary>1..4 = which step is active, 0 = none.</summary>
    public int ActiveStep { get; init; }
    public bool Paused { get; init; }
    public double BeltSpeedMmS { get; init; }
    public bool BeltMoving { get; init; }
}

/// <summary>
/// Follows one capture cycle (sensor fires -> delay -> lines captured -> frame received) and guards it.
///
/// - The phases come from the camera's own events: sensor edge, FrameStart (capture really begins, after the
///   delay), FrameEnd, and the frame itself. Belt travel is used only for the progress bar inside a phase, and
///   for the phases themselves only as long as no FrameStart / FrameEnd event has ever been received.
/// - A background watchdog reads the encoder counter twice per second - the only camera read that continues
///   during a capture - so the belt speed is always known; a belt that stands still too long aborts the capture.
/// - Every frame is checked: the belt travel between FrameStart and FrameEnd gives the real number of lines per
///   encoder count. Fewer than configured means the camera dropped line triggers (exposure too long for the
///   line rate) and the image is compressed.
/// </summary>
public sealed class CaptureMonitor
{
    public static CaptureMonitor Instance { get; } = new();

    private const string Cat = "CAPTUR";
    private const int WatchIntervalMs = 500;
    /// <summary>Lines-per-count shortfall above which a frame is reported as "lines dropped".</summary>
    private const double DropWarningFraction = 0.05;
    /// <summary>After the start delay the camera must report FrameStart within this time, or the cycle is given up.</summary>
    private const double StartTimeoutMs = 3000;
    /// <summary>After FrameEnd the image must arrive within this time, or the cycle is given up.</summary>
    private const double TransferTimeoutSeconds = 15;

    private readonly object _lock = new();
    private readonly LineScanCamera _cam = LineScanCamera.Instance;
    private readonly Thread _watchThread;

    private CapturePhase _phase = CapturePhase.FreeRun;
    private DateTime _phaseSince = DateTime.Now;
    private int _triggerGeneration;   // changes whenever a pending PC-timed frame start must not fire any more

    // One product may reach the sensor while the one before it is still being captured. The sensor sits
    // upstream, so its frame does not have to start yet: it is remembered and started at ITS own time. Both
    // boards fit as long as the gap between them at the sensor is longer than one frame - the start delay
    // cancels out of that sum, so where the sensor stands does not matter (worked out 2026-10-02).
    private int _queueGeneration;     // cancel epoch: bumped to drop EVERY product waiting in the queue
    private int _nextQueueId;
    private readonly List<PendingProduct> _queued = new List<PendingProduct>();
    private int _queuedSkipped;       // reached the sensor, could not be captured after all

    /// <summary>How many products may wait for the camera at once (user request 2026-10-05, was 1).</summary>
    public const int MaxQueued = 4;

    /// <summary>A product that reached the sensor while the camera was busy, waiting for its own moment.</summary>
    private sealed class PendingProduct
    {
        public int Id;
        public DateTime EdgeTime;
        public double Travel;

        /// <summary>
        /// True for a product the OPERATOR announced with no start delay: its frame is not due at a fixed
        /// moment, so it is captured as soon as the camera is free. A product the photo sensor announced is
        /// the opposite - it is due at edge + delay, and firing late would scan the wrong piece of belt.
        /// </summary>
        public bool WhenFree;

        /// <summary>Set once its trigger thread has been started, so the camera going free twice fires once.</summary>
        public bool Dispatched;
    }
    private bool _previousSensorActive;

    // Encoder (travel = accumulated belt movement in counts, never decreases, immune to counter wrap)
    private double _travel;
    private bool _haveTravel;
    private double _countsPerSecond;
    private double _beltSpeedMmS;
    private DateTime _lastSampleTime = DateTime.MinValue;
    private DateTime _stillSince = DateTime.MinValue;   // when the belt stopped (MinValue = moving)

    // Current / last cycle
    private DateTime _triggerTime = DateTime.MinValue;
    private double _triggerTravel;
    private DateTime _captureStartTime = DateTime.MinValue;
    private double _captureStartTravel;
    private DateTime _lastEdgeTime = DateTime.MinValue;
    private DateTime _lastButtonTime = DateTime.MinValue;   // the Start button has its own debounce
    private DateTime _sensorOnTime = DateTime.MinValue;
    private DateTime _frameTime = DateTime.MinValue;
    private DateTime _abortTime = DateTime.MinValue;

    // How long each step of ONE board takes (user request 2026-10-05). Measured in SetPhase, so every phase is
    // timed by the same clock that drives the state machine, and written to the VS Output window with
    // Debug.WriteLine. Kept here as well so the Test page can print the test time beside them.
    private double _phaseDelayMs;
    private double _phaseCaptureMs;
    private double _phaseTransferMs;

    // Snapshot taken when the frame arrives. The three above are zeroed as soon as the NEXT board opens its
    // delay, and the test of this board is still running then, so the Test page has to read a copy that
    // nothing moves under it.
    private double _lastDelayMs;
    private double _lastCaptureMs;
    private double _lastTransferMs;
    private ulong _frameNumber;
    private uint _frameWidth;
    private uint _frameHeight;
    private double _cycleSeconds;
    private int _ignoredTriggers;
    private int _abortedCaptures;
    private bool _frameEventsSeen;

    // Result of the last frame's self-check
    private double _measuredLinesPerCount;
    private double _measuredDelayMs = -1;
    private string _warning = "";

    // Geometry of one cycle (from the saved configuration + camera Height)
    private double _linesPerCount = 1;
    private double _lineFactor = 1;              // ConveyorIoConfig.EncoderLineFactor, for the frame check's log
    private double _captureCounts = 1;
    private double _mmPerCount = 0.2;
    private double _delayMs;
    private long _heightLines = 1;
    private string _sensorLine = "Line0";
    private string _triggerEventName = "";
    private bool _useSensor = true;                   // false: frames start by Capture only, the sensor line is ignored
    private string _releaseEventName = "";
    private double _abortAfterSeconds = 2.0;

    /// <summary>
    /// False = the encoder is not used (<see cref="ConveyorIoConfig.UseEncoder"/>): the counter is never read,
    /// the belt can neither pause nor abort a capture, and the frame is timed by the internal line rate.
    /// </summary>
    private bool _useEncoder = true;
    private double _internalLineRateHz = 1000;

    private CaptureMonitor()
    {
        _cam.FrameReady += OnFrame;
        _cam.CameraEvent += OnCameraEvent;
        _cam.StateChanged += (state, _) =>
        {
            if (state == CameraState.Disconnected)
            {
                lock (_lock)
                {
                    _phase = CapturePhase.FreeRun;
                    _previousSensorActive = false;
                    _haveTravel = false;
                    _triggerGeneration++;
                    _queueGeneration++;
                    _queued.Clear();
                }
            }
        };

        _watchThread = new Thread(WatchLoop) { IsBackground = true, Name = "BeltWatchdog" };
        _watchThread.Start();
    }

    // ------------------------------------------------------------------ configuration

    /// <summary>Cycle geometry: start delay (ms) and frame length expressed in encoder counts.</summary>
    public void Configure(ConveyorIoConfig io, long heightLines)
    {
        // what the camera really makes a count: the converter set to wanted / Line Factor, times the Line Factor
        double factor = io.EncoderLineFactor > 0 ? io.EncoderLineFactor : 1;
        double linesPerCount = io.EncoderDirectBench ? 1.0 : EncoderMath.LinesPerCount(io.MmPerCount, io.PixelSizeMm) / factor;
        if (linesPerCount <= 0) linesPerCount = 1.0;
        if (!io.EncoderDirectBench && Math.Abs(linesPerCount - 1.0) >= 0.005)
        {
            linesPerCount = EncoderMath.ConverterFor(linesPerCount).achieved;
        }
        linesPerCount *= factor;

        lock (_lock)
        {
            _heightLines = Math.Max(1, heightLines);
            _linesPerCount = linesPerCount;
            _lineFactor = factor;
            _captureCounts = Math.Max(1, _heightLines / _linesPerCount);
            _mmPerCount = io.MmPerCount;
            _delayMs = Math.Max(0, io.SensorDelayMs);
            _sensorLine = io.SensorLine;
            _useEncoder = io.UseEncoder;
            _useSensor = io.UseSensor;
            _internalLineRateHz = Math.Max(1, io.InternalLineRateHz);
            _abortAfterSeconds = io.UseEncoder ? io.BeltStopAbortSeconds : 0;
            if (!io.UseEncoder)
            {
                _haveTravel = false;
                _stillSince = DateTime.MinValue;
                _countsPerSecond = 0;
                _beltSpeedMmS = 0;
            }
            // Product = HIGH -> the rising edge of the sensor line starts a cycle, product = LOW -> the falling edge.
            _triggerEventName = (io.SensorLine + (io.SensorActiveHigh ? "RisingEdge" : "FallingEdge")).ToLowerInvariant();
            _releaseEventName = (io.SensorLine + (io.SensorActiveHigh ? "FallingEdge" : "RisingEdge")).ToLowerInvariant();
        }
    }

    // ------------------------------------------------------------------ belt watchdog

    /// <summary>
    /// Twice per second: one read of the encoder counter. This keeps running during a capture (it is the only
    /// camera read then) and aborts the capture when the belt has not moved for the configured time.
    /// </summary>
    private void WatchLoop()
    {
        while (true)
        {
            Thread.Sleep(WatchIntervalMs);
            try
            {
                if (!_cam.IsConnected || !_cam.IsGrabbing) continue;

                ConveyorIoConfig io = AppSettings.Current.Io;
                // Read from the settings every tick, so the switch takes effect without an Apply To Camera.
                _useEncoder = io.UseEncoder;
                _useSensor = io.UseSensor;
                _internalLineRateHz = Math.Max(1, io.InternalLineRateHz);

                // Encoder off: not one counter read, and the belt can never pause or abort a capture. The
                // timeouts in Advance still have to run, and an abort clears itself on time alone.
                if (!_useEncoder)
                {
                    lock (_lock)
                    {
                        _haveTravel = false;
                        _countsPerSecond = 0;
                        _beltSpeedMmS = 0;
                        _stillSince = DateTime.MinValue;
                        if (_phase == CapturePhase.Aborted && (DateTime.Now - _abortTime).TotalSeconds > 1.0)
                        {
                            SetPhase(_cam.ProductMode ? CapturePhase.Waiting : CapturePhase.FreeRun, "encoder not used");
                        }
                        Advance();
                    }
                    continue;
                }

                if (!ConveyorIo.SampleEncoder(_cam, io, out _, out double countsPerSecond, out double mmPerSecond)) continue;
                double travel = ConveyorIo.TotalTravelCounts;

                bool abort = false;
                double stoppedFor = 0;
                lock (_lock)
                {
                    DateTime now = DateTime.Now;
                    bool moved = !_haveTravel || travel > _travel;
                    _haveTravel = true;
                    _travel = travel;
                    _lastSampleTime = now;
                    _stillSince = moved ? DateTime.MinValue : (_stillSince == DateTime.MinValue ? now : _stillSince);
                    // The sliding-window rate needs seconds to fall to zero; a counter that does not change is the truth.
                    _countsPerSecond = _stillSince == DateTime.MinValue ? countsPerSecond : 0;
                    _beltSpeedMmS = _stillSince == DateTime.MinValue ? mmPerSecond : 0;

                    if (_phase == CapturePhase.Aborted && moved && (now - _abortTime).TotalSeconds > 1.0)
                    {
                        SetPhase(_cam.ProductMode ? CapturePhase.Waiting : CapturePhase.FreeRun, "belt moving again");
                    }

                    if ((_phase == CapturePhase.Delay || _phase == CapturePhase.Capturing) && _abortAfterSeconds > 0 && _stillSince != DateTime.MinValue)
                    {
                        stoppedFor = (now - _stillSince).TotalSeconds;
                        if (stoppedFor >= _abortAfterSeconds)
                        {
                            abort = true;
                            SetPhase(CapturePhase.Aborted, "belt stopped");
                            _triggerGeneration++;
                            _queueGeneration++;
                            _queued.Clear();
                            _abortTime = now;
                            _abortedCaptures++;
                        }
                    }

                    Advance();
                }

                if (abort)
                {
                    AppLog.Warn(Cat, $"Belt stopped for {stoppedFor:F1} s during a capture: frame aborted and camera re-armed");
                    _cam.AbortFrame("belt stopped during capture");
                }
            }
            catch (Exception ex)
            {
                AppLog.Error(Cat, "Belt watchdog failed", ex);
            }
        }
    }

    // ------------------------------------------------------------------ inputs

    /// <summary>One polled sample from the Manual page: sensor state (true = product).</summary>
    public void OnSample(bool sensorActive, long counter, double countsPerSecond)
    {
        lock (_lock)
        {
            bool edge = sensorActive && !_previousSensorActive;
            _previousSensorActive = sensorActive;

            if (!_cam.ProductMode)
            {
                if (_phase != CapturePhase.Aborted) _phase = CapturePhase.FreeRun;
                return;
            }
            if (_phase == CapturePhase.FreeRun) _phase = CapturePhase.Waiting;

            if (edge && _useSensor) OnSensorEdge(DateTime.Now);
            Advance();
        }
    }

    /// <summary>
    /// The sensor started to see a product. The same physical edge arrives from the camera event and from the
    /// polled sample, so anything within one second of the previous edge is the same edge.
    /// </summary>
    private void OnSensorEdge(DateTime now)
    {
        if ((now - _lastEdgeTime).TotalSeconds < 1.0) return;
        _lastEdgeTime = now;

        // In manual mode the operator says when a product arrives; a real sensor edge is only noted.
        if (ConveyorIo.ManualTriggerActive)
        {
            AppLog.Info(Cat, "Sensor fired, but manual mode is on: press Start to capture this product");
            return;
        }

        HandleProductEdge(now, false, "sensor edge");
    }

    /// <summary>
    /// The operator says a product arrived - the Start button standing in for the photo sensor (user request
    /// 2026-10-05, the sensor is faulty). It is the SAME path as a sensor edge: the start delay runs, then the
    /// frame starts, and a press during a capture queues that product with its own moment. Returns what became
    /// of the press, for the page to show.
    /// </summary>
    public string ProductDetected(string source)
    {
        lock (_lock)
        {
            DateTime now = DateTime.Now;
            if ((now - _lastButtonTime).TotalSeconds < 0.3) return "ignored: pressed twice within 300 ms";
            _lastButtonTime = now;

            if (!_cam.ProductMode) return "ignored: the camera is not waiting for products";
            return HandleProductEdge(now, true, source);
        }
    }

    /// <summary>
    /// A product arrived. Started now when the camera is free, otherwise queued with ITS OWN edge time so its
    /// frame begins the start delay after that edge, while the board before it is still being captured.
    /// Must be called holding the lock.
    /// </summary>
    private string HandleProductEdge(DateTime now, bool fromButton, string source)
    {

        double delayMs = ConveyorIo.SoftwareDelayMs;

        if (_phase == CapturePhase.Waiting || _phase == CapturePhase.Done || _phase == CapturePhase.FreeRun || _phase == CapturePhase.Aborted)
        {
            _triggerTime = now;
            _triggerTravel = TravelNow;
            _captureStartTime = DateTime.MinValue;
            _warning = "";                                   // a new product: the last one's warning is done with
            SetPhase(CapturePhase.Delay, source);

            // With no PC-timed delay the camera's own hardware line starts the frame - but the button has no
            // line, so it sends the trigger itself through the same path (delay 0 = at once).
            if (delayMs > 0 || fromButton) ScheduleFrameStart(now, delayMs, ++_triggerGeneration);

            AppLog.Info(Cat, $"Product detected ({source}): its frame starts in {delayMs:F0} ms");
            return delayMs > 0 ? $"capture starts in {delayMs:F0} ms" : "capturing now";
        }

        // A product announced while the camera is working is NOT under the camera yet - it is upstream, like
        // one the photo sensor has just seen - so it waits out the start delay from the moment it was
        // announced, exactly as a sensor product does. The button only skips the delay when the camera is
        // free, where the board really is under it (user rule 2026-10-05).
        double queueDelayMs = delayMs > 0 ? delayMs : _delayMs;

        bool canQueue = (delayMs > 0 || fromButton) && _queued.Count < MaxQueued;
        if (canQueue)
        {
            var pending = new PendingProduct
            {
                Id = ++_nextQueueId,
                EdgeTime = now,
                Travel = TravelNow,
                WhenFree = queueDelayMs <= 0      // no delay configured at all: the only sane rule left
            };
            _queued.Add(pending);

            if (pending.WhenFree)
            {
                AppLog.Info(Cat, $"Product detected during a capture ({_phase}, {source}): queued as #{_queued.Count} of {MaxQueued}, it is captured as soon as the camera is free (no start delay is set)");
            }
            else
            {
                AppLog.Info(Cat, $"Product detected during a capture ({_phase}, {source}): queued as #{_queued.Count} of {MaxQueued}, its frame starts {queueDelayMs:F0} ms after it was announced");
                pending.Dispatched = true;
                ScheduleFrameStart(now, queueDelayMs, _queueGeneration, true, pending.Id);
            }
            return pending.WhenFree
                ? $"queued ({_queued.Count} of {MaxQueued} waiting)"
                : $"queued ({_queued.Count} of {MaxQueued} waiting), starts in {queueDelayMs:F0} ms";
        }

        // Either the queue is full - the products come closer together than a frame takes, which the machine
        // cannot do - or the camera times the delay itself and has no room for a second trigger.
        _ignoredTriggers++;
        string why = _queued.Count >= MaxQueued ? $"the queue is full ({MaxQueued} waiting)"
                                                : "the camera times the delay itself";
        AppLog.Warn(Cat, $"Product detected during a capture ({_phase}, {source}): skipped - {why}");
        return "skipped: " + why;
    }

    /// <summary>
    /// The queued product becomes the one being captured, if the camera is free by now. False when it is not:
    /// the products come closer together than a frame takes and this one cannot be captured at all.
    /// </summary>
    private bool PromoteQueued(int generation, int queueId)
    {
        lock (_lock)
        {
            if (generation != _queueGeneration) return false;      // the whole queue was dropped meanwhile

            PendingProduct? pending = null;
            for (int i = 0; i < _queued.Count; i++)
                if (_queued[i].Id == queueId) { pending = _queued[i]; _queued.RemoveAt(i); break; }
            if (pending == null) return false;

            bool free = _phase == CapturePhase.Waiting || _phase == CapturePhase.Done
                     || _phase == CapturePhase.FreeRun || _phase == CapturePhase.Aborted;
            if (!free)
            {
                _queuedSkipped++;
                _warning = "PRODUCT SKIPPED: the camera was still busy with the one before (products closer than one frame).";
                AppLog.Warn(Cat, _warning + $" (phase {_phase}, {_queuedSkipped} skipped so far, {_queued.Count} still waiting)");
                return false;
            }

            _triggerTime = pending.EdgeTime;
            _triggerTravel = pending.Travel;
            _captureStartTime = DateTime.MinValue;
            SetPhase(CapturePhase.Delay, "queued product");
            _triggerGeneration++;      // the active slot is this product now
            AppLog.Info(Cat, $"Queued product taken over, {_queued.Count} still waiting");
            return true;
        }
    }

    /// <summary>How many products are waiting for the camera right now.</summary>
    public int QueuedCount { get { lock (_lock) { return _queued.Count; } } }

    private void SetPhase(CapturePhase phase, string cause)
    {
        if (_phase == phase) return;

        DateTime now = DateTime.Now;
        string since = _triggerTime == DateTime.MinValue ? "" : $" +{(now - _triggerTime).TotalSeconds:F2} s after the sensor, belt travelled {TravelNow - _triggerTravel:F0} counts";
        AppLog.Info(Cat, $"Phase {_phase} -> {phase} ({cause}){since}");

        // The phase that is ENDING is the one that was being timed.
        double heldMs = (now - _phaseSince).TotalMilliseconds;
        switch (_phase)
        {
            case CapturePhase.Delay: _phaseDelayMs = heldMs; break;
            case CapturePhase.Capturing: _phaseCaptureMs = heldMs; break;
            case CapturePhase.Transfer: _phaseTransferMs = heldMs; break;
        }
        System.Diagnostics.Debug.WriteLine($"[CAPTURE] {_phase} took {heldMs:F0} ms -> {phase} ({cause})");

        _phase = phase;
        _phaseSince = now;

        if (phase == CapturePhase.Delay)
        {
            // A new board: the numbers of the one before are spent.
            _phaseDelayMs = 0;
            _phaseCaptureMs = 0;
            _phaseTransferMs = 0;
        }
        else if (phase == CapturePhase.Waiting || phase == CapturePhase.Done
              || phase == CapturePhase.FreeRun || phase == CapturePhase.Aborted)
        {
            // The camera is free: the oldest product the operator announced by hand goes now.
            for (int i = 0; i < _queued.Count; i++)
            {
                if (_queued[i].Dispatched || !_queued[i].WhenFree) continue;
                _queued[i].Dispatched = true;
                ScheduleFrameStart(_queued[i].EdgeTime, 0, _queueGeneration, true, _queued[i].Id);
                break;
            }
        }
        else if (phase == CapturePhase.Done)
        {
            _lastDelayMs = _phaseDelayMs;
            _lastCaptureMs = _phaseCaptureMs;
            _lastTransferMs = _phaseTransferMs;

            double total = _triggerTime == DateTime.MinValue ? 0 : (now - _triggerTime).TotalMilliseconds;
            string line = $"delay {_lastDelayMs:F0} ms + scan {_lastCaptureMs:F0} ms + transfer {_lastTransferMs:F0} ms"
                        + $" = {total:F0} ms from the sensor edge";
            System.Diagnostics.Debug.WriteLine("[CAPTURE] board captured: " + line);
            AppLog.Info(Cat, "Capture time: " + line);
        }
    }

    /// <summary>
    /// Start delay longer than the camera's own trigger delay: wait on the PC clock from the sensor edge, then
    /// start the frame with a software trigger. Nothing is fired when the cycle was aborted meanwhile, the camera
    /// left sensor mode or grabbing stopped.
    /// </summary>
    private void ScheduleFrameStart(DateTime edgeTime, double delayMs, int generation, bool queued = false, int queueId = 0)
    {
        var thread = new Thread(() =>
        {
            try
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                double wait = delayMs - (DateTime.Now - edgeTime).TotalMilliseconds;
                while (true)
                {
                    double remaining = wait - clock.Elapsed.TotalMilliseconds;
                    if (remaining <= 0) break;
                    if (generation != Volatile.Read(ref (queued ? ref _queueGeneration : ref _triggerGeneration))) return;
                    // Sleep is only accurate to ~15 ms: the last stretch is waited out actively.
                    if (remaining > 25) Thread.Sleep(10); else Thread.SpinWait(200);
                }
                if (generation != Volatile.Read(ref (queued ? ref _queueGeneration : ref _triggerGeneration))) return;

                // A queued product takes over only when the camera has finished the one before it.
                if (queued && !PromoteQueued(generation, queueId)) return;

                bool ok = _cam.ProductMode && _cam.IsGrabbing && _cam.SoftwareTrigger();
                double late = clock.Elapsed.TotalMilliseconds - wait;
                if (ok)
                {
                    AppLog.Info(Cat, $"Frame started by the PC {delayMs:F0} ms after the sensor (sent {late:F1} ms late)");
                    return;
                }

                lock (_lock)
                {
                    if (generation != _triggerGeneration) return;
                    _warning = "FRAME NOT STARTED: software trigger failed" + (_cam.IsGrabbing ? ": " + _cam.LastError : " (grab stopped)") + ".";
                    AppLog.Warn(Cat, _warning);
                    if (_phase == CapturePhase.Delay) SetPhase(_cam.ProductMode ? CapturePhase.Waiting : CapturePhase.FreeRun, "frame start failed");
                }
            }
            catch (Exception ex)
            {
                AppLog.Error(Cat, "PC-timed frame start failed", ex);
            }
        })
        { IsBackground = true, Name = "FrameStartDelay", Priority = ThreadPriority.AboveNormal };
        thread.Start();
    }

    private void OnCameraEvent(string name)
    {
        string n = name.ToLowerInvariant();
        DateTime now = DateTime.Now;

        bool newProduct = _useSensor && n == _triggerEventName && _cam.ProductMode && !CaptureInProgress;

        lock (_lock)
        {
            if (!_cam.ProductMode) return;
            if (_phase == CapturePhase.FreeRun) _phase = CapturePhase.Waiting;

            if (n == _triggerEventName && _useSensor)
            {
                _sensorOnTime = now;
                AppLog.Info(Cat, $"Event {name}: sensor ON, belt {_beltSpeedMmS:F1} mm/s ({_countsPerSecond:F0} counts/s)");
                OnSensorEdge(now);
            }
            else if (n == _releaseEventName && _useSensor)
            {
                if (_sensorOnTime != DateTime.MinValue)
                {
                    double counts = (now - _sensorOnTime).TotalSeconds * _countsPerSecond;
                    AppLog.Info(Cat, $"Event {name}: sensor OFF after {(now - _sensorOnTime).TotalSeconds:F2} s = {counts:F0} counts = {counts * _mmPerCount:F0} mm (length of what passed the sensor, at {_mmPerCount:F4} mm/count)");
                }
            }
            else if (n.Contains("framestart"))
            {
                _frameEventsSeen = true;
                if (_phase == CapturePhase.Waiting || _phase == CapturePhase.Done)
                {
                    // Capture began without a sensor edge being seen (edge event missed): open the cycle here.
                    _triggerTime = now;
                    _triggerTravel = TravelNow;
                }
                _captureStartTime = now;
                _captureStartTravel = TravelNow;
                _measuredDelayMs = (now - _triggerTime).TotalMilliseconds;
                AppLog.Info(Cat, $"Event {name}: capture starts {_measuredDelayMs:F0} ms after the sensor (configured delay {_delayMs:F0} ms), belt travelled {_captureStartTravel - _triggerTravel:F0} counts = {(_captureStartTravel - _triggerTravel) * _mmPerCount:F0} mm");
                SetPhase(CapturePhase.Capturing, "camera FrameStart");
            }
            else if (n.Contains("frameend"))
            {
                _frameEventsSeen = true;
                if (_captureStartTime != DateTime.MinValue)
                {
                    CheckFrame(now);
                }
                if (_phase == CapturePhase.Capturing || _phase == CapturePhase.Delay) SetPhase(CapturePhase.Transfer, "camera FrameEnd");
            }
        }

        // What the camera itself reports when the sensor fires (a few small reads, once per product). Skipped
        // when a short PC-timed delay is running: the reads would sit in front of the software trigger.
        double softwareDelayMs = ConveyorIo.SoftwareDelayMs;
        if (newProduct && (softwareDelayMs <= 0 || softwareDelayMs >= 500))
        {
            _cam.TryGetInt("TriggerLineRate", out long input);
            _cam.TryGetInt("ResultingTriggerLineRate", out long output);
            _cam.TryGetFloat("ExposureTime", out float exposure);
            _cam.TryGetInt("Height", out long height);
            AppLog.Info(Cat, $"Camera at sensor ON: encoder {input} Hz -> line trigger {output} Hz (period {(output > 0 ? 1_000_000.0 / output : 0):F0} us), exposure {exposure:F0} us, Height {height}, " +
                             (softwareDelayMs > 0 ? $"start delay {softwareDelayMs:F0} ms timed by the PC" : $"start delay {_delayMs:F0} ms by the camera"));
        }
    }

    /// <summary>
    /// Self-check of the frame that just ended: belt travel between FrameStart and FrameEnd gives the real lines
    /// per encoder count. Less than configured = the camera dropped line triggers and the image is compressed.
    /// </summary>
    private void CheckFrame(DateTime now)
    {
        double seconds = (now - _captureStartTime).TotalSeconds;
        if (!_useEncoder)
        {
            // Nothing to compare against without the encoder: the frame is timed by the camera itself.
            if (seconds > 0)
            {
                AppLog.Info(Cat, $"Frame check: {_heightLines} lines in {seconds:F2} s = {_heightLines / seconds:F0} lines/s " +
                                 $"(encoder not used, internal line rate {_internalLineRateHz:F0} Hz)");
            }
            _measuredLinesPerCount = 0;
            _warning = "";
            return;
        }

        double counts = TravelNow - _captureStartTravel;
        if (counts < 10 || seconds <= 0)
        {
            return;
        }

        _measuredLinesPerCount = _heightLines / counts;
        double shortfall = 1.0 - _measuredLinesPerCount / _linesPerCount;
        double lineRate = _heightLines / seconds;
        AppLog.Info(Cat, $"Frame check: {_heightLines} lines in {seconds:F2} s = {lineRate:F0} lines/s over {counts:F0} counts = {_measuredLinesPerCount:F2} lines/count (expected {_linesPerCount:F2}, Line Factor {_lineFactor:0.###} would be {_lineFactor * _measuredLinesPerCount / _linesPerCount:0.###}); " +
                         $"delay was {_measuredDelayMs:F0} ms (configured {_delayMs:F0})");

        if (shortfall > DropWarningFraction)
        {
            _warning = $"LINES DROPPED: {shortfall * 100:F0} % missing, filled with black lines above and below. Lower Exposure (Device > 2. Camera) or slow the belt.";
            _cam.FillNextFrame(_linesPerCount / _measuredLinesPerCount);
            AppLog.Warn(Cat, _warning);
        }
        else
        {
            _cam.FillNextFrame(1);
            _warning = "";
        }
    }

    private void OnFrame(FrameInfo frame)
    {
        lock (_lock)
        {
            _frameTime = DateTime.Now;
            _frameNumber = frame.FrameNumber;
            _frameWidth = frame.Width;
            _frameHeight = frame.Height;
            if (_phase != CapturePhase.FreeRun)
            {
                _cycleSeconds = _triggerTime == DateTime.MinValue ? 0 : (_frameTime - _triggerTime).TotalSeconds;
                AppLog.Info(Cat, $"Frame #{frame.FrameNumber} received {frame.Width} x {frame.Height}, {_cycleSeconds:F2} s after the sensor");
                SetPhase(CapturePhase.Done, "frame received");
            }
        }
    }

    // ------------------------------------------------------------------ state

    private static bool IsBusy(CapturePhase phase) =>
        phase == CapturePhase.Delay || phase == CapturePhase.Capturing || phase == CapturePhase.Transfer;

    /// <summary>Accumulated belt travel right now: the last half-second sample carried forward by the belt speed.</summary>
    private double TravelNow
    {
        get
        {
            if (_lastSampleTime == DateTime.MinValue) return _travel;
            return _travel + _countsPerSecond * Math.Min(1.0, Math.Max(0, (DateTime.Now - _lastSampleTime).TotalSeconds));
        }
    }

    /// <summary>
    /// Timeouts, and - only while the camera has never sent a FrameStart / FrameEnd event - phase changes
    /// estimated from the start delay and the belt travel.
    /// </summary>
    private void Advance()
    {
        if (!_frameEventsSeen)
        {
            if (_phase == CapturePhase.Delay && (DateTime.Now - _triggerTime).TotalMilliseconds >= _delayMs)
            {
                _captureStartTime = DateTime.Now;
                _captureStartTravel = TravelNow;
                SetPhase(CapturePhase.Capturing, "estimated: start delay elapsed");
            }
            if (_phase == CapturePhase.Capturing && (_useEncoder
                    ? TravelNow - _captureStartTravel >= _captureCounts
                    : _captureStartTime != DateTime.MinValue && (DateTime.Now - _captureStartTime).TotalSeconds >= CaptureSeconds()))
            {
                SetPhase(CapturePhase.Transfer, _useEncoder ? "estimated: belt travelled the frame length" : "estimated: the frame time elapsed");
            }
        }

        // A cycle the camera never continues must not block the next product: with a PC-timed start delay the
        // next frame can only be started from the Waiting phase.
        DateTime now = DateTime.Now;
        if (_frameEventsSeen && _phase == CapturePhase.Delay && (now - _triggerTime).TotalMilliseconds > _delayMs + StartTimeoutMs)
        {
            _warning = $"NO FRAME START within {(_delayMs + StartTimeoutMs) / 1000.0:F1} s of the sensor: product not captured.";
            AppLog.Warn(Cat, _warning);
            _triggerGeneration++;
            SetPhase(CapturePhase.Waiting, "camera did not start a frame");
        }
        if (_phase == CapturePhase.Capturing && (_useEncoder
                ? TravelNow - _captureStartTravel > 3 * _captureCounts + 1000
                : _captureStartTime != DateTime.MinValue && (now - _captureStartTime).TotalSeconds > 3 * CaptureSeconds() + 5))
        {
            AppLog.Warn(Cat, _useEncoder
                ? "The belt travelled three frame lengths without the camera ending the frame: waiting for the next product"
                : "Three frame times passed without the camera ending the frame: waiting for the next product");
            SetPhase(CapturePhase.Waiting, "camera did not end the frame");
        }
        if (_phase == CapturePhase.Transfer && (now - _phaseSince).TotalSeconds > TransferTimeoutSeconds)
        {
            AppLog.Warn(Cat, $"No image arrived within {TransferTimeoutSeconds:F0} s after the frame ended: waiting for the next product");
            SetPhase(CapturePhase.Waiting, "frame did not arrive");
        }

        if (_phase == CapturePhase.Done && (DateTime.Now - _frameTime).TotalSeconds > 3.0)
        {
            SetPhase(CapturePhase.Waiting, "ready for the next product");
        }
    }

    /// <summary>True from the sensor edge until the frame has arrived.</summary>
    /// <summary>How long the last board waited out the start delay: sensor edge -> camera FrameStart.</summary>
    public double LastDelayMs => _lastDelayMs;

    /// <summary>How long the camera took to scan the last board: FrameStart -> FrameEnd.</summary>
    public double LastCaptureMs => _lastCaptureMs;

    /// <summary>How long the last frame took to come over the wire: FrameEnd -> frame in hand.</summary>
    public double LastTransferMs => _lastTransferMs;

    public bool CaptureInProgress
    {
        get { lock (_lock) { return IsBusy(_phase); } }
    }

    /// <summary>
    /// Stops the capture that is running: any pending software trigger is cancelled, the queued product is
    /// dropped and the camera is re-armed, exactly as the belt watchdog does. False when nothing was running.
    /// It is the way out of a frame the sensor should never have started (user request 2026-10-05).
    /// </summary>
    public bool AbortCapture(string reason)
    {
        lock (_lock)
        {
            if (!IsBusy(_phase)) return false;
            SetPhase(CapturePhase.Aborted, reason);
            _triggerGeneration++;
            _queueGeneration++;
            _queued.Clear();
            _abortTime = DateTime.Now;
            _abortedCaptures++;
        }

        AppLog.Warn(Cat, "Capture stopped: " + reason);
        _cam.AbortFrame(reason);
        return true;
    }

    /// <summary>
    /// False while a frame is being captured: the pages must not read camera parameters then (the watchdog's
    /// single counter read is the exception). Turns true again if the frame is long overdue.
    /// </summary>
    public bool PollingAllowed
    {
        get
        {
            lock (_lock)
            {
                if (!IsBusy(_phase)) return true;
                double expected = _delayMs / 1000.0 + CaptureSeconds();
                return (DateTime.Now - _triggerTime).TotalSeconds > expected * 2.0 + 3.0;
            }
        }
    }

    /// <summary>
    /// How long one frame takes: the belt travel of a frame at the measured speed with the encoder, the frame
    /// height at the internal line rate without it.
    /// </summary>
    private double CaptureSeconds()
    {
        if (!_useEncoder) return _heightLines / Math.Max(1.0, _internalLineRateHz);
        return _countsPerSecond > 0 ? _captureCounts / _countsPerSecond : 30;
    }

    public CaptureSnapshot Snapshot()
    {
        lock (_lock)
        {
            Advance();

            // With the encoder off the belt is not watched at all, so it never reads as stopped and no phase
            // waits for it (user request 2026-10-14).
            bool beltMoving = !_useEncoder || (_haveTravel && _stillSince == DateTime.MinValue && _countsPerSecond > 0);
            string belt = !_useEncoder ? $"no encoder, {_internalLineRateHz:F0} Hz"
                        : !_haveTravel ? "belt speed unknown"
                        : beltMoving ? $"belt {_beltSpeedMmS:F1} mm/s" : "BELT STOPPED";
            string lastFrame = _frameTime == DateTime.MinValue
                ? "no frame yet"
                : $"#{_frameNumber} at {_frameTime:HH:mm:ss}, {_frameWidth} x {_frameHeight}";
            string counters = (_ignoredTriggers > 0 ? $"   Skipped: {_ignoredTriggers}" : "")
                            + (_queuedSkipped > 0 ? $"   Camera busy: {_queuedSkipped}" : "")
                            + (_abortedCaptures > 0 ? $"   Aborted: {_abortedCaptures}" : "");

            string sensorStep = _triggerTime == DateTime.MinValue ? "idle" : $"detected {_triggerTime:HH:mm:ss.f}";
            string frameStep = _frameTime == DateTime.MinValue ? "-" : $"#{_frameNumber}  {_frameTime:HH:mm:ss.f}" + (_cycleSeconds > 0 ? $"  ({_cycleSeconds:F1} s)" : "");
            string delayDoneStep = _delayMs <= 0 ? "none (0 ms)" : _measuredDelayMs >= 0 ? $"{_measuredDelayMs:F0} ms (set {_delayMs:F0})" : $"{_delayMs:F0} ms";
            string captureDoneStep = _measuredLinesPerCount > 0
                ? $"{_heightLines:N0} lines, {_measuredLinesPerCount:F2} per count (set {_linesPerCount:F2})"
                : $"{_heightLines:N0} lines";

            double sinceTriggerMs = _triggerTime == DateTime.MinValue ? 0 : Math.Max(0, (DateTime.Now - _triggerTime).TotalMilliseconds);
            double sinceStart = Math.Max(0, TravelNow - _captureStartTravel);
            double delayDone = _delayMs > 0 ? Math.Min(0.99, sinceTriggerMs / _delayMs) : 0.99;
            double captureDone = Math.Min(0.99, sinceStart / _captureCounts);
            double stoppedFor = _stillSince == DateTime.MinValue ? 0 : (DateTime.Now - _stillSince).TotalSeconds;
            string stopNote = !beltMoving && _haveTravel
                ? (_abortAfterSeconds > 0 ? $"   Stopped {stoppedFor:F1} s, aborts at {_abortAfterSeconds:F1} s." : "   Paused until the belt moves.")
                : "";

            CaptureSnapshot Make(string title, string detail, double progress, int step, string s1, string s2, string s3, string s4, bool paused = false) =>
                new()
                {
                    Phase = _phase, Title = title, Detail = detail, Progress = progress, ActiveStep = step,
                    SensorStep = s1, DelayStep = s2, CaptureStep = s3, FrameStep = s4, Paused = paused,
                    BeltSpeedMmS = _beltSpeedMmS, BeltMoving = beltMoving, Warning = _warning
                };

            switch (_phase)
            {
                case CapturePhase.FreeRun:
                    return Make("FREE RUN", $"Frames come one after another ({belt}).   Last: {lastFrame}",
                        -1, 0, "-", "-", "-", frameStep);

                case CapturePhase.Waiting when !_useSensor:
                    return Make("WAITING FOR CAPTURE",
                        "Press Capture." + (_frameTime == DateTime.MinValue ? "" : $"   Last: {lastFrame}"),
                        -1, 0, "-", delayDoneStep, captureDoneStep, frameStep);

                case CapturePhase.Waiting:
                    return Make(beltMoving || !_haveTravel ? "WAITING FOR PRODUCT" : "WAITING - BELT STOPPED",
                        $"Sensor idle, {belt}." + (beltMoving ? "" : " Waits for the belt.") + $"   Last: {lastFrame}{counters}",
                        -1, 0, "idle", delayDoneStep, captureDoneStep, frameStep, !beltMoving && _haveTravel);

                case CapturePhase.Delay:
                    return Make(beltMoving ? "PRODUCT DETECTED - DELAY" : "PRODUCT DETECTED - BELT STOPPED",
                        $"Sensor {sinceTriggerMs:F0} ms ago, capture at {_delayMs:F0} ms ({belt}).{stopNote}",
                        delayDone, 2, sensorStep, $"{Math.Min(sinceTriggerMs, _delayMs):F0} / {_delayMs:F0} ms", "waiting", "-", !beltMoving);

                case CapturePhase.Capturing:
                    return Make(beltMoving ? "CAPTURING" : "CAPTURING - BELT STOPPED",
                        $"About {captureDone * _heightLines:N0} of {_heightLines:N0} lines ({captureDone * 100:F0} %), {belt}.{stopNote}",
                        captureDone, 3, sensorStep, delayDoneStep, $"{captureDone * _heightLines:N0} / {_heightLines:N0} lines", "-", !beltMoving);

                case CapturePhase.Transfer:
                    return Make("FRAME COMPLETE - TRANSFERRING", "All lines in, the image is on its way.",
                        1, 4, sensorStep, delayDoneStep, captureDoneStep, "transferring...");

                case CapturePhase.Aborted:
                    return Make(_useEncoder ? "CAPTURE ABORTED - BELT STOPPED" : "CAPTURE ABORTED",
                        (_useEncoder
                            ? $"Belt stood {_abortAfterSeconds:F1} s at {_abortTime:HH:mm:ss}: frame dropped, ready again."
                            : $"Stopped at {_abortTime:HH:mm:ss}: frame dropped, ready again.") + counters,
                        -1, 0, sensorStep, "-", "aborted", "-", true);

                default:
                    return Make("FRAME RECEIVED", $"{lastFrame}, {belt}.{counters}",
                        1, 4, sensorStep, delayDoneStep, captureDoneStep, frameStep);
            }
        }
    }

    public void ResetCounters()
    {
        lock (_lock)
        {
            _ignoredTriggers = 0;
            _queuedSkipped = 0;
            _abortedCaptures = 0;
            _warning = "";
        }
    }
}
