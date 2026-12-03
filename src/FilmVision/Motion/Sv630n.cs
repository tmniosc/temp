namespace FilmVision.Motion;

/// <summary>
/// What is known about the Inovance SV630N drive: its parameters as CoE objects, the DI functions homing needs,
/// the CiA 402 homing methods and how to read its statusword.
/// </summary>
public static class Sv630n
{
    public const uint InovanceVendorId = 0x00100000;
    /// <summary>23-bit encoder: one motor revolution, the PPU that makes one user unit one revolution.</summary>
    public const uint EncoderPulsesPerRevolution = 8388608;
    public const int DiCount = 5;

    // DI functions (H03): positive limit, negative limit, home switch
    public const ushort FunInPositiveLimit = 14;
    public const ushort FunInNegativeLimit = 15;
    public const ushort FunInHomeSwitch = 31;

    // 0x60FD digital inputs
    public const uint Di60FDNegLimit = 1;
    public const uint Di60FDPosLimit = 2;
    public const uint Di60FDHome = 4;

    public static string VendorName(uint vendorId) => vendorId == InovanceVendorId ? "Inovance" : $"0x{vendorId:X8}";

    /// <summary>Inovance maps parameter Hnn-mm to index 0x2000 + nn, subindex mm + 1 (H02-00 -> 0x2002:01).</summary>
    public static ushort IndexForParameterGroup(int group)
    {
        if (group < 0 || group > 255) throw new ArgumentOutOfRangeException(nameof(group), "Parameter group must be 0..255");
        return (ushort)(0x2000 + group);
    }

    public static ushort SubIndexForParameterOffset(int offset)
    {
        if (offset < 0 || offset > 254) throw new ArgumentOutOfRangeException(nameof(offset), "Parameter offset must be 0..254");
        return (ushort)(offset + 1);
    }

    /// <summary>Group H03 holds the DI setup: H03-(2n) the function of DIn, H03-(2n+1) its logic.</summary>
    public static ushort DiParameterIndex => IndexForParameterGroup(3);
    public static ushort DiFunctionSubIndex(int di) => SubIndexForParameterOffset(2 * CheckDi(di));
    public static ushort DiLogicSubIndex(int di) => SubIndexForParameterOffset(2 * CheckDi(di) + 1);

    private static int CheckDi(int di) => di is >= 1 and <= DiCount ? di : throw new ArgumentOutOfRangeException(nameof(di));

    public static string DiFunctionName(int function) => function switch
    {
        0 => " (none)",
        FunInPositiveLimit => " (P-OT, limit +)",
        FunInNegativeLimit => " (N-OT, limit -)",
        FunInHomeSwitch => " (Home switch)",
        _ => ""
    };

    public static List<CoeObject> CommonObjects() => new()
    {
        Obj(0x1000, 0x00, CoeType.U32, "Device type"),
        Obj(0x1018, 0x01, CoeType.U32, "Identity: Vendor ID"),
        Obj(0x1018, 0x02, CoeType.U32, "Identity: Product code"),
        Obj(0x1018, 0x03, CoeType.U32, "Identity: Revision"),
        Obj(0x1018, 0x04, CoeType.U32, "Identity: Serial number"),
        Obj(0x603F, 0x00, CoeType.U16, "Error code", true),
        Obj(0x6040, 0x00, CoeType.U16, "Controlword", true),
        Obj(0x6041, 0x00, CoeType.U16, "Statusword", true),
        Obj(0x6060, 0x00, CoeType.I8, "Modes of operation", true),
        Obj(0x6061, 0x00, CoeType.I8, "Modes of operation display", true),
        Obj(0x6062, 0x00, CoeType.I32, "Position demand value"),
        Obj(0x6064, 0x00, CoeType.I32, "Position actual value", true),
        Obj(0x6065, 0x00, CoeType.U32, "Following error window"),
        Obj(0x606C, 0x00, CoeType.I32, "Velocity actual value", true),
        Obj(0x6071, 0x00, CoeType.I16, "Target torque"),
        Obj(0x6072, 0x00, CoeType.U16, "Max torque"),
        Obj(0x6077, 0x00, CoeType.I16, "Torque actual value", true),
        Obj(0x607A, 0x00, CoeType.I32, "Target position", true),
        Obj(0x607C, 0x00, CoeType.I32, "Home offset"),
        Obj(0x607D, 0x01, CoeType.I32, "Software position limit: min"),
        Obj(0x607D, 0x02, CoeType.I32, "Software position limit: max"),
        Obj(0x6081, 0x00, CoeType.U32, "Profile velocity"),
        Obj(0x6083, 0x00, CoeType.U32, "Profile acceleration"),
        Obj(0x6084, 0x00, CoeType.U32, "Profile deceleration"),
        Obj(0x6085, 0x00, CoeType.U32, "Quick stop deceleration"),
        Obj(0x60FF, 0x00, CoeType.I32, "Target velocity"),
        Obj(0x60B8, 0x00, CoeType.U16, "Touch probe function"),
        Obj(0x60B9, 0x00, CoeType.U16, "Touch probe status"),
        Obj(0x60FD, 0x00, CoeType.U32, "Digital inputs", true),
        Obj(0x60FE, 0x01, CoeType.U32, "Digital outputs: physical outputs"),
        Obj(0x6098, 0x00, CoeType.I8, "Homing method"),
        Obj(0x6099, 0x01, CoeType.U32, "Homing speed: search switch"),
        Obj(0x6099, 0x02, CoeType.U32, "Homing speed: search zero"),
        Obj(0x609A, 0x00, CoeType.U32, "Homing acceleration"),
        Obj(0x6091, 0x01, CoeType.U32, "Gear ratio: motor revolutions"),
        Obj(0x6091, 0x02, CoeType.U32, "Gear ratio: shaft revolutions"),
        Obj(0x608F, 0x01, CoeType.U32, "Position encoder resolution: increments"),
        Obj(0x608F, 0x02, CoeType.U32, "Position encoder resolution: motor revolutions"),
        Obj(0x2002, 0x01, CoeType.U16, "H02-00  Control mode"),
        Obj(0x2002, 0x02, CoeType.U16, "H02-01"),
        Obj(0x2002, 0x03, CoeType.U16, "H02-02  Rotation direction"),
        Obj(0x200B, 0x01, CoeType.U16, "H0B-00  Actual motor speed (rpm)"),
        Obj(0x200B, 0x0C, CoeType.U16, "H0B-11  Actual torque (%)"),
        Obj(0x200B, 0x22, CoeType.U16, "H0B-33  Current fault code")
    };

    private static CoeObject Obj(ushort index, ushort sub, CoeType type, string name, bool mapped = false) =>
        new() { Index = index, SubIndex = sub, Type = type, Name = name, TypicallyMapped = mapped };

    public static List<KeyValuePair<int, string>> HomingMethods()
    {
        var list = new List<KeyValuePair<int, string>>();
        void Add(int n, string text) => list.Add(new KeyValuePair<int, string>(n, text));
        Add(1, "Negative limit switch, then index pulse (Z)");
        Add(2, "Positive limit switch, then index pulse (Z)");
        Add(3, "Home switch (positive), then index pulse (Z)");
        Add(4, "Home switch (positive), then index pulse (Z)");
        Add(5, "Home switch (negative), then index pulse (Z)");
        Add(6, "Home switch (negative), then index pulse (Z)");
        for (int n = 7; n <= 10; n++) Add(n, "Home switch + positive limit, then index pulse (Z)");
        for (int n = 11; n <= 14; n++) Add(n, "Home switch + negative limit, then index pulse (Z)");
        for (int n = 17; n <= 30; n++) Add(n, "Same as method " + (n - 16) + " without index pulse (Z)");
        Add(33, "Index pulse (Z), negative direction");
        Add(34, "Index pulse (Z), positive direction");
        Add(35, "Current position as home");
        Add(37, "Current position as home (servo on not required)");
        return list;
    }

    /// <summary>The CiA 402 state the statusword (0x6041) shows, and its flags.</summary>
    public static string DescribeStatusWord(ushort sw)
    {
        bool ready = (sw & 0x01) != 0;
        bool switchedOn = (sw & 0x02) != 0;
        bool enabled = (sw & 0x04) != 0;
        bool fault = (sw & 0x08) != 0;
        bool quickStopOff = (sw & 0x20) != 0;
        bool disabled = (sw & 0x40) != 0;
        string state =
            fault && enabled ? "Fault reaction active" :
            fault ? "Fault" :
            disabled ? "Switch on disabled" :
            enabled && !quickStopOff ? "Quick stop active" :
            enabled ? "Operation enabled" :
            switchedOn ? "Switched on" :
            ready ? "Ready to switch on" : "Not ready to switch on";
        var flags = new List<string>();
        if ((sw & 0x10) != 0) flags.Add("VoltageEnabled");
        if ((sw & 0x80) != 0) flags.Add("Warning");
        if ((sw & 0x200) != 0) flags.Add("Remote");
        if ((sw & 0x400) != 0) flags.Add("TargetReached");
        return flags.Count == 0 ? state : state + " | " + string.Join(", ", flags);
    }

    public static string OperationModeName(int mode) => mode switch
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
        _ => "mode " + mode
    };
}
