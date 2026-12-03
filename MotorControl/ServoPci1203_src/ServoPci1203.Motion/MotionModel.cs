using System.Collections.Generic;
using System.Xml.Serialization;

namespace ServoPci1203.Motion;

[XmlRoot("Model")]
public sealed class MotionModel
{
	[XmlAttribute("name")]
	public string Name { get; set; }

	[XmlAttribute("homeBeforeStart")]
	public bool HomeBeforeStart { get; set; }

	[XmlAttribute("loopCount")]
	public int LoopCount { get; set; }

	[XmlArray("Steps")]
	[XmlArrayItem("Step")]
	public List<ModelStep> Steps { get; set; }

	public MotionModel()
	{
		Name = "";
		LoopCount = 1;
		Steps = new List<ModelStep>();
	}

	public MotionModel Clone()
	{
		MotionModel motionModel = new MotionModel
		{
			Name = Name,
			HomeBeforeStart = HomeBeforeStart,
			LoopCount = LoopCount
		};
		foreach (ModelStep step in Steps)
		{
			motionModel.Steps.Add(step.Clone());
		}
		return motionModel;
	}

	public List<int> UsedSlaveIds()
	{
		List<int> list = new List<int>();
		foreach (ModelStep step in Steps)
		{
			foreach (AxisMove move in step.Moves)
			{
				if (!list.Contains(move.SlaveId))
				{
					list.Add(move.SlaveId);
				}
			}
		}
		list.Sort();
		return list;
	}

	public List<string> Validate()
	{
		List<string> list = new List<string>();
		if (string.IsNullOrEmpty(Name) || Name.Trim().Length == 0)
		{
			list.Add("The model has no name");
		}
		if (LoopCount < 1)
		{
			list.Add("Loop count must be at least 1");
		}
		if (Steps.Count == 0)
		{
			list.Add("The model has no steps");
		}
		for (int i = 0; i < Steps.Count; i++)
		{
			ModelStep modelStep = Steps[i];
			string text = "Step " + (i + 1);
			if (modelStep.DwellMs < 0)
			{
				list.Add(text + ": dwell time cannot be negative");
			}
			if (modelStep.Moves.Count == 0)
			{
				list.Add(text + ": has no moves");
				continue;
			}
			List<int> list2 = new List<int>();
			foreach (AxisMove move in modelStep.Moves)
			{
				if (list2.Contains(move.SlaveId))
				{
					list.Add($"{text}: duplicate move for slave {move.SlaveId} - one move per axis per step");
				}
				else
				{
					list2.Add(move.SlaveId);
				}
				if (move.Vel <= 0.0)
				{
					list.Add($"{text} (slave {move.SlaveId}): velocity must be greater than 0");
				}
				if (move.Acc <= 0.0 || move.Dec <= 0.0)
				{
					list.Add($"{text} (slave {move.SlaveId}): acc and dec must be greater than 0");
				}
			}
		}
		return list;
	}
}
