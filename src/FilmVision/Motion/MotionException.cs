using System.Text;
using Advantech.Motion;

namespace FilmVision.Motion;

/// <summary>A Common Motion call that returned an error code, with the driver's own words for it.</summary>
public sealed class MotionException : Exception
{
    /// <summary>Returned when the card does not know a property (PAR_AxCiA402Home* on some firmware).</summary>
    public const uint PropertyNotSupported = 0x8000000A;

    public uint Code { get; }
    public string Operation { get; }

    public MotionException(uint code, string operation) : base(Describe(code, operation))
    {
        Code = code;
        Operation = operation;
    }

    /// <summary>Throws when a Common Motion call did not return 0.</summary>
    public static void Check(uint result, string operation)
    {
        if (result != 0) throw new MotionException(result, operation);
    }

    public static string CodeText(uint code)
    {
        var sb = new StringBuilder(256);
        string text = Advantech.Motion.Motion.mAcm_GetErrorMessage(code, sb, (uint)sb.Capacity) ? sb.ToString().Trim() : "";
        if (text.Length > 0) return text;
        return Enum.IsDefined(typeof(ErrorCode), code) ? ((ErrorCode)code).ToString() : "(no description from driver)";
    }

    private static string Describe(uint code, string operation) =>
        string.Format("{0} failed - error 0x{1:X8} ({1}): {2}", operation, code, CodeText(code));
}
