namespace ServoPci1203.Motion;

public struct DeviceEntry
{
	public uint DeviceNumber;

	public string DeviceName;

	public short SubDeviceCount;

	public override string ToString()
	{
		return $"{DeviceName}  (DevNum 0x{DeviceNumber:X8})";
	}
}
