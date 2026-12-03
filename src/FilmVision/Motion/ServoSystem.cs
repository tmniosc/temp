using System.Globalization;
using Advantech.Motion;
using FilmVision.Core;

namespace FilmVision.Motion;

/// <summary>
/// The servo system: the PCI-1203 EtherCAT card, the axes open on it (slave 1..4 = X, Y, Z1, Z2), the motion
/// models and their runner. The single owner of the card, as <c>LineScanCamera.Instance</c> is of the camera; the
/// Servo System tab of the Device page drives it. The structure is ServoPci1203's (MotorControl\ServoPci1203_src).
/// </summary>
public sealed class ServoSystem : IDisposable
{
    private const string Cat = "SERVO";

    public static ServoSystem Instance { get; } = new();

    private List<KeyValuePair<PropertyID, uint>>? _suspendedLimits;
    private ServoAxis? _suspendedOn;
    private volatile bool _busy;

    private ServoSystem()
    {
        Runner = new ModelRunner(Axes, Master);
        Store = new MotionModelStore(Util.AppPaths.ServoModelDirectory);
    }

    public Pci1203Master Master { get; } = new();
    public AxisPool Axes { get; } = new();
    public ModelRunner Runner { get; }
    public MotionModelStore Store { get; }

    /// <summary>The axis the Setting tabs act on (never null; not open when nothing is).</summary>
    public ServoAxis Axis => Axes.Selected;

    public ushort Ring => AppSettings.Current.Servo.Ring;

    /// <summary>True while <see cref="Connect"/> runs on its worker: the axes are being opened, leave them alone.</summary>
    public bool Busy => _busy;

    /// <summary>What the connection last came to, in a few words, for the window's footer.</summary>
    public string StateMessage { get; private set; } = "not connected";

    /// <summary>A line for the tab's log, raised on whatever thread wrote it. Also written to the app log.</summary>
    public event Action<string>? Logged;

    /// <summary>The card or the set of open axes changed.</summary>
    public event Action? Changed;

    private readonly Queue<string> _recent = new();

    /// <summary>The last lines written, timestamped, for a view that opens after the startup connect has logged.</summary>
    public string[] RecentLog
    {
        get { lock (_recent) return _recent.ToArray(); }
    }

    public void Log(string message)
    {
        AppLog.Info(Cat, message);
        string line = $"[{DateTime.Now:HH:mm:ss.fff}] {message}";
        lock (_recent)
        {
            _recent.Enqueue(line);
            while (_recent.Count > 500) _recent.Dequeue();
        }
        Logged?.Invoke(line);
    }

    /// <summary>The card or the open axes changed by hand (Open, Open Axis...): <see cref="StateMessage"/> says so.</summary>
    public void RaiseChanged()
    {
        if (!_busy && Master.IsOpen) StateMessage = $"{Master.DeviceName}, {Axes.OpenAxes.Count} axis/axes open";
        Changed?.Invoke();
    }

    /// <summary>X, Y, Z1, Z2 for slaves 1..4: the order of the EtherCAT chain on the machine.</summary>
    public static string AxisName(int slaveId) => slaveId switch
    {
        1 => "X",
        2 => "Y",
        3 => "Z1",
        4 => "Z2",
        _ => "slave " + slaveId
    };

    public static string AxisLabel(ServoAxis axis)
    {
        int id = axis.ResolvedSlaveId >= 0 ? axis.ResolvedSlaveId : axis.OpenedSlaveId;
        return id >= 0 ? $"{AxisName(id)}  ({axis.OpenedAs})" : axis.OpenedAs;
    }

    /// <summary>
    /// What ServoPci1203 does at start: open the first card, start the ring, wait up to 5 s for the slaves, open an
    /// axis for each with its saved mm calibration, and Servo ON every axis when <paramref name="servoOn"/>.
    /// Blocks for seconds: call it off the UI thread.
    /// </summary>
    public void Connect(bool servoOn)
    {
        if (_busy) return;
        _busy = true;
        try
        {
            ConnectCore(servoOn);
        }
        finally
        {
            _busy = false;
            Changed?.Invoke();  // not RaiseChanged: keep what the connect said about itself
        }
    }

    private void ConnectCore(bool servoOn)
    {
        Log("-- Connect --");
        if (!Master.IsOpen)
        {
            List<DeviceEntry> devices;
            try
            {
                devices = Pci1203Master.ListDevices();
            }
            catch (Exception ex)
            {
                Log("  Cannot list the motion cards: " + ex.Message + " - is Common Motion installed?");
                StateMessage = "Common Motion not reachable";
                return;
            }
            if (devices.Count == 0)
            {
                Log("  No card found - check that the PCI-1203 is seated and its driver is installed");
                StateMessage = "no PCI-1203 card found";
                return;
            }
            try
            {
                Master.Open(devices[0].DeviceNumber, devices[0].DeviceName);
                Log($"  Card {devices[0].DeviceName} opened");
            }
            catch (Exception ex)
            {
                Log("  Cannot open card: " + ex.Message);
                Log("  If ServoPci1203 or Motion Utility is holding the card, close it and press Connect again");
                StateMessage = "cannot open the card (ServoPci1203 or Motion Utility using it?)";
                return;
            }
        }

        try
        {
            Master.StartRing(Ring);
            Log("  Start ring " + Ring + " sent");
        }
        catch (Exception ex)
        {
            Log("  Start ring failed: " + ex.Message);
        }

        ushort[] slaves = WaitForSlaves(Ring, 5000);
        if (slaves.Length == 0)
        {
            Log("  No slave found on ring " + Ring + " - check the cable at the IN port (CN3) of the first drive and the drive power");
            StateMessage = $"{Master.DeviceName} open, no drive on ring {Ring}";
            return;
        }
        Log($"  Found {slaves.Length} slave(s): {string.Join(", ", slaves)}");

        int opened = 0;
        foreach (ushort id in slaves)
        {
            EtherCATSlaveStates state;
            try { state = Master.GetSlaveState(Ring, id); }
            catch (Exception) { state = EtherCATSlaveStates.EC_SLAVE_STATE_UNKNOWN; }
            if (state != EtherCATSlaveStates.EC_SLAVE_STATE_OP) Log($"  slave {id} is in state {state} (not OP yet) - trying to open the axis anyway");
            try
            {
                ServoAxis axis = Axes.OpenBySlaveId(Master.Handle, id, 0);
                ApplySavedCalibration(axis);
                opened++;
                Log($"  Axis {AxisName(id)} opened ({axis.OpenedAs})");
            }
            catch (Exception ex)
            {
                Log($"  Cannot open axis for slave {id}: {ex.Message}");
            }
        }
        if (opened > 0) Axes.Select(Axes.OpenAxes[0]);

        int on = 0;
        if (opened > 0 && servoOn) on = ServoOnAll();
        else if (opened > 0) Log("  Servo ON skipped (Servo ON after connect is off)");
        Log($"-- Connected: {opened}/{slaves.Length} axes open, {on} servo ON --");
        StateMessage = $"{Master.DeviceName}, {opened}/{slaves.Length} axes open";
    }

    private ushort[] WaitForSlaves(ushort ring, int timeoutMs)
    {
        for (int waited = 0; waited < timeoutMs; waited += 200)
        {
            try
            {
                ushort[] ids = Master.GetSlaveIds(ring);
                if (ids.Length > 0) return ids;
            }
            catch (Exception) { }
            Thread.Sleep(200);
        }
        return Array.Empty<ushort>();
    }

    /// <summary>Servo ON every open axis and wait up to 3 s for each to report it; says why for those that do not.</summary>
    public int ServoOnAll()
    {
        List<ServoAxis> axes = Axes.OpenAxes;
        foreach (ServoAxis axis in axes)
        {
            try { axis.SetServoOn(true); }
            catch (MotionException ex) { Log($"  Servo ON failed for {AxisLabel(axis)}: {ex.Message}"); }
        }

        int on = 0;
        var waiting = new List<ServoAxis>(axes);
        for (int waited = 0; waited < 3000 && waiting.Count > 0; waited += 150)
        {
            Thread.Sleep(150);
            for (int i = waiting.Count - 1; i >= 0; i--)
            {
                try
                {
                    if (!waiting[i].IsServoOn) continue;
                    Log("  Servo ON: " + AxisLabel(waiting[i]));
                    waiting.RemoveAt(i);
                    on++;
                }
                catch (MotionException) { }
            }
        }
        foreach (ServoAxis axis in waiting)
        {
            string why;
            try { why = $"statusword 0x{axis.StatusWord:X4} = {Sv630n.DescribeStatusWord(axis.StatusWord)}"; }
            catch (MotionException) { why = "statusword not readable"; }
            Log($"  Servo did NOT come on: {AxisLabel(axis)} - {why}");
            Log("    Check latched faults (Reset Error), STO / safety, main power, and whether the slave reached OP");
        }
        return on;
    }

    /// <summary>Puts the axis in mm when axis-units.txt has a line for it; false when it has not (units stay revolutions).</summary>
    public bool ApplySavedCalibration(ServoAxis axis)
    {
        if (!AxisCalibration.TryGet(axis.OpenedAs, out uint ppu, out uint den)) return false;
        if (axis.Ppu != ppu || axis.PpuDenominator != den)
        {
            axis.Ppu = ppu;
            axis.PpuDenominator = den;
        }
        Log(string.Format(CultureInfo.InvariantCulture, "Saved calibration applied to {0} - PPU {1} / {2}, 1 unit = 1 mm", axis.OpenedAs, ppu, den));
        return true;
    }

    // ------------------------------------------------------------------ the card's limit stop during a homing

    public bool LimitsSuspended => _suspendedLimits != null;

    /// <summary>Switches the card's hardware limit stop off on this axis until <see cref="RestoreLimits"/>.</summary>
    public void SuspendLimits(ServoAxis axis)
    {
        RestoreLimits();
        Log("Suspending the card-side hardware limit stop during homing (the drive handles limits itself):");
        _suspendedLimits = axis.SuspendHardwareLimits(Log);
        _suspendedOn = axis;
        if (_suspendedLimits.Count == 0) Log("  WARNING: the card did not allow disabling its limit stop - hitting a limit may still stop homing");
    }

    public void RestoreLimits()
    {
        List<KeyValuePair<PropertyID, uint>>? changed = _suspendedLimits;
        ServoAxis? axis = _suspendedOn;
        _suspendedLimits = null;
        _suspendedOn = null;
        if (changed == null || axis == null || changed.Count == 0) return;
        Log("Restoring the card-side hardware limit stop:");
        axis.RestoreHardwareLimits(changed, Log);
    }

    // ------------------------------------------------------------------ shutdown

    public bool AnyServoOn()
    {
        foreach (ServoAxis axis in Axes.OpenAxes)
        {
            try { if (axis.IsServoOn) return true; }
            catch (Exception) { }
        }
        return false;
    }

    /// <summary>Stops a running model, decelerates every axis, optionally Servo OFF, then closes the axes and the card.</summary>
    public void Close(bool servoOff)
    {
        if (Runner.IsRunning)
        {
            Runner.RequestStop();
            for (int i = 0; i < 50 && Runner.IsRunning; i++) Thread.Sleep(20);
        }
        try { RestoreLimits(); }
        catch (Exception ex) { Log("Failed to restore the limit stop: " + ex.Message); }
        foreach (ServoAxis axis in Axes.OpenAxes)
        {
            try
            {
                axis.StopDecelerate();
                if (servoOff) axis.SetServoOn(false);
            }
            catch (Exception ex)
            {
                Log($"Failed to stop {AxisLabel(axis)}: {ex.Message}");
            }
        }
        try { Axes.CloseAll(); }
        catch (Exception ex) { Log("Failed to close the axes: " + ex.Message); }
        try { Master.Close(); }
        catch (Exception ex) { Log("Failed to close the card: " + ex.Message); }
        StateMessage = "card closed";
        RaiseChanged();
    }

    public void Dispose()
    {
        if (Master.IsOpen) Close(servoOff: false);
    }
}
