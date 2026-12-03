using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using Advantech.Motion;

namespace ServoPci1203.Motion;

public sealed class ModelRunner
{
	private readonly AxisPool _axes;

	private readonly Pci1203Master _master;

	private Thread _thread;

	private volatile bool _stopRequested;

	public ushort Ring { get; set; }

	public int StepTimeoutMs { get; set; }

	public int PollIntervalMs { get; set; }

	public bool IsRunning
	{
		get
		{
			if (_thread != null)
			{
				return _thread.IsAlive;
			}
			return false;
		}
	}

	public event EventHandler<RunProgressEventArgs> Progress;

	public event EventHandler<RunFinishedEventArgs> Finished;

	public ModelRunner(AxisPool axes, Pci1203Master master)
	{
		if (axes == null)
		{
			throw new ArgumentNullException("axes");
		}
		if (master == null)
		{
			throw new ArgumentNullException("master");
		}
		_axes = axes;
		_master = master;
		StepTimeoutMs = 120000;
		PollIntervalMs = 20;
	}

	public List<string> CheckReady(MotionModel model)
	{
		List<string> list = model.Validate();
		list.AddRange(CheckAxes(model.UsedSlaveIds()));
		return list;
	}

	private List<string> CheckAxes(List<int> slaveIds)
	{
		List<string> list = new List<string>();
		foreach (int slaveId in slaveIds)
		{
			ServoAxis servoAxis = _axes.FindBySlaveId(slaveId);
			if (servoAxis == null)
			{
				list.Add($"The axis for slave {slaveId} is not open - open it on SETTING tab 2");
				continue;
			}
			try
			{
				if (!servoAxis.IsServoOn)
				{
					list.Add($"The axis for slave {slaveId} is not Servo ON");
				}
			}
			catch (MotionException ex)
			{
				list.Add($"Cannot read the state of the axis for slave {slaveId}: {ex.Message}");
			}
		}
		return list;
	}

	public void Start(MotionModel model, string triggerValue)
	{
		if (model == null)
		{
			throw new ArgumentNullException("model");
		}
		if (IsRunning)
		{
			throw new InvalidOperationException("The previous run has not finished yet");
		}
		List<string> list = CheckReady(model);
		if (list.Count > 0)
		{
			throw new InvalidOperationException("Cannot run:\n  " + string.Join("\n  ", list.ToArray()));
		}
		MotionModel snapshot = model.Clone();
		_stopRequested = false;
		_thread = new Thread(() =>
		{
			RunLoop(snapshot, triggerValue);
		});
		_thread.IsBackground = true;
		_thread.Name = "ModelRunner";
		_thread.Start();
	}

	public List<string> CheckStepReady(ModelStep step)
	{
		List<string> list = new List<string>();
		if (step == null || step.Moves.Count == 0)
		{
			list.Add("The selected step has no moves");
			return list;
		}
		List<int> list2 = new List<int>();
		foreach (AxisMove move in step.Moves)
		{
			if (!list2.Contains(move.SlaveId))
			{
				list2.Add(move.SlaveId);
			}
			if (move.Vel <= 0.0 || move.Acc <= 0.0 || move.Dec <= 0.0)
			{
				list.Add($"Slave {move.SlaveId}: vel, acc and dec must be greater than 0");
			}
		}
		list.AddRange(CheckAxes(list2));
		return list;
	}

	public void StartStep(ModelStep step)
	{
		if (IsRunning)
		{
			throw new InvalidOperationException("The previous run has not finished yet");
		}
		List<string> list = CheckStepReady(step);
		if (list.Count > 0)
		{
			throw new InvalidOperationException("Cannot run this step:\n  " + string.Join("\n  ", list.ToArray()));
		}
		ModelStep snapshot = step.Clone();
		_stopRequested = false;
		_thread = new Thread(() =>
		{
			RunSingleStep(snapshot);
		});
		_thread.IsBackground = true;
		_thread.Name = "ModelRunner.Step";
		_thread.Start();
	}

	public void StartHomeAll()
	{
		if (IsRunning)
		{
			throw new InvalidOperationException("The previous run has not finished yet");
		}
		List<int> ids = _axes.KnownSlaveIds();
		if (ids.Count == 0)
		{
			throw new InvalidOperationException("No axis is open — nothing to home");
		}
		List<string> list = CheckAxes(ids);
		if (list.Count > 0)
		{
			throw new InvalidOperationException("Cannot home:\n  " + string.Join("\n  ", list.ToArray()));
		}
		_stopRequested = false;
		_thread = new Thread(() =>
		{
			RunHomeAll(ids);
		});
		_thread.IsBackground = true;
		_thread.Name = "ModelRunner.Home";
		_thread.Start();
	}

	private void RunHomeAll(List<int> ids)
	{
		RunOutcome runOutcome = RunOutcome.Completed;
		string message = "Homing finished";
		try
		{
			Report(1, 1, 0, 0, $"Homing {ids.Count} axis/axes");
			if (!HomeAll(ids, ref message))
			{
				runOutcome = (_stopRequested ? RunOutcome.Stopped : RunOutcome.Faulted);
			}
		}
		catch (Exception ex)
		{
			runOutcome = RunOutcome.Faulted;
			message = "Homing failed: " + ex.Message;
		}
		finally
		{
			if (runOutcome != RunOutcome.Completed)
			{
				StopAllQuietly();
			}
			Finished?.Invoke(this, new RunFinishedEventArgs
			{
				Outcome = runOutcome,
				Message = message,
				TriggerValue = null
			});
		}
	}

	private void RunSingleStep(ModelStep step)
	{
		RunOutcome runOutcome = RunOutcome.Completed;
		string message = "Step finished";
		try
		{
			Report(1, 1, 1, 1, string.IsNullOrEmpty(step.Name) ? "Go to step" : ("Go to: " + step.Name));
			if (!RunStep(step, ref message))
			{
				runOutcome = (_stopRequested ? RunOutcome.Stopped : RunOutcome.Faulted);
			}
		}
		catch (Exception ex)
		{
			runOutcome = RunOutcome.Faulted;
			message = "Run failed: " + ex.Message;
		}
		finally
		{
			if (runOutcome != RunOutcome.Completed)
			{
				StopAllQuietly();
			}
			Finished?.Invoke(this, new RunFinishedEventArgs
			{
				Outcome = runOutcome,
				Message = message,
				TriggerValue = null
			});
		}
	}

	public void RequestStop()
	{
		_stopRequested = true;
	}

	private void RunLoop(MotionModel model, string triggerValue)
	{
		RunOutcome runOutcome = RunOutcome.Completed;
		string message = "All loops completed";
		try
		{
			List<int> slaveIds = model.UsedSlaveIds();
			if (model.HomeBeforeStart)
			{
				Report(0, model.LoopCount, 0, model.Steps.Count, "Homing every axis before start");
				if (!HomeAll(slaveIds, ref message))
				{
					runOutcome = (_stopRequested ? RunOutcome.Stopped : RunOutcome.Faulted);
					return;
				}
			}
			for (int i = 1; i <= model.LoopCount; i++)
			{
				for (int j = 0; j < model.Steps.Count; j++)
				{
					if (_stopRequested)
					{
						runOutcome = RunOutcome.Stopped;
						message = $"Stopped on request at loop {i} step {j + 1}";
						return;
					}
					ModelStep modelStep = model.Steps[j];
					Report(i, model.LoopCount, j + 1, model.Steps.Count, string.IsNullOrEmpty(modelStep.Name) ? ("Step " + (j + 1)) : modelStep.Name);
					if (!RunStep(modelStep, ref message))
					{
						runOutcome = (_stopRequested ? RunOutcome.Stopped : RunOutcome.Faulted);
						return;
					}
					if (modelStep.DwellMs > 0 && !SleepInterruptible(modelStep.DwellMs))
					{
						runOutcome = RunOutcome.Stopped;
						message = "Stopped on request during dwell";
						return;
					}
				}
			}
		}
		catch (Exception ex)
		{
			runOutcome = RunOutcome.Faulted;
			message = "Run failed: " + ex.Message;
		}
		finally
		{
			if (runOutcome != RunOutcome.Completed)
			{
				StopAllQuietly();
			}
			Finished?.Invoke(this, new RunFinishedEventArgs
			{
				Outcome = runOutcome,
				Message = message,
				TriggerValue = triggerValue
			});
		}
	}

	private bool RunStep(ModelStep step, ref string message)
	{
		List<ServoAxis> list = new List<ServoAxis>();
		foreach (AxisMove move in step.Moves)
		{
			ServoAxis servoAxis = _axes.FindBySlaveId(move.SlaveId);
			if (servoAxis == null)
			{
				message = $"Cannot find the axis for slave {move.SlaveId} during the run";
				return false;
			}
			try
			{
				servoAxis.ApplySpeedProfile(new SpeedProfile
				{
					VelLow = move.Vel / 10.0,
					VelHigh = move.Vel,
					Acc = move.Acc,
					Dec = move.Dec,
					Jerk = 0.0
				});
				if (move.Mode == MoveMode.Absolute)
				{
					servoAxis.MoveAbsolute(move.Target);
				}
				else
				{
					servoAxis.MoveRelative(move.Target);
				}
				list.Add(servoAxis);
			}
			catch (MotionException ex)
			{
				message = $"Move command for slave {move.SlaveId} failed: {ex.Message}";
				StopAllQuietly();
				return false;
			}
		}
		return WaitForAll(list, ref message);
	}

	private bool WaitForAll(List<ServoAxis> moving, ref string message)
	{
		int num = 0;
		do
		{
			if (_stopRequested)
			{
				StopAllQuietly();
				message = "Stopped on request while moving";
				return false;
			}
			bool flag = true;
			foreach (ServoAxis item in moving)
			{
				AxisState state;
				try
				{
					state = item.State;
				}
				catch (MotionException ex)
				{
					message = "Cannot read axis state while moving: " + ex.Message;
					StopAllQuietly();
					return false;
				}
				switch (state)
				{
				case AxisState.STA_AX_ERROR_STOP:
					message = $"Axis {item.OpenedAs} went to ERROR_STOP - check limits, drive faults and the commanded distance";
					StopAllQuietly();
					return false;
				default:
					flag = false;
					break;
				case AxisState.STA_AX_READY:
					break;
				}
			}
			if (flag)
			{
				return true;
			}
			Thread.Sleep(PollIntervalMs);
			num += PollIntervalMs;
		}
		while (num < StepTimeoutMs);
		message = string.Format(CultureInfo.InvariantCulture, "The step has taken more than {0} s without finishing - stopping", StepTimeoutMs / 1000);
		StopAllQuietly();
		return false;
	}

	private bool HomeAll(List<int> slaveIds, ref string message)
	{
		foreach (int slaveId in slaveIds)
		{
			if (_stopRequested)
			{
				message = "Stopped on request during Home";
				return false;
			}
			ServoAxis servoAxis = _axes.FindBySlaveId(slaveId);
			if (servoAxis == null)
			{
				message = $"Cannot find the axis for slave {slaveId} to Home";
				return false;
			}
			try
			{
				int cia402Method = ReadHomingMethod(slaveId);
				servoAxis.StartHome(ServoAxis.Cia402HomeModeFor(cia402Method), HomeDir.NegDir);
			}
			catch (MotionException ex)
			{
				message = $"Home command for slave {slaveId} failed: {ex.Message}";
				return false;
			}
			List<ServoAxis> moving = new List<ServoAxis> { servoAxis };
			if (!WaitForAll(moving, ref message))
			{
				return false;
			}
		}
		return true;
	}

	private int ReadHomingMethod(int slaveId)
	{
		try
		{
			int num = Convert.ToInt32(_master.ReadSdo(Ring, (ushort)slaveId, 24728, 0, CoeType.I8), CultureInfo.InvariantCulture);
			return (num >= 1 && num <= 37) ? num : 35;
		}
		catch (Exception)
		{
			return 35;
		}
	}

	private bool SleepInterruptible(int ms)
	{
		int num;
		for (int i = 0; i < ms; i += num)
		{
			if (_stopRequested)
			{
				return false;
			}
			num = Math.Min(PollIntervalMs, ms - i);
			Thread.Sleep(num);
		}
		return true;
	}

	private void StopAllQuietly()
	{
		foreach (ServoAxis openAxis in _axes.OpenAxes)
		{
			try
			{
				if (openAxis.IsOpen)
				{
					openAxis.StopDecelerate();
				}
			}
			catch (Exception)
			{
			}
		}
	}

	private void Report(int loop, int totalLoops, int stepIndex, int totalSteps, string message)
	{
		Progress?.Invoke(this, new RunProgressEventArgs
		{
			Loop = loop,
			TotalLoops = totalLoops,
			StepIndex = stepIndex,
			TotalSteps = totalSteps,
			Message = message
		});
	}
}
