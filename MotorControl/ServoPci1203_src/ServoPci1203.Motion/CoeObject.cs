namespace ServoPci1203.Motion;

public class CoeObject
{
	public ushort Index;

	public ushort SubIndex;

	public CoeType Type;

	public string Name;

	public bool TypicallyMapped;

	public override string ToString()
	{
		return $"0x{Index:X4}:{SubIndex:X2}  {Name}  [{Type}]";
	}
}
