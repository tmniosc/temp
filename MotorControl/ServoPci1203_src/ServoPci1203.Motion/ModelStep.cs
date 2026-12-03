using System.Collections.Generic;
using System.Xml.Serialization;

namespace ServoPci1203.Motion;

public sealed class ModelStep
{
	[XmlAttribute("name")]
	public string Name { get; set; }

	[XmlAttribute("dwellMs")]
	public int DwellMs { get; set; }

	[XmlArray("Moves")]
	[XmlArrayItem("Move")]
	public List<AxisMove> Moves { get; set; }

	public ModelStep()
	{
		Name = "";
		Moves = new List<AxisMove>();
	}

	public ModelStep Clone()
	{
		ModelStep modelStep = new ModelStep
		{
			Name = Name,
			DwellMs = DwellMs
		};
		foreach (AxisMove move in Moves)
		{
			modelStep.Moves.Add(move.Clone());
		}
		return modelStep;
	}
}
