using System;
using System.Collections.Generic;

namespace ServoPci1203.Motion;

public static class Sv630n
{
	public const uint InovanceVendorId = 1048576u;

	public const double EncoderPulsesPerRevolution = 8388608.0;

	public const int DiCount = 5;

	public const ushort FunInPositiveLimit = 14;

	public const ushort FunInNegativeLimit = 15;

	public const ushort FunInHomeSwitch = 31;

	public const uint Di60FDNegLimit = 1u;

	public const uint Di60FDPosLimit = 2u;

	public const uint Di60FDHome = 4u;

	public static ushort DiParameterIndex => IndexForParameterGroup(3);

	public static string VendorName(uint vendorId)
	{
		if (vendorId == 1048576)
		{
			return "Inovance";
		}
		return $"0x{vendorId:X8}";
	}

	public static ushort IndexForParameterGroup(int group)
	{
		if (group < 0 || group > 255)
		{
			throw new ArgumentOutOfRangeException("group", "Parameter group must be 0..255");
		}
		return (ushort)(8192 + group);
	}

	public static ushort SubIndexForParameterOffset(int offset)
	{
		if (offset < 0 || offset > 254)
		{
			throw new ArgumentOutOfRangeException("offset", "Parameter offset must be 0..254");
		}
		return (ushort)(offset + 1);
	}

	public static ushort DiFunctionSubIndex(int di)
	{
		if (di < 1 || di > 5)
		{
			throw new ArgumentOutOfRangeException("di");
		}
		return SubIndexForParameterOffset(2 * di);
	}

	public static ushort DiLogicSubIndex(int di)
	{
		if (di < 1 || di > 5)
		{
			throw new ArgumentOutOfRangeException("di");
		}
		return SubIndexForParameterOffset(2 * di + 1);
	}

	public static List<CoeObject> CommonObjects()
	{
		return new List<CoeObject>
		{
			new CoeObject
			{
				Index = 4096,
				SubIndex = 0,
				Type = CoeType.U32,
				Name = "Device type"
			},
			new CoeObject
			{
				Index = 4120,
				SubIndex = 1,
				Type = CoeType.U32,
				Name = "Identity: Vendor ID"
			},
			new CoeObject
			{
				Index = 4120,
				SubIndex = 2,
				Type = CoeType.U32,
				Name = "Identity: Product code"
			},
			new CoeObject
			{
				Index = 4120,
				SubIndex = 3,
				Type = CoeType.U32,
				Name = "Identity: Revision"
			},
			new CoeObject
			{
				Index = 4120,
				SubIndex = 4,
				Type = CoeType.U32,
				Name = "Identity: Serial number"
			},
			new CoeObject
			{
				Index = 24639,
				SubIndex = 0,
				Type = CoeType.U16,
				Name = "Error code",
				TypicallyMapped = true
			},
			new CoeObject
			{
				Index = 24640,
				SubIndex = 0,
				Type = CoeType.U16,
				Name = "Controlword",
				TypicallyMapped = true
			},
			new CoeObject
			{
				Index = 24641,
				SubIndex = 0,
				Type = CoeType.U16,
				Name = "Statusword",
				TypicallyMapped = true
			},
			new CoeObject
			{
				Index = 24672,
				SubIndex = 0,
				Type = CoeType.I8,
				Name = "Modes of operation",
				TypicallyMapped = true
			},
			new CoeObject
			{
				Index = 24673,
				SubIndex = 0,
				Type = CoeType.I8,
				Name = "Modes of operation display",
				TypicallyMapped = true
			},
			new CoeObject
			{
				Index = 24674,
				SubIndex = 0,
				Type = CoeType.I32,
				Name = "Position demand value"
			},
			new CoeObject
			{
				Index = 24676,
				SubIndex = 0,
				Type = CoeType.I32,
				Name = "Position actual value",
				TypicallyMapped = true
			},
			new CoeObject
			{
				Index = 24677,
				SubIndex = 0,
				Type = CoeType.U32,
				Name = "Following error window"
			},
			new CoeObject
			{
				Index = 24684,
				SubIndex = 0,
				Type = CoeType.I32,
				Name = "Velocity actual value",
				TypicallyMapped = true
			},
			new CoeObject
			{
				Index = 24689,
				SubIndex = 0,
				Type = CoeType.I16,
				Name = "Target torque"
			},
			new CoeObject
			{
				Index = 24690,
				SubIndex = 0,
				Type = CoeType.U16,
				Name = "Max torque"
			},
			new CoeObject
			{
				Index = 24695,
				SubIndex = 0,
				Type = CoeType.I16,
				Name = "Torque actual value",
				TypicallyMapped = true
			},
			new CoeObject
			{
				Index = 24698,
				SubIndex = 0,
				Type = CoeType.I32,
				Name = "Target position",
				TypicallyMapped = true
			},
			new CoeObject
			{
				Index = 24700,
				SubIndex = 0,
				Type = CoeType.I32,
				Name = "Home offset"
			},
			new CoeObject
			{
				Index = 24701,
				SubIndex = 1,
				Type = CoeType.I32,
				Name = "Software position limit: min"
			},
			new CoeObject
			{
				Index = 24701,
				SubIndex = 2,
				Type = CoeType.I32,
				Name = "Software position limit: max"
			},
			new CoeObject
			{
				Index = 24705,
				SubIndex = 0,
				Type = CoeType.U32,
				Name = "Profile velocity"
			},
			new CoeObject
			{
				Index = 24707,
				SubIndex = 0,
				Type = CoeType.U32,
				Name = "Profile acceleration"
			},
			new CoeObject
			{
				Index = 24708,
				SubIndex = 0,
				Type = CoeType.U32,
				Name = "Profile deceleration"
			},
			new CoeObject
			{
				Index = 24709,
				SubIndex = 0,
				Type = CoeType.U32,
				Name = "Quick stop deceleration"
			},
			new CoeObject
			{
				Index = 24831,
				SubIndex = 0,
				Type = CoeType.I32,
				Name = "Target velocity"
			},
			new CoeObject
			{
				Index = 24760,
				SubIndex = 0,
				Type = CoeType.U16,
				Name = "Touch probe function"
			},
			new CoeObject
			{
				Index = 24761,
				SubIndex = 0,
				Type = CoeType.U16,
				Name = "Touch probe status"
			},
			new CoeObject
			{
				Index = 24829,
				SubIndex = 0,
				Type = CoeType.U32,
				Name = "Digital inputs",
				TypicallyMapped = true
			},
			new CoeObject
			{
				Index = 24830,
				SubIndex = 1,
				Type = CoeType.U32,
				Name = "Digital outputs: physical outputs"
			},
			new CoeObject
			{
				Index = 24728,
				SubIndex = 0,
				Type = CoeType.I8,
				Name = "Homing method"
			},
			new CoeObject
			{
				Index = 24729,
				SubIndex = 1,
				Type = CoeType.U32,
				Name = "Homing speed: search switch"
			},
			new CoeObject
			{
				Index = 24729,
				SubIndex = 2,
				Type = CoeType.U32,
				Name = "Homing speed: search zero"
			},
			new CoeObject
			{
				Index = 24730,
				SubIndex = 0,
				Type = CoeType.U32,
				Name = "Homing acceleration"
			},
			new CoeObject
			{
				Index = 24721,
				SubIndex = 1,
				Type = CoeType.U32,
				Name = "Gear ratio: motor revolutions"
			},
			new CoeObject
			{
				Index = 24721,
				SubIndex = 2,
				Type = CoeType.U32,
				Name = "Gear ratio: shaft revolutions"
			},
			new CoeObject
			{
				Index = 24719,
				SubIndex = 1,
				Type = CoeType.U32,
				Name = "Position encoder resolution: increments"
			},
			new CoeObject
			{
				Index = 24719,
				SubIndex = 2,
				Type = CoeType.U32,
				Name = "Position encoder resolution: motor revolutions"
			},
			new CoeObject
			{
				Index = 8194,
				SubIndex = 1,
				Type = CoeType.U16,
				Name = "H02-00  Control mode"
			},
			new CoeObject
			{
				Index = 8194,
				SubIndex = 2,
				Type = CoeType.U16,
				Name = "H02-01"
			},
			new CoeObject
			{
				Index = 8194,
				SubIndex = 3,
				Type = CoeType.U16,
				Name = "H02-02  Rotation direction"
			},
			new CoeObject
			{
				Index = 8203,
				SubIndex = 1,
				Type = CoeType.U16,
				Name = "H0B-00  Actual motor speed (rpm)"
			},
			new CoeObject
			{
				Index = 8203,
				SubIndex = 12,
				Type = CoeType.U16,
				Name = "H0B-11  Actual torque (%)"
			},
			new CoeObject
			{
				Index = 8203,
				SubIndex = 34,
				Type = CoeType.U16,
				Name = "H0B-33  Current fault code"
			}
		};
	}

	public static List<KeyValuePair<int, string>> HomingMethods()
	{
		List<KeyValuePair<int, string>> list = new List<KeyValuePair<int, string>>();
		Action<int, string> action = (int n, string d) =>
		{
			list.Add(new KeyValuePair<int, string>(n, d));
		};
		action(1, "Negative limit switch, then index pulse (Z)");
		action(2, "Positive limit switch, then index pulse (Z)");
		action(3, "Home switch (positive), then index pulse (Z)");
		action(4, "Home switch (positive), then index pulse (Z)");
		action(5, "Home switch (negative), then index pulse (Z)");
		action(6, "Home switch (negative), then index pulse (Z)");
		action(7, "Home switch + positive limit, then index pulse (Z)");
		action(8, "Home switch + positive limit, then index pulse (Z)");
		action(9, "Home switch + positive limit, then index pulse (Z)");
		action(10, "Home switch + positive limit, then index pulse (Z)");
		action(11, "Home switch + negative limit, then index pulse (Z)");
		action(12, "Home switch + negative limit, then index pulse (Z)");
		action(13, "Home switch + negative limit, then index pulse (Z)");
		action(14, "Home switch + negative limit, then index pulse (Z)");
		for (int num = 17; num <= 30; num++)
		{
			action(num, "Same as method" + (num - 16) + " without index pulse (Z)");
		}
		action(31, "Reserved");
		action(32, "Reserved");
		action(33, "Index pulse (Z), negative direction");
		action(34, "Index pulse (Z), positive direction");
		action(35, "Current position as home");
		action(37, "Current position as home (servo on not required)");
		return list;
	}

	public static string DescribeStatusWord(ushort sw)
	{
		bool flag = (sw & 1) != 0;
		bool flag2 = (sw & 2) != 0;
		bool flag3 = (sw & 4) != 0;
		bool flag4 = (sw & 8) != 0;
		bool flag5 = (sw & 0x10) != 0;
		bool flag6 = (sw & 0x20) != 0;
		bool flag7 = (sw & 0x40) != 0;
		bool flag8 = (sw & 0x80) != 0;
		bool flag9 = (sw & 0x200) != 0;
		bool flag10 = (sw & 0x400) != 0;
		string text;
		if (flag4 & flag3)
		{
			text = "Fault reaction active";
		}
		else if (flag4)
		{
			text = "Fault";
		}
		else if (flag7)
		{
			text = "Switch on disabled";
		}
		else if (flag3 && !flag6)
		{
			text = "Quick stop active";
		}
		else if (flag3)
		{
			text = "Operation enabled";
		}
		else if (flag2)
		{
			text = "Switched on";
		}
		else
		{
			text = ((!flag) ? "Not ready to switch on" : "Ready to switch on");
		}
		List<string> list = new List<string>();
		if (flag5)
		{
			list.Add("VoltageEnabled");
		}
		if (flag8)
		{
			list.Add("Warning");
		}
		if (flag9)
		{
			list.Add("Remote");
		}
		if (flag10)
		{
			list.Add("TargetReached");
		}
		if (list.Count != 0)
		{
			return text + " | " + string.Join(", ", list.ToArray());
		}
		return text;
	}

	public static string OperationModeName(int mode)
	{
		return mode switch
		{
			0 => "Not set", 
			1 => "PP - Profile Position", 
			3 => "PV - Profile Velocity", 
			4 => "PT - Profile Torque", 
			6 => "HM - Homing", 
			7 => "IP - Interpolated Position", 
			8 => "CSP - Cyclic Sync Position", 
			9 => "CSV - Cyclic Sync Velocity", 
			10 => "CST - Cyclic Sync Torque", 
			_ => "mode " + mode, 
		};
	}
}
