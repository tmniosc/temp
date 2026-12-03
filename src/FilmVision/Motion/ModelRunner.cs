using System.Globalization;
using Advantech.Motion;

namespace FilmVision.Motion;

public enum RunOutcome { Completed, Stopped, Faulted }

public sealed class RunProgressEventArgs : EventArgs
{
    public int Loop { get; init; }
    public int TotalLoops { get; init; }
    /// <summary>1-based; 0 while homing before the steps.</summary>
    public int StepIndex { get; init; }
    public int TotalSteps { get; init; }
    public string Message { get; init; } = "";
}

public sealed class RunFinishedEventArgs : EventArgs
{
    public RunOutcome Outcome { get; init; }
    public string Message { get; init; } = "";
}

/// <summary>
/// Runs a model, one step, or a homing of every axis on a thread of its own. In a step every axis starts
/// together and the next step waits until all of them are READY; an axis in ERROR_STOP, a step longer than
/// <see cref="StepTimeoutMs"/> or <see cref="RequestStop"/> decelerates every axis. Events come on that thread.
/// </summary>
public sealed class ModelRunner
{
    private readonly AxisPool _axes;
    private readonly Pci1203Master _master;
    private Thread? _thread;
    private volatile bool _stopRequested;

    public ModelRunner(AxisPool axes, Pci1203Master master)
    {
        _axes = axes;
        _master = master;
    }

    public ushort Ring { get; set; }
    public int StepTimeoutMs { get; set; } = 120000;
    public int PollIntervalMs { get; set; } = 20;
    public bool IsRunning => _thread is { IsAlive: true };

    public event EventHandler<RunProgressEventArgs>? Progress;
    public event EventHandler<RunFinishedEventArgs>? Finished;

    public List<string> CheckReady(MotionModel model)
    {
        List<string> errors = model.Validate();
        errors.AddRange(CheckAxes(model.UsedSlaveIds()));
        return errors;
    }

    public List<string> CheckStepReady(ModelStep step)
    {
        var errors = new List<string>();
        if (step.Moves.Count == 0)
        {
            errors.Add("The selected step has no moves");
            return errors;
        }
        foreach (AxisMove move in step.Moves)
        {
            if (move.Vel <= 0 || move.Acc <= 0 || move.Dec <= 0) errors.Add($"Slave {move.SlaveId}: vel, acc and dec must be greater than 0");
        }
        errors.AddRange(CheckAxes(step.Moves.Select(m => m.SlaveId).Distinct().ToList()));
        return errors;
    }

    /// <summary>Every slave must have an open axis that is Servo ON.</summary>
    private List<string> CheckAxes(List<int> slaveIds)
    {
        var errors = new List<string>();
        foreach (int id in slaveIds)
        {
            ServoAxis? axis = _axes.FindBySlaveId(id);
            if (axis == null)
            {
                errors.Add($"The axis for slave {id} is not open - open it on the Axis / Status tab");
                continue;
            }
            try
            {
                if (!axis.IsServoOn) errors.Add($"The axis for slave {id} is not Servo ON");
            }
            catch (MotionException ex)
            {
                errors.Add($"Cannot read the state of the axis for slave {id}: {ex.Message}");
            }
        }
        return errors;
    }

    public void Start(MotionModel model)
    {
        List<string> errors = CheckReady(model);
        if (errors.Count > 0) throw new InvalidOperationException("Cannot run:\n  " + string.Join("\n  ", errors));
        MotionModel snapshot = model.Clone();
        Launch("ModelRunner.Run", () => RunLoop(snapshot));
    }

    public void StartStep(ModelStep step)
    {
        List<string> errors = CheckStepReady(step);
        if (errors.Count > 0) throw new InvalidOperationException("Cannot run this step:\n  " + string.Join("\n  ", errors));
        ModelStep snapshot = step.Clone();
        Launch("ModelRunner.Step", () => RunGuarded("Step finished", () =>
        {
            Report(1, 1, 1, 1, string.IsNullOrEmpty(snapshot.Name) ? "Go to step" : "Go to: " + snapshot.Name);
            string message = "Step finished";
            return (RunStep(snapshot, ref message), message);
        }));
    }

    /// <summary>Homes every open axis, one after another by slave ID, each with the method stored in its drive.</summary>
    public void StartHomeAll()
    {
        List<int> ids = _axes.KnownSlaveIds();
        if (ids.Count == 0) throw new InvalidOperationException("No axis is open - nothing to home");
        List<string> errors = CheckAxes(ids);
        if (errors.Count > 0) throw new InvalidOperationException("Cannot home:\n  " + string.Join("\n  ", errors));
        Launch("ModelRunner.Home", () => RunGuarded("Homing finished", () =>
        {
            Report(1, 1, 0, 0, $"Homing {ids.Count} axis/axes");
            string message = "Homing finished";
            return (HomeAll(ids, ref message), message);
        }));
    }

    public void RequestStop() => _stopRequested = true;

    private void Launch(string name, ThreadStart body)
    {
        if (IsRunning) throw new InvalidOperationException("The previous run has not finished yet");
        _stopRequested = false;
        _thread = new Thread(body) { IsBackground = true, Name = name };
        _thread.Start();
    }

    private void RunGuarded(string done, Func<(bool ok, string message)> body)
    {
        RunOutcome outcome = RunOutcome.Completed;
        string message = done;
        try
        {
            (bool ok, message) = body();
            if (!ok) outcome = _stopRequested ? RunOutcome.Stopped : RunOutcome.Faulted;
        }
        catch (Exception ex)
        {
            outcome = RunOutcome.Faulted;
            message = "Run failed: " + ex.Message;
        }
        finally
        {
            if (outcome != RunOutcome.Completed) StopAllQuietly();
            Finished?.Invoke(this, new RunFinishedEventArgs { Outcome = outcome, Message = message });
        }
    }

    private void RunLoop(MotionModel model)
    {
        RunOutcome outcome = RunOutcome.Completed;
        string message = "All loops completed";
        try
        {
            if (model.HomeBeforeStart)
            {
                Report(0, model.LoopCount, 0, model.Steps.Count, "Homing every axis before start");
                if (!HomeAll(model.UsedSlaveIds(), ref message))
                {
                    outcome = _stopRequested ? RunOutcome.Stopped : RunOutcome.Faulted;
                    return;
                }
            }
            for (int loop = 1; loop <= model.LoopCount; loop++)
            {
                for (int i = 0; i < model.Steps.Count; i++)
                {
                    if (_stopRequested)
                    {
                        outcome = RunOutcome.Stopped;
                        message = $"Stopped on request at loop {loop} step {i + 1}";
                        return;
                    }
                    ModelStep step = model.Steps[i];
                    Report(loop, model.LoopCount, i + 1, model.Steps.Count, string.IsNullOrEmpty(step.Name) ? "Step " + (i + 1) : step.Name);
                    if (!RunStep(step, ref message))
                    {
                        outcome = _stopRequested ? RunOutcome.Stopped : RunOutcome.Faulted;
                        return;
                    }
                    if (step.DwellMs > 0 && !SleepInterruptible(step.DwellMs))
                    {
                        outcome = RunOutcome.Stopped;
                        message = "Stopped on request during dwell";
                        return;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            outcome = RunOutcome.Faulted;
            message = "Run failed: " + ex.Message;
        }
        finally
        {
            if (outcome != RunOutcome.Completed) StopAllQuietly();
            Finished?.Invoke(this, new RunFinishedEventArgs { Outcome = outcome, Message = message });
        }
    }

    private bool RunStep(ModelStep step, ref string message)
    {
        var moving = new List<ServoAxis>();
        foreach (AxisMove move in step.Moves)
        {
            ServoAxis? axis = _axes.FindBySlaveId(move.SlaveId);
            if (axis == null)
            {
                message = $"Cannot find the axis for slave {move.SlaveId} during the run";
                StopAllQuietly();
                return false;
            }
            try
            {
                axis.ApplySpeedProfile(new SpeedProfile { VelLow = move.Vel / 10, VelHigh = move.Vel, Acc = move.Acc, Dec = move.Dec });
                if (move.Mode == MoveMode.Absolute) axis.MoveAbsolute(move.Target);
                else axis.MoveRelative(move.Target);
                moving.Add(axis);
            }
            catch (MotionException ex)
            {
                message = $"Move command for slave {move.SlaveId} failed: {ex.Message}";
                StopAllQuietly();
                return false;
            }
        }
        return WaitForAll(moving, ref message);
    }

    private bool WaitForAll(List<ServoAxis> moving, ref string message)
    {
        for (int waited = 0; waited < StepTimeoutMs; waited += PollIntervalMs)
        {
            if (_stopRequested)
            {
                StopAllQuietly();
                message = "Stopped on request while moving";
                return false;
            }
            bool allReady = true;
            foreach (ServoAxis axis in moving)
            {
                AxisState state;
                try
                {
                    state = axis.State;
                }
                catch (MotionException ex)
                {
                    message = "Cannot read axis state while moving: " + ex.Message;
                    StopAllQuietly();
                    return false;
                }
                if (state == AxisState.STA_AX_ERROR_STOP)
                {
                    message = $"Axis {axis.OpenedAs} went to ERROR_STOP - check limits, drive faults and the commanded distance";
                    StopAllQuietly();
                    return false;
                }
                if (state != AxisState.STA_AX_READY) allReady = false;
            }
            if (allReady) return true;
            Thread.Sleep(PollIntervalMs);
        }
        message = string.Format(CultureInfo.InvariantCulture, "The step has taken more than {0} s without finishing - stopping", StepTimeoutMs / 1000);
        StopAllQuietly();
        return false;
    }

    private bool HomeAll(List<int> slaveIds, ref string message)
    {
        foreach (int id in slaveIds)
        {
            if (_stopRequested)
            {
                message = "Stopped on request during Home";
                return false;
            }
            ServoAxis? axis = _axes.FindBySlaveId(id);
            if (axis == null)
            {
                message = $"Cannot find the axis for slave {id} to Home";
                return false;
            }
            try
            {
                axis.StartHome(ServoAxis.Cia402HomeModeFor(ReadHomingMethod(id)), HomeDir.NegDir);
            }
            catch (MotionException ex)
            {
                message = $"Home command for slave {id} failed: {ex.Message}";
                return false;
            }
            if (!WaitForAll(new List<ServoAxis> { axis }, ref message)) return false;
        }
        return true;
    }

    /// <summary>The method stored in the drive (0x6098); 35, "current position is home", when it cannot be read.</summary>
    private int ReadHomingMethod(int slaveId)
    {
        try
        {
            int method = Convert.ToInt32(_master.ReadSdo(Ring, (ushort)slaveId, 0x6098, 0, CoeType.I8), CultureInfo.InvariantCulture);
            return method is >= 1 and <= 37 ? method : 35;
        }
        catch (Exception)
        {
            return 35;
        }
    }

    private bool SleepInterruptible(int ms)
    {
        for (int slept = 0; slept < ms; slept += PollIntervalMs)
        {
            if (_stopRequested) return false;
            Thread.Sleep(Math.Min(PollIntervalMs, ms - slept));
        }
        return true;
    }

    private void StopAllQuietly()
    {
        foreach (ServoAxis axis in _axes.OpenAxes)
        {
            try { axis.StopDecelerate(); }
            catch (Exception) { }
        }
    }

    private void Report(int loop, int totalLoops, int stepIndex, int totalSteps, string message) =>
        Progress?.Invoke(this, new RunProgressEventArgs { Loop = loop, TotalLoops = totalLoops, StepIndex = stepIndex, TotalSteps = totalSteps, Message = message });
}
