using Advantech.Motion;
using Adv = Advantech.Motion.Motion;

namespace FilmVision.Motion;

/// <summary>The speed profile of an axis, in its user units (mm once calibrated).</summary>
public struct SpeedProfile
{
    public double VelLow;
    public double VelHigh;
    public double Acc;
    public double Dec;
    public double Jerk;
}

/// <summary>
/// One servo axis of the card, opened by its EtherCAT slave ID (or by its axis number). Positions, speeds and
/// accelerations are in user units: PPU pulses make one unit (1 motor revolution at 8388608, 1 mm once calibrated).
/// </summary>
public sealed class ServoAxis : IDisposable
{
    private static readonly PropertyID[] HardwareLimitEnables =
    {
        PropertyID.CFG_AxElEnable,
        PropertyID.CFG_AxMelEnable,
        PropertyID.CFG_AxPelEnable
    };

    private IntPtr _ax = IntPtr.Zero;

    public IntPtr Handle => _ax;
    public bool IsOpen => _ax != IntPtr.Zero;
    /// <summary>"SlaveID 1 (sub 0)" or "Axis #0": also the key of the axis' line in axis-units.txt.</summary>
    public string OpenedAs { get; private set; } = "";
    public int PhysicalAxis { get; private set; } = -1;
    public int OpenedSlaveId { get; private set; } = -1;
    /// <summary>The slave this axis drives, for SDO access; found out when the axis was opened by its number.</summary>
    public int ResolvedSlaveId { get; set; } = -1;

    public uint Ppu
    {
        get => GetU32(PropertyID.CFG_AxPPU, "CFG_AxPPU");
        set => SetU32(PropertyID.CFG_AxPPU, value, "CFG_AxPPU");
    }

    public uint PpuDenominator
    {
        get => GetU32(PropertyID.CFG_AxPPUDenominator, "CFG_AxPPUDenominator");
        set => SetU32(PropertyID.CFG_AxPPUDenominator, value, "CFG_AxPPUDenominator");
    }

    public AxisState State
    {
        get
        {
            EnsureOpen();
            ushort state = 0;
            MotionException.Check(Adv.mAcm_AxGetState(_ax, ref state), "mAcm_AxGetState");
            return (AxisState)state;
        }
    }

    public double CommandPosition
    {
        get
        {
            EnsureOpen();
            double position = 0;
            MotionException.Check(Adv.mAcm_AxGetCmdPosition(_ax, ref position), "mAcm_AxGetCmdPosition");
            return position;
        }
    }

    public double ActualPosition
    {
        get
        {
            EnsureOpen();
            double position = 0;
            MotionException.Check(Adv.mAcm_AxGetActualPosition(_ax, ref position), "mAcm_AxGetActualPosition");
            return position;
        }
    }

    public double CommandVelocity
    {
        get
        {
            EnsureOpen();
            double velocity = 0;
            MotionException.Check(Adv.mAcm_AxGetCmdVelocity(_ax, ref velocity), "mAcm_AxGetCmdVelocity");
            return velocity;
        }
    }

    /// <summary>The Ax_Motion_IO bits the drive reports over EtherCAT: RDY, ALM, limits, ORG, INP, SVON...</summary>
    public uint MotionIo
    {
        get
        {
            EnsureOpen();
            uint status = 0;
            MotionException.Check(Adv.mAcm_AxGetMotionIO(_ax, ref status), "mAcm_AxGetMotionIO");
            return status;
        }
    }

    public bool IsServoOn => (MotionIo & (uint)Ax_Motion_IO.AX_MOTION_IO_SVON) != 0;
    public ushort StatusWord => (ushort)GetU32(PropertyID.PAR_AxStatusWord, "PAR_AxStatusWord");
    public ushort ControlWord => (ushort)GetU32(PropertyID.PAR_AxControlWord, "PAR_AxControlWord");
    public int OperationMode => (int)GetU32(PropertyID.PAR_AxOperationMode, "PAR_AxOperationMode");
    public uint AxisErrorCode => GetU32(PropertyID.PAR_AxErrorCode, "PAR_AxErrorCode");

    public void OpenByPhysicalAxis(IntPtr device, ushort physicalAxis)
    {
        Close();
        IntPtr handle = IntPtr.Zero;
        MotionException.Check(Adv.mAcm_AxOpen(device, physicalAxis, ref handle), "mAcm_AxOpen");
        _ax = handle;
        OpenedAs = "Axis #" + physicalAxis;
        PhysicalAxis = physicalAxis;
        OpenedSlaveId = -1;
        ResolvedSlaveId = -1;
    }

    public void OpenBySlaveId(IntPtr device, ushort slaveId, byte subId)
    {
        Close();
        IntPtr handle = IntPtr.Zero;
        MotionException.Check(Adv.mAcm_AxOpenbyID(device, slaveId, subId, ref handle), "mAcm_AxOpenbyID");
        _ax = handle;
        OpenedAs = $"SlaveID {slaveId} (sub {subId})";
        PhysicalAxis = -1;
        OpenedSlaveId = slaveId;
        ResolvedSlaveId = slaveId;
    }

    public void Close()
    {
        if (!IsOpen) return;
        IntPtr handle = _ax;
        _ax = IntPtr.Zero;
        OpenedAs = "";
        ResolvedSlaveId = -1;
        MotionException.Check(Adv.mAcm_AxClose(ref handle), "mAcm_AxClose");
    }

    public void SetServoOn(bool on)
    {
        EnsureOpen();
        MotionException.Check(Adv.mAcm_AxSetSvOn(_ax, on ? 1u : 0u), on ? "mAcm_AxSetSvOn(ON)" : "mAcm_AxSetSvOn(OFF)");
    }

    public void ResetError()
    {
        EnsureOpen();
        MotionException.Check(Adv.mAcm_AxResetError(_ax), "mAcm_AxResetError");
    }

    public void ApplySpeedProfile(SpeedProfile p)
    {
        SetF64(PropertyID.PAR_AxVelLow, p.VelLow, "PAR_AxVelLow");
        SetF64(PropertyID.PAR_AxVelHigh, p.VelHigh, "PAR_AxVelHigh");
        SetF64(PropertyID.PAR_AxAcc, p.Acc, "PAR_AxAcc");
        SetF64(PropertyID.PAR_AxDec, p.Dec, "PAR_AxDec");
        SetF64(PropertyID.PAR_AxJerk, p.Jerk, "PAR_AxJerk");
    }

    public SpeedProfile ReadSpeedProfile() => new()
    {
        VelLow = GetF64(PropertyID.PAR_AxVelLow, "PAR_AxVelLow"),
        VelHigh = GetF64(PropertyID.PAR_AxVelHigh, "PAR_AxVelHigh"),
        Acc = GetF64(PropertyID.PAR_AxAcc, "PAR_AxAcc"),
        Dec = GetF64(PropertyID.PAR_AxDec, "PAR_AxDec"),
        Jerk = GetF64(PropertyID.PAR_AxJerk, "PAR_AxJerk")
    };

    public void MoveAbsolute(double position)
    {
        EnsureOpen();
        MotionException.Check(Adv.mAcm_AxMoveAbs(_ax, position), "mAcm_AxMoveAbs");
    }

    public void MoveRelative(double distance)
    {
        EnsureOpen();
        MotionException.Check(Adv.mAcm_AxMoveRel(_ax, distance), "mAcm_AxMoveRel");
    }

    /// <summary>Runs at Vel high until stopped: the continuous jog.</summary>
    public void MoveVelocity(bool positive)
    {
        EnsureOpen();
        MotionException.Check(Adv.mAcm_AxMoveVel(_ax, positive ? (ushort)0 : (ushort)1), "mAcm_AxMoveVel");
    }

    public void StopDecelerate()
    {
        EnsureOpen();
        MotionException.Check(Adv.mAcm_AxStopDec(_ax), "mAcm_AxStopDec");
    }

    public void StopEmergency()
    {
        EnsureOpen();
        MotionException.Check(Adv.mAcm_AxStopEmg(_ax), "mAcm_AxStopEmg");
    }

    public void SetCommandPosition(double position)
    {
        EnsureOpen();
        MotionException.Check(Adv.mAcm_AxSetCmdPosition(_ax, position), "mAcm_AxSetCmdPosition");
    }

    public void SetActualPosition(double position)
    {
        EnsureOpen();
        MotionException.Check(Adv.mAcm_AxSetActualPosition(_ax, position), "mAcm_AxSetActualPosition");
    }

    /// <summary>The homing parameters through the card; throws <see cref="MotionException.PropertyNotSupported"/> on cards without them.</summary>
    public void ApplyCia402HomingParameters(int method, double velHigh, double velLow, double acc, int offset)
    {
        SetU32(PropertyID.PAR_AxCiA402HomeMode, (uint)method, "PAR_AxCiA402HomeMode");
        SetF64(PropertyID.PAR_AxCiA402HomeVelHigh, velHigh, "PAR_AxCiA402HomeVelHigh");
        SetF64(PropertyID.PAR_AxCiA402HomeVelLow, velLow, "PAR_AxCiA402HomeVelLow");
        SetF64(PropertyID.PAR_AxCiA402HomeAcc, acc, "PAR_AxCiA402HomeAcc");
        EnsureOpen();
        MotionException.Check(Adv.mAcm_SetI32Property(_ax, (uint)PropertyID.PAR_AxCiA402HomeOffset, offset), "SetI32Property(PAR_AxCiA402HomeOffset)");
    }

    public void StartHome(uint homeMode, HomeDir direction)
    {
        EnsureOpen();
        MotionException.Check(Adv.mAcm_AxMoveHome(_ax, homeMode, (uint)direction), "mAcm_AxMoveHome");
    }

    /// <summary>The API's home mode for a CiA 402 homing method 1..37.</summary>
    public static uint Cia402HomeModeFor(int method)
    {
        if (method < 1 || method > 37) throw new ArgumentOutOfRangeException(nameof(method), "CiA402 homing method must be 1..37");
        return (uint)(101 + method - 1);
    }

    /// <summary>
    /// Switches off the card's own stop at the hardware limits, for a homing that has to touch a limit and turn back
    /// (the drive handles the limits itself meanwhile). Returns what was switched off, for <see cref="RestoreHardwareLimits"/>.
    /// </summary>
    public List<KeyValuePair<PropertyID, uint>> SuspendHardwareLimits(Action<string> log)
    {
        EnsureOpen();
        var changed = new List<KeyValuePair<PropertyID, uint>>();
        foreach (PropertyID id in HardwareLimitEnables)
        {
            uint value = 0;
            uint result = Adv.mAcm_GetU32Property(_ax, (uint)id, ref value);
            if (result != 0)
            {
                log($"  {id}: not readable (0x{result:X8}) - skipped");
                continue;
            }
            if (value == 0)
            {
                log($"  {id}: already 0");
                continue;
            }
            result = Adv.mAcm_SetU32Property(_ax, (uint)id, 0);
            if (result == 0)
            {
                changed.Add(new KeyValuePair<PropertyID, uint>(id, value));
                log($"  {id}: {value} -> 0 (suspended)");
            }
            else
            {
                log($"  {id}: = {value}, cannot write (0x{result:X8})");
            }
        }
        return changed;
    }

    public void RestoreHardwareLimits(List<KeyValuePair<PropertyID, uint>> changed, Action<string> log)
    {
        if (!IsOpen) return;
        foreach (KeyValuePair<PropertyID, uint> item in changed)
        {
            uint result = Adv.mAcm_SetU32Property(_ax, (uint)item.Key, item.Value);
            log(result == 0 ? $"  {item.Key} restored to {item.Value}" : $"  {item.Key}: FAILED to restore to {item.Value} (0x{result:X8})");
        }
    }

    private void EnsureOpen()
    {
        if (!IsOpen) throw new InvalidOperationException("The axis is not open - press Open Axis first");
    }

    private double GetF64(PropertyID id, string name)
    {
        EnsureOpen();
        double value = 0;
        MotionException.Check(Adv.mAcm_GetF64Property(_ax, (uint)id, ref value), $"GetF64Property({name})");
        return value;
    }

    private void SetF64(PropertyID id, double value, string name)
    {
        EnsureOpen();
        MotionException.Check(Adv.mAcm_SetF64Property(_ax, (uint)id, value), $"SetF64Property({name})");
    }

    private uint GetU32(PropertyID id, string name)
    {
        EnsureOpen();
        uint value = 0;
        MotionException.Check(Adv.mAcm_GetU32Property(_ax, (uint)id, ref value), $"GetU32Property({name})");
        return value;
    }

    private void SetU32(PropertyID id, uint value, string name)
    {
        EnsureOpen();
        MotionException.Check(Adv.mAcm_SetU32Property(_ax, (uint)id, value), $"SetU32Property({name})");
    }

    public void Dispose()
    {
        try { Close(); }
        catch (MotionException) { }
    }
}
