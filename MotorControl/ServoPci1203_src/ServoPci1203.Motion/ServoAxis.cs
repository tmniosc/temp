using System;
using System.Collections.Generic;
using Advantech.Motion;

namespace ServoPci1203.Motion;

public sealed class ServoAxis : IDisposable
{
	private IntPtr _ax = IntPtr.Zero;

	private static readonly PropertyID[] HardwareLimitEnables = new PropertyID[3]
	{
		PropertyID.CFG_AxElEnable,
		PropertyID.CFG_AxMelEnable,
		PropertyID.CFG_AxPelEnable
	};

	public IntPtr Handle => _ax;

	public bool IsOpen => _ax != IntPtr.Zero;

	public string OpenedAs { get; private set; }

	public int PhysicalAxis { get; private set; }

	public int OpenedSlaveId { get; private set; }

	public int ResolvedSlaveId { get; set; }

	public uint Ppu
	{
		get
		{
			return GetU32(PropertyID.CFG_AxPPU, "CFG_AxPPU");
		}
		set
		{
			SetU32(PropertyID.CFG_AxPPU, value, "CFG_AxPPU");
		}
	}

	public uint PpuDenominator
	{
		get
		{
			return GetU32(PropertyID.CFG_AxPPUDenominator, "CFG_AxPPUDenominator");
		}
		set
		{
			SetU32(PropertyID.CFG_AxPPUDenominator, value, "CFG_AxPPUDenominator");
		}
	}

	public AxisState State
	{
		get
		{
			EnsureOpen();
			ushort State = 0;
			Api.Check(Advantech.Motion.Motion.mAcm_AxGetState(_ax, ref State), "mAcm_AxGetState");
			return (AxisState)State;
		}
	}

	public double CommandPosition
	{
		get
		{
			EnsureOpen();
			double Position = 0.0;
			Api.Check(Advantech.Motion.Motion.mAcm_AxGetCmdPosition(_ax, ref Position), "mAcm_AxGetCmdPosition");
			return Position;
		}
	}

	public double ActualPosition
	{
		get
		{
			EnsureOpen();
			double Position = 0.0;
			Api.Check(Advantech.Motion.Motion.mAcm_AxGetActualPosition(_ax, ref Position), "mAcm_AxGetActualPosition");
			return Position;
		}
	}

	public double CommandVelocity
	{
		get
		{
			EnsureOpen();
			double Velocity = 0.0;
			Api.Check(Advantech.Motion.Motion.mAcm_AxGetCmdVelocity(_ax, ref Velocity), "mAcm_AxGetCmdVelocity");
			return Velocity;
		}
	}

	public uint MotionIo
	{
		get
		{
			EnsureOpen();
			uint Status = 0u;
			Api.Check(Advantech.Motion.Motion.mAcm_AxGetMotionIO(_ax, ref Status), "mAcm_AxGetMotionIO");
			return Status;
		}
	}

	public bool IsServoOn => (MotionIo & 0x4000) != 0;

	public ushort StatusWord => (ushort)GetU32(PropertyID.PAR_AxStatusWord, "PAR_AxStatusWord");

	public ushort ControlWord => (ushort)GetU32(PropertyID.PAR_AxControlWord, "PAR_AxControlWord");

	public int OperationMode
	{
		get
		{
			return (int)GetU32(PropertyID.PAR_AxOperationMode, "PAR_AxOperationMode");
		}
		set
		{
			SetU32(PropertyID.PAR_AxOperationMode, (uint)value, "PAR_AxOperationMode");
		}
	}

	public uint AxisErrorCode => GetU32(PropertyID.PAR_AxErrorCode, "PAR_AxErrorCode");

	public ServoAxis()
	{
		PhysicalAxis = -1;
		OpenedSlaveId = -1;
		ResolvedSlaveId = -1;
	}

	public void OpenByPhysicalAxis(IntPtr deviceHandle, ushort physicalAxis)
	{
		Close();
		IntPtr AxisHandle = IntPtr.Zero;
		Api.Check(Advantech.Motion.Motion.mAcm_AxOpen(deviceHandle, physicalAxis, ref AxisHandle), "mAcm_AxOpen");
		_ax = AxisHandle;
		OpenedAs = "Axis #" + physicalAxis;
		PhysicalAxis = physicalAxis;
		OpenedSlaveId = -1;
		ResolvedSlaveId = -1;
	}

	public void OpenBySlaveId(IntPtr deviceHandle, ushort slaveId, byte subId)
	{
		Close();
		IntPtr AxisHandle = IntPtr.Zero;
		Api.Check(Advantech.Motion.Motion.mAcm_AxOpenbyID(deviceHandle, slaveId, subId, ref AxisHandle), "mAcm_AxOpenbyID");
		_ax = AxisHandle;
		OpenedAs = $"SlaveID {slaveId} (sub {subId})";
		PhysicalAxis = -1;
		OpenedSlaveId = slaveId;
		ResolvedSlaveId = slaveId;
	}

	public void Close()
	{
		if (IsOpen)
		{
			IntPtr AxisHandle = _ax;
			_ax = IntPtr.Zero;
			OpenedAs = null;
			ResolvedSlaveId = -1;
			Api.Check(Advantech.Motion.Motion.mAcm_AxClose(ref AxisHandle), "mAcm_AxClose");
		}
	}

	public void SetServoOn(bool on)
	{
		EnsureOpen();
		Api.Check(Advantech.Motion.Motion.mAcm_AxSetSvOn(_ax, on ? 1u : 0u), on ? "mAcm_AxSetSvOn(ON)" : "mAcm_AxSetSvOn(OFF)");
	}

	public void ResetError()
	{
		EnsureOpen();
		Api.Check(Advantech.Motion.Motion.mAcm_AxResetError(_ax), "mAcm_AxResetError");
	}

	public void ApplySpeedProfile(SpeedProfile p)
	{
		EnsureOpen();
		SetF64(PropertyID.PAR_Ax_ID, p.VelLow, "PAR_AxVelLow");
		SetF64(PropertyID.PAR_AxVelHigh, p.VelHigh, "PAR_AxVelHigh");
		SetF64(PropertyID.PAR_AxAcc, p.Acc, "PAR_AxAcc");
		SetF64(PropertyID.PAR_AxDec, p.Dec, "PAR_AxDec");
		SetF64(PropertyID.PAR_AxJerk, p.Jerk, "PAR_AxJerk");
	}

	public SpeedProfile ReadSpeedProfile()
	{
		EnsureOpen();
		return new SpeedProfile
		{
			VelLow = GetF64(PropertyID.PAR_Ax_ID, "PAR_AxVelLow"),
			VelHigh = GetF64(PropertyID.PAR_AxVelHigh, "PAR_AxVelHigh"),
			Acc = GetF64(PropertyID.PAR_AxAcc, "PAR_AxAcc"),
			Dec = GetF64(PropertyID.PAR_AxDec, "PAR_AxDec"),
			Jerk = GetF64(PropertyID.PAR_AxJerk, "PAR_AxJerk")
		};
	}

	public void MoveAbsolute(double position)
	{
		EnsureOpen();
		Api.Check(Advantech.Motion.Motion.mAcm_AxMoveAbs(_ax, position), "mAcm_AxMoveAbs");
	}

	public void MoveRelative(double distance)
	{
		EnsureOpen();
		Api.Check(Advantech.Motion.Motion.mAcm_AxMoveRel(_ax, distance), "mAcm_AxMoveRel");
	}

	public void MoveVelocity(bool positiveDirection)
	{
		EnsureOpen();
		ushort direction = ((!positiveDirection) ? ((ushort)1) : ((ushort)0));
		Api.Check(Advantech.Motion.Motion.mAcm_AxMoveVel(_ax, direction), "mAcm_AxMoveVel");
	}

	public void StopDecelerate()
	{
		EnsureOpen();
		Api.Check(Advantech.Motion.Motion.mAcm_AxStopDec(_ax), "mAcm_AxStopDec");
	}

	public void StopEmergency()
	{
		EnsureOpen();
		Api.Check(Advantech.Motion.Motion.mAcm_AxStopEmg(_ax), "mAcm_AxStopEmg");
	}

	public void SetCommandPosition(double position)
	{
		EnsureOpen();
		Api.Check(Advantech.Motion.Motion.mAcm_AxSetCmdPosition(_ax, position), "mAcm_AxSetCmdPosition");
	}

	public void SetActualPosition(double position)
	{
		EnsureOpen();
		Api.Check(Advantech.Motion.Motion.mAcm_AxSetActualPosition(_ax, position), "mAcm_AxSetActualPosition");
	}

	public void ApplyCia402HomingParameters(int cia402Method, double velHigh, double velLow, double acc, int offset)
	{
		EnsureOpen();
		SetU32(PropertyID.PAR_AxCiA402HomeMode, (uint)cia402Method, "PAR_AxCiA402HomeMode");
		SetF64(PropertyID.PAR_AxCiA402HomeVelHigh, velHigh, "PAR_AxCiA402HomeVelHigh");
		SetF64(PropertyID.PAR_AxCiA402HomeVelLow, velLow, "PAR_AxCiA402HomeVelLow");
		SetF64(PropertyID.PAR_AxCiA402HomeAcc, acc, "PAR_AxCiA402HomeAcc");
		SetI32(PropertyID.PAR_AxCiA402HomeOffset, offset, "PAR_AxCiA402HomeOffset");
	}

	public void StartHome(uint homeMode, HomeDir direction)
	{
		EnsureOpen();
		Api.Check(Advantech.Motion.Motion.mAcm_AxMoveHome(_ax, homeMode, (uint)direction), "mAcm_AxMoveHome");
	}

	public List<KeyValuePair<PropertyID, uint>> SuspendHardwareLimits(Action<string> log)
	{
		EnsureOpen();
		List<KeyValuePair<PropertyID, uint>> list = new List<KeyValuePair<PropertyID, uint>>();
		PropertyID[] hardwareLimitEnables = HardwareLimitEnables;
		foreach (PropertyID propertyID in hardwareLimitEnables)
		{
			uint Value = 0u;
			uint num = Advantech.Motion.Motion.mAcm_GetU32Property(_ax, (uint)propertyID, ref Value);
			if (!Api.Try(num))
			{
				log($"  {propertyID}: not readable (0x{num:X8}) — skipped");
				continue;
			}
			if (Value == 0)
			{
				log($"  {propertyID}: already 0");
				continue;
			}
			num = Advantech.Motion.Motion.mAcm_SetU32Property(_ax, (uint)propertyID, 0u);
			if (Api.Try(num))
			{
				list.Add(new KeyValuePair<PropertyID, uint>(propertyID, Value));
				log($"  {propertyID}: {Value} → 0 (suspended)");
			}
			else
			{
				log($"  {propertyID}: = {Value}, cannot write (0x{num:X8})");
			}
		}
		return list;
	}

	public void RestoreHardwareLimits(List<KeyValuePair<PropertyID, uint>> changed, Action<string> log)
	{
		if (changed == null || !IsOpen)
		{
			return;
		}
		foreach (KeyValuePair<PropertyID, uint> item in changed)
		{
			uint num = Advantech.Motion.Motion.mAcm_SetU32Property(_ax, (uint)item.Key, item.Value);
			log(Api.Try(num) ? $"  {item.Key} restored to {item.Value}" : $"  {item.Key}: FAILED to restore to {item.Value} (0x{num:X8})");
		}
	}

	public static uint Cia402HomeModeFor(int cia402Method)
	{
		if (cia402Method < 1 || cia402Method > 37)
		{
			throw new ArgumentOutOfRangeException("cia402Method", "CiA402 homing method must be 1..37");
		}
		return (uint)(101 + (cia402Method - 1));
	}

	private void EnsureOpen()
	{
		if (!IsOpen)
		{
			throw new InvalidOperationException("Axis is not open — press Open Axis first");
		}
	}

	private double GetF64(PropertyID id, string name)
	{
		EnsureOpen();
		double Value = 0.0;
		Api.Check(Advantech.Motion.Motion.mAcm_GetF64Property(_ax, (uint)id, ref Value), "GetF64Property(" + name + ")");
		return Value;
	}

	private void SetF64(PropertyID id, double value, string name)
	{
		EnsureOpen();
		Api.Check(Advantech.Motion.Motion.mAcm_SetF64Property(_ax, (uint)id, value), "SetF64Property(" + name + ")");
	}

	private uint GetU32(PropertyID id, string name)
	{
		EnsureOpen();
		uint Value = 0u;
		Api.Check(Advantech.Motion.Motion.mAcm_GetU32Property(_ax, (uint)id, ref Value), "GetU32Property(" + name + ")");
		return Value;
	}

	private void SetU32(PropertyID id, uint value, string name)
	{
		EnsureOpen();
		Api.Check(Advantech.Motion.Motion.mAcm_SetU32Property(_ax, (uint)id, value), "SetU32Property(" + name + ")");
	}

	private void SetI32(PropertyID id, int value, string name)
	{
		EnsureOpen();
		Api.Check(Advantech.Motion.Motion.mAcm_SetI32Property(_ax, (uint)id, value), "SetI32Property(" + name + ")");
	}

	public void Dispose()
	{
		try
		{
			Close();
		}
		catch (MotionException)
		{
		}
	}
}
