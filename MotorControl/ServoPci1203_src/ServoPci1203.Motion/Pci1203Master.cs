using System;
using System.Collections.Generic;
using System.Globalization;
using Advantech.Motion;

namespace ServoPci1203.Motion;

public sealed class Pci1203Master : IDisposable
{
	private IntPtr _dev = IntPtr.Zero;

	public IntPtr Handle => _dev;

	public bool IsOpen => _dev != IntPtr.Zero;

	public uint DeviceNumber { get; private set; }

	public string DeviceName { get; private set; }

	public uint AxesCount
	{
		get
		{
			EnsureOpen();
			uint Value = 0u;
			Api.Check(Advantech.Motion.Motion.mAcm_GetU32Property(_dev, 1u, ref Value), "GetU32Property(FT_DevAxesCount)");
			return Value;
		}
	}

	public static List<DeviceEntry> ListDevices()
	{
		DEV_LIST[] array = new DEV_LIST[100];
		uint OutEntries = 0u;
		Api.Check((uint)Advantech.Motion.Motion.mAcm_GetAvailableDevs(array, 100u, ref OutEntries), "mAcm_GetAvailableDevs");
		List<DeviceEntry> list = new List<DeviceEntry>((int)OutEntries);
		for (int i = 0; i < OutEntries; i++)
		{
			list.Add(new DeviceEntry
			{
				DeviceNumber = array[i].DeviceNum,
				DeviceName = array[i].DeviceName,
				SubDeviceCount = array[i].NumofSubDevice
			});
		}
		return list;
	}

	public void Open(uint deviceNumber, string deviceName)
	{
		if (IsOpen)
		{
			throw new InvalidOperationException("Device is already open");
		}
		IntPtr DeviceHandle = IntPtr.Zero;
		Api.Check(Advantech.Motion.Motion.mAcm_DevOpen(deviceNumber, ref DeviceHandle), "mAcm_DevOpen");
		_dev = DeviceHandle;
		DeviceNumber = deviceNumber;
		DeviceName = deviceName;
	}

	public void OpenEtherCat(uint deviceNumber, string deviceName, ushort ring0SlaveCount, ushort ring1SlaveCount, ushort timeoutMs)
	{
		if (IsOpen)
		{
			throw new InvalidOperationException("Device is already open");
		}
		IntPtr DeviceHandle = IntPtr.Zero;
		Api.Check(Advantech.Motion.Motion.mAcm_DevECATOpen(deviceNumber, ring0SlaveCount, ring1SlaveCount, timeoutMs, ref DeviceHandle), "mAcm_DevECATOpen");
		_dev = DeviceHandle;
		DeviceNumber = deviceNumber;
		DeviceName = deviceName;
	}

	public void Close()
	{
		if (IsOpen)
		{
			IntPtr DeviceHandle = _dev;
			_dev = IntPtr.Zero;
			Api.Check(Advantech.Motion.Motion.mAcm_DevClose(ref DeviceHandle), "mAcm_DevClose");
		}
	}

	public void ReOpen()
	{
		EnsureOpen();
		Api.Check(Advantech.Motion.Motion.mAcm_DevReOpen(_dev), "mAcm_DevReOpen");
	}

	public void LoadConfig(string path)
	{
		EnsureOpen();
		Api.Check(Advantech.Motion.Motion.mAcm_DevLoadConfig(_dev, path), "mAcm_DevLoadConfig");
	}

	public void StartRing(ushort ring)
	{
		EnsureOpen();
		Api.Check(Advantech.Motion.Motion.mAcm_MasStartRing(_dev, ring), "mAcm_MasStartRing");
	}

	public void StopRing(ushort ring)
	{
		EnsureOpen();
		Api.Check(Advantech.Motion.Motion.mAcm_MasStopRing(_dev, ring), "mAcm_MasStopRing");
	}

	public void ResetRing(ushort ring)
	{
		EnsureOpen();
		Api.Check(Advantech.Motion.Motion.mAcm_MasResetRing(_dev, ring), "mAcm_MasResetRing");
	}

	public EtherCATComStatus GetComStatus(ushort ring)
	{
		EnsureOpen();
		ushort ComStatus = 0;
		Api.Check(Advantech.Motion.Motion.mAcm_DevGetComStatus(_dev, ring, ref ComStatus), "mAcm_DevGetComStatus");
		return (EtherCATComStatus)ComStatus;
	}

	public double GetCyclicTime(ushort ring)
	{
		EnsureOpen();
		double pTime = 0.0;
		Api.Check(Advantech.Motion.Motion.mAcm_MasGetComCyclicTime(_dev, ring, ref pTime), "mAcm_MasGetComCyclicTime");
		return pTime;
	}

	public ushort[] GetSlaveIds(ushort ring)
	{
		EnsureOpen();
		ushort[] array = new ushort[512];
		uint SlaveCount = (uint)array.Length;
		ushort RingNo = ring;
		Api.Check(Advantech.Motion.Motion.mAcm_DevGetMasInfo(_dev, ref RingNo, array, ref SlaveCount), "mAcm_DevGetMasInfo");
		if (SlaveCount > array.Length)
		{
			SlaveCount = (uint)array.Length;
		}
		ushort[] array2 = new ushort[SlaveCount];
		Array.Copy(array, array2, (int)SlaveCount);
		return array2;
	}

	public ADV_SLAVE_INFO GetSlaveInfo(ushort ring, ushort slaveId)
	{
		EnsureOpen();
		ADV_SLAVE_INFO SlaveInfo = default;
		Api.Check(Advantech.Motion.Motion.mAcm_DevGetSlaveInfo(_dev, ring, slaveId, ref SlaveInfo), "mAcm_DevGetSlaveInfo");
		return SlaveInfo;
	}

	public EtherCATSlaveStates GetSlaveState(ushort ring, ushort slaveId)
	{
		EnsureOpen();
		ushort SlaveStates = 0;
		Api.Check(Advantech.Motion.Motion.mAcm_DevGetSlaveStates(_dev, ring, slaveId, ref SlaveStates), "mAcm_DevGetSlaveStates");
		return (EtherCATSlaveStates)SlaveStates;
	}

	public void SetSlaveState(ushort ring, ushort slaveId, EtherCATSlaveStates state)
	{
		EnsureOpen();
		Api.Check(Advantech.Motion.Motion.mAcm_DevSetSlaveStates(_dev, ring, slaveId, (ushort)state), "mAcm_DevSetSlaveStates");
	}

	public List<SlaveEntry> ScanSlaves(ushort ring)
	{
		List<SlaveEntry> list = new List<SlaveEntry>();
		ushort[] slaveIds = GetSlaveIds(ring);
		foreach (ushort slaveId in slaveIds)
		{
			SlaveEntry slaveEntry = new SlaveEntry
			{
				Ring = ring,
				SlaveId = slaveId
			};
			try
			{
				ADV_SLAVE_INFO slaveInfo = GetSlaveInfo(ring, slaveId);
				slaveEntry.Position = slaveInfo.Position;
				slaveEntry.VendorId = slaveInfo.VendorID;
				slaveEntry.ProductId = slaveInfo.ProductID;
				slaveEntry.RevisionNo = slaveInfo.RevisionNo;
				slaveEntry.SerialNo = slaveInfo.SerialNo;
				slaveEntry.Name = slaveInfo.Name;
			}
			catch (MotionException ex)
			{
				slaveEntry.Name = "<unreadable>";
				slaveEntry.StateError = ex.Message;
			}
			try
			{
				slaveEntry.State = GetSlaveState(ring, slaveId);
			}
			catch (MotionException ex2)
			{
				slaveEntry.StateError = ex2.Message;
			}
			list.Add(slaveEntry);
		}
		return list;
	}

	public object ReadSdo(ushort ring, ushort slaveId, ushort index, ushort subIndex, CoeType type)
	{
		EnsureOpen();
		string operation = $"mAcm_DevReadSDOData(0x{index:X4}:{subIndex:X2})";
		switch (type)
		{
		case CoeType.I8:
		{
			sbyte value10 = 0;
			Api.Check(Advantech.Motion.Motion.mAcm_DevReadSDOData(_dev, ring, slaveId, index, subIndex, ref value10), operation);
			return value10;
		}
		case CoeType.U8:
		{
			byte value9 = 0;
			Api.Check(Advantech.Motion.Motion.mAcm_DevReadSDOData(_dev, ring, slaveId, index, subIndex, ref value9), operation);
			return value9;
		}
		case CoeType.I16:
		{
			short value8 = 0;
			Api.Check(Advantech.Motion.Motion.mAcm_DevReadSDOData(_dev, ring, slaveId, index, subIndex, ref value8), operation);
			return value8;
		}
		case CoeType.U16:
		{
			ushort value7 = 0;
			Api.Check(Advantech.Motion.Motion.mAcm_DevReadSDOData(_dev, ring, slaveId, index, subIndex, ref value7), operation);
			return value7;
		}
		case CoeType.I32:
		{
			int value6 = 0;
			Api.Check(Advantech.Motion.Motion.mAcm_DevReadSDOData(_dev, ring, slaveId, index, subIndex, ref value6), operation);
			return value6;
		}
		case CoeType.U32:
		{
			uint value5 = 0u;
			Api.Check(Advantech.Motion.Motion.mAcm_DevReadSDOData(_dev, ring, slaveId, index, subIndex, ref value5), operation);
			return value5;
		}
		case CoeType.I64:
		{
			long value4 = 0L;
			Api.Check(Advantech.Motion.Motion.mAcm_DevReadSDOData(_dev, ring, slaveId, index, subIndex, ref value4), operation);
			return value4;
		}
		case CoeType.U64:
		{
			ulong value3 = 0uL;
			Api.Check(Advantech.Motion.Motion.mAcm_DevReadSDOData(_dev, ring, slaveId, index, subIndex, ref value3), operation);
			return value3;
		}
		case CoeType.F32:
		{
			float value2 = 0f;
			Api.Check(Advantech.Motion.Motion.mAcm_DevReadSDOData(_dev, ring, slaveId, index, subIndex, ref value2), operation);
			return value2;
		}
		case CoeType.F64:
		{
			double value = 0.0;
			Api.Check(Advantech.Motion.Motion.mAcm_DevReadSDOData(_dev, ring, slaveId, index, subIndex, ref value), operation);
			return value;
		}
		default:
			throw new ArgumentOutOfRangeException("type");
		}
	}

	public void WriteSdo(ushort ring, ushort slaveId, ushort index, ushort subIndex, CoeType type, object value)
	{
		EnsureOpen();
		string operation = $"mAcm_DevWriteSDOData(0x{index:X4}:{subIndex:X2})";
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		switch (type)
		{
		case CoeType.I8:
			Api.Check(Advantech.Motion.Motion.mAcm_DevWriteSDOData(_dev, ring, slaveId, index, subIndex, Convert.ToSByte(value, invariantCulture)), operation);
			break;
		case CoeType.U8:
			Api.Check(Advantech.Motion.Motion.mAcm_DevWriteSDOData(_dev, ring, slaveId, index, subIndex, Convert.ToByte(value, invariantCulture)), operation);
			break;
		case CoeType.I16:
			Api.Check(Advantech.Motion.Motion.mAcm_DevWriteSDOData(_dev, ring, slaveId, index, subIndex, Convert.ToInt16(value, invariantCulture)), operation);
			break;
		case CoeType.U16:
			Api.Check(Advantech.Motion.Motion.mAcm_DevWriteSDOData(_dev, ring, slaveId, index, subIndex, Convert.ToUInt16(value, invariantCulture)), operation);
			break;
		case CoeType.I32:
			Api.Check(Advantech.Motion.Motion.mAcm_DevWriteSDOData(_dev, ring, slaveId, index, subIndex, Convert.ToInt32(value, invariantCulture)), operation);
			break;
		case CoeType.U32:
			Api.Check(Advantech.Motion.Motion.mAcm_DevWriteSDOData(_dev, ring, slaveId, index, subIndex, Convert.ToUInt32(value, invariantCulture)), operation);
			break;
		case CoeType.I64:
			Api.Check(Advantech.Motion.Motion.mAcm_DevWriteSDOData(_dev, ring, slaveId, index, subIndex, Convert.ToInt64(value, invariantCulture)), operation);
			break;
		case CoeType.U64:
			Api.Check(Advantech.Motion.Motion.mAcm_DevWriteSDOData(_dev, ring, slaveId, index, subIndex, Convert.ToUInt64(value, invariantCulture)), operation);
			break;
		case CoeType.F32:
			Api.Check(Advantech.Motion.Motion.mAcm_DevWriteSDOData(_dev, ring, slaveId, index, subIndex, Convert.ToSingle(value, invariantCulture)), operation);
			break;
		case CoeType.F64:
			Api.Check(Advantech.Motion.Motion.mAcm_DevWriteSDOData(_dev, ring, slaveId, index, subIndex, Convert.ToDouble(value, invariantCulture)), operation);
			break;
		default:
			throw new ArgumentOutOfRangeException("type");
		}
	}

	public object ReadPdo(ushort ring, ushort slaveId, ushort index, ushort subIndex, CoeType type)
	{
		EnsureOpen();
		string operation = $"mAcm_DevReadPDOData(0x{index:X4}:{subIndex:X2})";
		switch (type)
		{
		case CoeType.I8:
		{
			sbyte value10 = 0;
			Api.Check(Advantech.Motion.Motion.mAcm_DevReadPDOData(_dev, ring, slaveId, index, subIndex, ref value10), operation);
			return value10;
		}
		case CoeType.U8:
		{
			byte value9 = 0;
			Api.Check(Advantech.Motion.Motion.mAcm_DevReadPDOData(_dev, ring, slaveId, index, subIndex, ref value9), operation);
			return value9;
		}
		case CoeType.I16:
		{
			short value8 = 0;
			Api.Check(Advantech.Motion.Motion.mAcm_DevReadPDOData(_dev, ring, slaveId, index, subIndex, ref value8), operation);
			return value8;
		}
		case CoeType.U16:
		{
			ushort value7 = 0;
			Api.Check(Advantech.Motion.Motion.mAcm_DevReadPDOData(_dev, ring, slaveId, index, subIndex, ref value7), operation);
			return value7;
		}
		case CoeType.I32:
		{
			int value6 = 0;
			Api.Check(Advantech.Motion.Motion.mAcm_DevReadPDOData(_dev, ring, slaveId, index, subIndex, ref value6), operation);
			return value6;
		}
		case CoeType.U32:
		{
			uint value5 = 0u;
			Api.Check(Advantech.Motion.Motion.mAcm_DevReadPDOData(_dev, ring, slaveId, index, subIndex, ref value5), operation);
			return value5;
		}
		case CoeType.I64:
		{
			long value4 = 0L;
			Api.Check(Advantech.Motion.Motion.mAcm_DevReadPDOData(_dev, ring, slaveId, index, subIndex, ref value4), operation);
			return value4;
		}
		case CoeType.U64:
		{
			ulong value3 = 0uL;
			Api.Check(Advantech.Motion.Motion.mAcm_DevReadPDOData(_dev, ring, slaveId, index, subIndex, ref value3), operation);
			return value3;
		}
		case CoeType.F32:
		{
			float value2 = 0f;
			Api.Check(Advantech.Motion.Motion.mAcm_DevReadPDOData(_dev, ring, slaveId, index, subIndex, ref value2), operation);
			return value2;
		}
		case CoeType.F64:
		{
			double value = 0.0;
			Api.Check(Advantech.Motion.Motion.mAcm_DevReadPDOData(_dev, ring, slaveId, index, subIndex, ref value), operation);
			return value;
		}
		default:
			throw new ArgumentOutOfRangeException("type");
		}
	}

	public void WritePdo(ushort ring, ushort slaveId, ushort index, ushort subIndex, CoeType type, object value)
	{
		EnsureOpen();
		string operation = $"mAcm_DevWritePDOData(0x{index:X4}:{subIndex:X2})";
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		switch (type)
		{
		case CoeType.I8:
			Api.Check(Advantech.Motion.Motion.mAcm_DevWritePDOData(_dev, ring, slaveId, index, subIndex, Convert.ToSByte(value, invariantCulture)), operation);
			break;
		case CoeType.U8:
			Api.Check(Advantech.Motion.Motion.mAcm_DevWritePDOData(_dev, ring, slaveId, index, subIndex, Convert.ToByte(value, invariantCulture)), operation);
			break;
		case CoeType.I16:
			Api.Check(Advantech.Motion.Motion.mAcm_DevWritePDOData(_dev, ring, slaveId, index, subIndex, Convert.ToInt16(value, invariantCulture)), operation);
			break;
		case CoeType.U16:
			Api.Check(Advantech.Motion.Motion.mAcm_DevWritePDOData(_dev, ring, slaveId, index, subIndex, Convert.ToUInt16(value, invariantCulture)), operation);
			break;
		case CoeType.I32:
			Api.Check(Advantech.Motion.Motion.mAcm_DevWritePDOData(_dev, ring, slaveId, index, subIndex, Convert.ToInt32(value, invariantCulture)), operation);
			break;
		case CoeType.U32:
			Api.Check(Advantech.Motion.Motion.mAcm_DevWritePDOData(_dev, ring, slaveId, index, subIndex, Convert.ToUInt32(value, invariantCulture)), operation);
			break;
		case CoeType.I64:
			Api.Check(Advantech.Motion.Motion.mAcm_DevWritePDOData(_dev, ring, slaveId, index, subIndex, Convert.ToInt64(value, invariantCulture)), operation);
			break;
		case CoeType.U64:
			Api.Check(Advantech.Motion.Motion.mAcm_DevWritePDOData(_dev, ring, slaveId, index, subIndex, Convert.ToUInt64(value, invariantCulture)), operation);
			break;
		case CoeType.F32:
			Api.Check(Advantech.Motion.Motion.mAcm_DevWritePDOData(_dev, ring, slaveId, index, subIndex, Convert.ToSingle(value, invariantCulture)), operation);
			break;
		case CoeType.F64:
			Api.Check(Advantech.Motion.Motion.mAcm_DevWritePDOData(_dev, ring, slaveId, index, subIndex, Convert.ToDouble(value, invariantCulture)), operation);
			break;
		default:
			throw new ArgumentOutOfRangeException("type");
		}
	}

	public byte[] ReadRawPdo(ushort ring, ushort slaveId, ushort length)
	{
		EnsureOpen();
		byte[] array = new byte[length];
		Api.Check(Advantech.Motion.Motion.mAcm_DevGetSlaveRxTxPDO(_dev, ring, slaveId, length, array), "mAcm_DevGetSlaveRxTxPDO");
		return array;
	}

	private void EnsureOpen()
	{
		if (!IsOpen)
		{
			throw new InvalidOperationException("Device is not open — press Open first");
		}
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
