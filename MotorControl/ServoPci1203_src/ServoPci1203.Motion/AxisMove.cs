using System.Globalization;
using System.Xml.Serialization;

namespace ServoPci1203.Motion;

public sealed class AxisMove
{
	[XmlAttribute("slaveId")]
	public int SlaveId { get; set; }

	[XmlAttribute("mode")]
	public MoveMode Mode { get; set; }

	[XmlAttribute("target")]
	public double Target { get; set; }

	[XmlAttribute("vel")]
	public double Vel { get; set; }

	[XmlAttribute("acc")]
	public double Acc { get; set; }

	[XmlAttribute("dec")]
	public double Dec { get; set; }

	public AxisMove()
	{
		Mode = MoveMode.Absolute;
		Vel = 1.0;
		Acc = 10.0;
		Dec = 10.0;
	}

	public AxisMove Clone()
	{
		return new AxisMove
		{
			SlaveId = SlaveId,
			Mode = Mode,
			Target = Target,
			Vel = Vel,
			Acc = Acc,
			Dec = Dec
		};
	}

	public override string ToString()
	{
		return string.Format(CultureInfo.InvariantCulture, "Slave {0}  {1}  {2}  @ {3}", SlaveId, Mode, Target, Vel);
	}
}
