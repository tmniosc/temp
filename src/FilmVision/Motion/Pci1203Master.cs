using System.Globalization;
using Advantech.Motion;
using Adv = Advantech.Motion.Motion;

namespace FilmVision.Motion;

/// <summary>A motion card Common Motion lists (the PCI-1203 on the machine).</summary>
public readonly record struct DeviceEntry(uint DeviceNumber, string DeviceName, short SubDeviceCount)
{
    public override string ToString() => $"{DeviceName}  (DevNum 0x{DeviceNumber:X8})";
}

/// <summary>One EtherCAT slave (one drive) found on a ring.</summary>
public sealed class SlaveEntry
{
    public ushort Ring { get; init; }
    public ushort SlaveId { get; init; }
    public uint Position { get; set; }
    public uint VendorId { get; set; }
    public uint ProductId { get; set; }
    public uint RevisionNo { get; set; }
    public uint SerialNo { get; set; }
    public string Name { get; set; } = "";
    public EtherCATSlaveStates State { get; set; }
    /// <summary>Why the info or the state could not be read; null when both were.</summary>
    public string? StateError { get; set; }
}

/// <summary>
/// The Advantech PCI-1203 EtherCAT master card: open / close, the ring, its slaves, and SDO / PDO access to
/// the drives. One instance, owned by <see cref="ServoSystem"/>.
/// </summary>
public sealed class Pci1203Master : IDisposable
{
    private IntPtr _dev = IntPtr.Zero;

    public IntPtr Handle => _dev;
    public bool IsOpen => _dev != IntPtr.Zero;
    public uint DeviceNumber { get; private set; }
    public string DeviceName { get; private set; } = "";

    public uint AxesCount
    {
        get
        {
            EnsureOpen();
            uint value = 0;
            MotionException.Check(Adv.mAcm_GetU32Property(_dev, (uint)PropertyID.FT_DevAxesCount, ref value), "GetU32Property(FT_DevAxesCount)");
            return value;
        }
    }

    public static List<DeviceEntry> ListDevices()
    {
        var devices = new DEV_LIST[100];
        uint count = 0;
        MotionException.Check((uint)Adv.mAcm_GetAvailableDevs(devices, (uint)devices.Length, ref count), "mAcm_GetAvailableDevs");
        var list = new List<DeviceEntry>((int)count);
        for (int i = 0; i < count; i++)
        {
            list.Add(new DeviceEntry(devices[i].DeviceNum, devices[i].DeviceName, devices[i].NumofSubDevice));
        }
        return list;
    }

    public void Open(uint deviceNumber, string deviceName)
    {
        if (IsOpen) throw new InvalidOperationException("The card is already open");
        IntPtr handle = IntPtr.Zero;
        MotionException.Check(Adv.mAcm_DevOpen(deviceNumber, ref handle), "mAcm_DevOpen");
        _dev = handle;
        DeviceNumber = deviceNumber;
        DeviceName = deviceName;
    }

    /// <summary>Open the card and wait for this many slaves on each ring: for a card with no saved configuration.</summary>
    public void OpenEtherCat(uint deviceNumber, string deviceName, ushort ring0Slaves, ushort ring1Slaves, ushort timeoutMs)
    {
        if (IsOpen) throw new InvalidOperationException("The card is already open");
        IntPtr handle = IntPtr.Zero;
        MotionException.Check(Adv.mAcm_DevECATOpen(deviceNumber, ring0Slaves, ring1Slaves, timeoutMs, ref handle), "mAcm_DevECATOpen");
        _dev = handle;
        DeviceNumber = deviceNumber;
        DeviceName = deviceName;
    }

    public void Close()
    {
        if (!IsOpen) return;
        IntPtr handle = _dev;
        _dev = IntPtr.Zero;
        MotionException.Check(Adv.mAcm_DevClose(ref handle), "mAcm_DevClose");
    }

    public void LoadConfig(string path)
    {
        EnsureOpen();
        MotionException.Check(Adv.mAcm_DevLoadConfig(_dev, path), "mAcm_DevLoadConfig");
    }

    public void StartRing(ushort ring)
    {
        EnsureOpen();
        MotionException.Check(Adv.mAcm_MasStartRing(_dev, ring), "mAcm_MasStartRing");
    }

    public void StopRing(ushort ring)
    {
        EnsureOpen();
        MotionException.Check(Adv.mAcm_MasStopRing(_dev, ring), "mAcm_MasStopRing");
    }

    public void ResetRing(ushort ring)
    {
        EnsureOpen();
        MotionException.Check(Adv.mAcm_MasResetRing(_dev, ring), "mAcm_MasResetRing");
    }

    public EtherCATComStatus GetComStatus(ushort ring)
    {
        EnsureOpen();
        ushort status = 0;
        MotionException.Check(Adv.mAcm_DevGetComStatus(_dev, ring, ref status), "mAcm_DevGetComStatus");
        return (EtherCATComStatus)status;
    }

    public double GetCyclicTime(ushort ring)
    {
        EnsureOpen();
        double time = 0;
        MotionException.Check(Adv.mAcm_MasGetComCyclicTime(_dev, ring, ref time), "mAcm_MasGetComCyclicTime");
        return time;
    }

    public ushort[] GetSlaveIds(ushort ring)
    {
        EnsureOpen();
        var ids = new ushort[512];
        uint count = (uint)ids.Length;
        ushort ringNo = ring;
        MotionException.Check(Adv.mAcm_DevGetMasInfo(_dev, ref ringNo, ids, ref count), "mAcm_DevGetMasInfo");
        return ids.Take((int)Math.Min(count, (uint)ids.Length)).ToArray();
    }

    public ADV_SLAVE_INFO GetSlaveInfo(ushort ring, ushort slaveId)
    {
        EnsureOpen();
        ADV_SLAVE_INFO info = default;
        MotionException.Check(Adv.mAcm_DevGetSlaveInfo(_dev, ring, slaveId, ref info), "mAcm_DevGetSlaveInfo");
        return info;
    }

    public EtherCATSlaveStates GetSlaveState(ushort ring, ushort slaveId)
    {
        EnsureOpen();
        ushort state = 0;
        MotionException.Check(Adv.mAcm_DevGetSlaveStates(_dev, ring, slaveId, ref state), "mAcm_DevGetSlaveStates");
        return (EtherCATSlaveStates)state;
    }

    public void SetSlaveState(ushort ring, ushort slaveId, EtherCATSlaveStates state)
    {
        EnsureOpen();
        MotionException.Check(Adv.mAcm_DevSetSlaveStates(_dev, ring, slaveId, (ushort)state), "mAcm_DevSetSlaveStates");
    }

    /// <summary>Every slave on the ring with its identity and state; a slave that cannot be read is listed anyway.</summary>
    public List<SlaveEntry> ScanSlaves(ushort ring)
    {
        var list = new List<SlaveEntry>();
        foreach (ushort id in GetSlaveIds(ring))
        {
            var slave = new SlaveEntry { Ring = ring, SlaveId = id };
            try
            {
                ADV_SLAVE_INFO info = GetSlaveInfo(ring, id);
                slave.Position = info.Position;
                slave.VendorId = info.VendorID;
                slave.ProductId = info.ProductID;
                slave.RevisionNo = info.RevisionNo;
                slave.SerialNo = info.SerialNo;
                slave.Name = info.Name;
            }
            catch (MotionException ex)
            {
                slave.Name = "<unreadable>";
                slave.StateError = ex.Message;
            }
            try
            {
                slave.State = GetSlaveState(ring, id);
            }
            catch (MotionException ex)
            {
                slave.StateError = ex.Message;
            }
            list.Add(slave);
        }
        return list;
    }

    // ------------------------------------------------------------------ SDO / PDO

    /// <summary>Reads an object over the mailbox (works from PREOP up).</summary>
    public object ReadSdo(ushort ring, ushort slaveId, ushort index, ushort subIndex, CoeType type) =>
        ReadObject(false, ring, slaveId, index, subIndex, type);

    public void WriteSdo(ushort ring, ushort slaveId, ushort index, ushort subIndex, CoeType type, object value) =>
        WriteObject(false, ring, slaveId, index, subIndex, type, value);

    /// <summary>Reads an object from the process data (needs OP and the object mapped).</summary>
    public object ReadPdo(ushort ring, ushort slaveId, ushort index, ushort subIndex, CoeType type) =>
        ReadObject(true, ring, slaveId, index, subIndex, type);

    public void WritePdo(ushort ring, ushort slaveId, ushort index, ushort subIndex, CoeType type, object value) =>
        WriteObject(true, ring, slaveId, index, subIndex, type, value);

    private object ReadObject(bool pdo, ushort ring, ushort slave, ushort index, ushort sub, CoeType type)
    {
        EnsureOpen();
        string op = $"mAcm_DevRead{(pdo ? "PDO" : "SDO")}Data(0x{index:X4}:{sub:X2})";
        switch (type)
        {
            case CoeType.I8: { sbyte v = 0; MotionException.Check(pdo ? Adv.mAcm_DevReadPDOData(_dev, ring, slave, index, sub, ref v) : Adv.mAcm_DevReadSDOData(_dev, ring, slave, index, sub, ref v), op); return v; }
            case CoeType.U8: { byte v = 0; MotionException.Check(pdo ? Adv.mAcm_DevReadPDOData(_dev, ring, slave, index, sub, ref v) : Adv.mAcm_DevReadSDOData(_dev, ring, slave, index, sub, ref v), op); return v; }
            case CoeType.I16: { short v = 0; MotionException.Check(pdo ? Adv.mAcm_DevReadPDOData(_dev, ring, slave, index, sub, ref v) : Adv.mAcm_DevReadSDOData(_dev, ring, slave, index, sub, ref v), op); return v; }
            case CoeType.U16: { ushort v = 0; MotionException.Check(pdo ? Adv.mAcm_DevReadPDOData(_dev, ring, slave, index, sub, ref v) : Adv.mAcm_DevReadSDOData(_dev, ring, slave, index, sub, ref v), op); return v; }
            case CoeType.I32: { int v = 0; MotionException.Check(pdo ? Adv.mAcm_DevReadPDOData(_dev, ring, slave, index, sub, ref v) : Adv.mAcm_DevReadSDOData(_dev, ring, slave, index, sub, ref v), op); return v; }
            case CoeType.U32: { uint v = 0; MotionException.Check(pdo ? Adv.mAcm_DevReadPDOData(_dev, ring, slave, index, sub, ref v) : Adv.mAcm_DevReadSDOData(_dev, ring, slave, index, sub, ref v), op); return v; }
            case CoeType.I64: { long v = 0; MotionException.Check(pdo ? Adv.mAcm_DevReadPDOData(_dev, ring, slave, index, sub, ref v) : Adv.mAcm_DevReadSDOData(_dev, ring, slave, index, sub, ref v), op); return v; }
            case CoeType.U64: { ulong v = 0; MotionException.Check(pdo ? Adv.mAcm_DevReadPDOData(_dev, ring, slave, index, sub, ref v) : Adv.mAcm_DevReadSDOData(_dev, ring, slave, index, sub, ref v), op); return v; }
            case CoeType.F32: { float v = 0; MotionException.Check(pdo ? Adv.mAcm_DevReadPDOData(_dev, ring, slave, index, sub, ref v) : Adv.mAcm_DevReadSDOData(_dev, ring, slave, index, sub, ref v), op); return v; }
            default: { double v = 0; MotionException.Check(pdo ? Adv.mAcm_DevReadPDOData(_dev, ring, slave, index, sub, ref v) : Adv.mAcm_DevReadSDOData(_dev, ring, slave, index, sub, ref v), op); return v; }
        }
    }

    private void WriteObject(bool pdo, ushort ring, ushort slave, ushort index, ushort sub, CoeType type, object value)
    {
        EnsureOpen();
        string op = $"mAcm_DevWrite{(pdo ? "PDO" : "SDO")}Data(0x{index:X4}:{sub:X2})";
        CultureInfo ci = CultureInfo.InvariantCulture;
        uint result = type switch
        {
            CoeType.I8 => pdo ? Adv.mAcm_DevWritePDOData(_dev, ring, slave, index, sub, Convert.ToSByte(value, ci)) : Adv.mAcm_DevWriteSDOData(_dev, ring, slave, index, sub, Convert.ToSByte(value, ci)),
            CoeType.U8 => pdo ? Adv.mAcm_DevWritePDOData(_dev, ring, slave, index, sub, Convert.ToByte(value, ci)) : Adv.mAcm_DevWriteSDOData(_dev, ring, slave, index, sub, Convert.ToByte(value, ci)),
            CoeType.I16 => pdo ? Adv.mAcm_DevWritePDOData(_dev, ring, slave, index, sub, Convert.ToInt16(value, ci)) : Adv.mAcm_DevWriteSDOData(_dev, ring, slave, index, sub, Convert.ToInt16(value, ci)),
            CoeType.U16 => pdo ? Adv.mAcm_DevWritePDOData(_dev, ring, slave, index, sub, Convert.ToUInt16(value, ci)) : Adv.mAcm_DevWriteSDOData(_dev, ring, slave, index, sub, Convert.ToUInt16(value, ci)),
            CoeType.I32 => pdo ? Adv.mAcm_DevWritePDOData(_dev, ring, slave, index, sub, Convert.ToInt32(value, ci)) : Adv.mAcm_DevWriteSDOData(_dev, ring, slave, index, sub, Convert.ToInt32(value, ci)),
            CoeType.U32 => pdo ? Adv.mAcm_DevWritePDOData(_dev, ring, slave, index, sub, Convert.ToUInt32(value, ci)) : Adv.mAcm_DevWriteSDOData(_dev, ring, slave, index, sub, Convert.ToUInt32(value, ci)),
            CoeType.I64 => pdo ? Adv.mAcm_DevWritePDOData(_dev, ring, slave, index, sub, Convert.ToInt64(value, ci)) : Adv.mAcm_DevWriteSDOData(_dev, ring, slave, index, sub, Convert.ToInt64(value, ci)),
            CoeType.U64 => pdo ? Adv.mAcm_DevWritePDOData(_dev, ring, slave, index, sub, Convert.ToUInt64(value, ci)) : Adv.mAcm_DevWriteSDOData(_dev, ring, slave, index, sub, Convert.ToUInt64(value, ci)),
            CoeType.F32 => pdo ? Adv.mAcm_DevWritePDOData(_dev, ring, slave, index, sub, Convert.ToSingle(value, ci)) : Adv.mAcm_DevWriteSDOData(_dev, ring, slave, index, sub, Convert.ToSingle(value, ci)),
            _ => pdo ? Adv.mAcm_DevWritePDOData(_dev, ring, slave, index, sub, Convert.ToDouble(value, ci)) : Adv.mAcm_DevWriteSDOData(_dev, ring, slave, index, sub, Convert.ToDouble(value, ci))
        };
        MotionException.Check(result, op);
    }

    private void EnsureOpen()
    {
        if (!IsOpen) throw new InvalidOperationException("The card is not open - press Open first");
    }

    public void Dispose()
    {
        try { Close(); }
        catch (MotionException) { }
    }
}
