using System.Globalization;

namespace FilmVision.Motion;

/// <summary>Data type of a CANopen-over-EtherCAT object, as read and written through SDO / PDO.</summary>
public enum CoeType { I8, U8, I16, U16, I32, U32, I64, U64, F32, F64 }

/// <summary>A known object of the drive (index:subindex), offered as a preset on the SDO / PDO tab.</summary>
public sealed class CoeObject
{
    public ushort Index { get; init; }
    public ushort SubIndex { get; init; }
    public CoeType Type { get; init; }
    public string Name { get; init; } = "";
    /// <summary>Usually in the process data, so it can also be read as PDO.</summary>
    public bool TypicallyMapped { get; init; }

    public override string ToString() => $"0x{Index:X4}:{SubIndex:X2}  {Name}  [{Type}]";
}

public static class CoeTypeInfo
{
    public static int SizeOf(CoeType t) => t switch
    {
        CoeType.I8 or CoeType.U8 => 1,
        CoeType.I16 or CoeType.U16 => 2,
        CoeType.I32 or CoeType.U32 or CoeType.F32 => 4,
        _ => 8
    };

    /// <summary>A value typed by the operator: decimal, or hex with 0x in front.</summary>
    public static object Parse(CoeType t, string text)
    {
        text = text.Trim();
        if (text.Length == 0) throw new FormatException("No value entered");
        bool hex = text.StartsWith("0x", StringComparison.OrdinalIgnoreCase);
        string s = hex ? text[2..] : text;
        NumberStyles style = hex ? NumberStyles.HexNumber : NumberStyles.Integer;
        CultureInfo ci = CultureInfo.InvariantCulture;
        return t switch
        {
            CoeType.I8 => sbyte.Parse(s, style, ci),
            CoeType.U8 => byte.Parse(s, style, ci),
            CoeType.I16 => short.Parse(s, style, ci),
            CoeType.U16 => ushort.Parse(s, style, ci),
            CoeType.I32 => int.Parse(s, style, ci),
            CoeType.U32 => uint.Parse(s, style, ci),
            CoeType.I64 => long.Parse(s, style, ci),
            CoeType.U64 => ulong.Parse(s, style, ci),
            CoeType.F32 => float.Parse(text, NumberStyles.Float, ci),
            _ => (object)double.Parse(text, NumberStyles.Float, ci)
        };
    }

    /// <summary>The value in decimal and in hex of the type's own width: "-1  (0xFFFF)".</summary>
    public static string Format(CoeType t, object? value)
    {
        if (value == null) return "";
        CultureInfo ci = CultureInfo.InvariantCulture;
        if (t is CoeType.F32 or CoeType.F64) return Convert.ToString(value, ci) ?? "";
        string digits = "X" + SizeOf(t) * 2;
        if (t == CoeType.U64)
        {
            ulong u = Convert.ToUInt64(value, ci);
            return $"{u}  (0x{u.ToString(digits)})";
        }
        long v = Convert.ToInt64(value, ci);
        ulong mask = SizeOf(t) == 8 ? ulong.MaxValue : (1UL << (SizeOf(t) * 8)) - 1;
        return $"{v}  (0x{((ulong)v & mask).ToString(digits)})";
    }
}
