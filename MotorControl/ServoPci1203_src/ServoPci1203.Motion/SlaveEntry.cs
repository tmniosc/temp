using Advantech.Motion;

namespace ServoPci1203.Motion;

public class SlaveEntry
{
	public ushort Ring;

	public ushort SlaveId;

	public uint Position;

	public uint VendorId;

	public uint ProductId;

	public uint RevisionNo;

	public uint SerialNo;

	public string Name;

	public EtherCATSlaveStates State;

	public string StateError;
}
