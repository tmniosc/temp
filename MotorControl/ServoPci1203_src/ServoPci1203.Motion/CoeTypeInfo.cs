using System;
using System.Globalization;

namespace ServoPci1203.Motion;

public static class CoeTypeInfo
{
	public static int SizeOf(CoeType t)
	{
		switch (t)
		{
		case CoeType.I8:
		case CoeType.U8:
			return 1;
		case CoeType.I16:
		case CoeType.U16:
			return 2;
		case CoeType.I32:
		case CoeType.U32:
		case CoeType.F32:
			return 4;
		case CoeType.I64:
		case CoeType.U64:
		case CoeType.F64:
			return 8;
		default:
			throw new ArgumentOutOfRangeException("t");
		}
	}

	public static object Parse(CoeType t, string text)
	{
		if (text == null)
		{
			throw new ArgumentNullException("text");
		}
		text = text.Trim();
		if (text.Length == 0)
		{
			throw new FormatException("No value entered");
		}
		bool flag = text.StartsWith("0x", StringComparison.OrdinalIgnoreCase);
		string s = (flag ? text.Substring(2) : text);
		NumberStyles style = (flag ? NumberStyles.HexNumber : NumberStyles.Integer);
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		return t switch
		{
			CoeType.I8 => (object)sbyte.Parse(s, style, invariantCulture), 
			CoeType.U8 => byte.Parse(s, style, invariantCulture), 
			CoeType.I16 => short.Parse(s, style, invariantCulture), 
			CoeType.U16 => ushort.Parse(s, style, invariantCulture), 
			CoeType.I32 => int.Parse(s, style, invariantCulture), 
			CoeType.U32 => uint.Parse(s, style, invariantCulture), 
			CoeType.I64 => long.Parse(s, style, invariantCulture), 
			CoeType.U64 => ulong.Parse(s, style, invariantCulture), 
			CoeType.F32 => float.Parse(text, NumberStyles.Float, invariantCulture), 
			CoeType.F64 => double.Parse(text, NumberStyles.Float, invariantCulture), 
			_ => throw new ArgumentOutOfRangeException("t"), 
		};
	}

	public static string Format(CoeType t, object value)
	{
		if (value == null)
		{
			return string.Empty;
		}
		if (t == CoeType.F32 || t == CoeType.F64)
		{
			return Convert.ToString(value, CultureInfo.InvariantCulture);
		}
		int num = SizeOf(t) * 2;
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		if (t == CoeType.U64)
		{
			ulong num2 = Convert.ToUInt64(value, invariantCulture);
			return string.Format("{0}  (0x{1})", num2, num2.ToString("X" + num));
		}
		long num3 = Convert.ToInt64(value, invariantCulture);
		ulong num4 = (ulong)((SizeOf(t) == 8) ? (-1) : ((1L << SizeOf(t) * 8) - 1));
		return string.Format("{0}  (0x{1})", num3, ((ulong)num3 & num4).ToString("X" + num));
	}
}
