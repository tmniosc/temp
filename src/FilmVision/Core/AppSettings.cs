using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FilmVision.Core;

/// <summary>Machine-side hardware description: encoder on the belt and the photo sensor at the scan line.</summary>
public class ConveyorIoConfig
{
    // ---- Encoder (Kübler 8.KIS40.1362.1000: RS422, 5 V, 1000 ppr) on Line1 (A) / Line3 (B) ----
    public double EncoderPulsesPerRev { get; set; } = 1000;
    /// <summary>Belt travel per encoder shaft revolution: measuring-wheel or roller circumference (mm).</summary>
    public double EncoderMmPerRev { get; set; } = 200;
    /// <summary>Camera counts per encoder pulse (1 = one count per A period, 4 = every A/B edge). Verified by the Measure function.</summary>
    public double EncoderCountsPerPulse { get; set; } = 1;
    /// <summary>Measured mm per camera count from the Measure function. 0 = derive from the values above.</summary>
    public double EncoderMmPerCountMeasured { get; set; }
    /// <summary>
    /// The share of the lines per count set that the camera really makes (measured: 7.00 set gave 5.22 - 5.29, 0.75;
    /// the "0.75 lines-per-count factor" of the Line Scanner camera layer). The converter is set to the lines wanted
    /// divided by it, so a line is one Pixel Size of belt; 1 = the camera makes what it is set to.
    /// </summary>
    public double EncoderLineFactor { get; set; } = 0.75;
    public bool EncoderForwardOnly { get; set; } = true;
    /// <summary>
    /// Bench mode: line trigger straight from Encoder Module Out (1 line per count), skipping the frequency
    /// converter. The converter's multiplier needs at least 10 Hz input, which a hand-turned shaft never reaches.
    /// </summary>
    public bool EncoderDirectBench { get; set; }
    /// <summary>Camera line carrying encoder channel A (Line0 / Line1 / Line3 / Line4).</summary>
    public string EncoderLineA { get; set; } = "Line1";
    /// <summary>Camera line carrying encoder channel B.</summary>
    public string EncoderLineB { get; set; } = "Line3";

    /// <summary>
    /// False = the encoder is not wired or not wanted (user request 2026-10-14): the camera makes the lines
    /// itself at <see cref="InternalLineRateHz"/>, nothing watches the belt, and a standing belt neither
    /// aborts a capture nor reads as BELT STOPPED. The scale along the belt is then whatever the belt speed
    /// happens to be, so it is a bring-up / test mode rather than a production setting.
    /// </summary>
    public bool UseEncoder { get; set; } = true;

    /// <summary>Camera internal line rate (Hz) used while <see cref="UseEncoder"/> is false.</summary>
    public long InternalLineRateHz => Math.Max(1, (long)Math.Round(BeltSpeedMmS / Math.Max(1e-6, PixelSizeMm)));

    /// <summary>
    /// Belt speed (mm/s) while <see cref="UseEncoder"/> is false: the camera's own line rate is Belt Speed / Pixel Size,
    /// so a line is still one Pixel Size of film and the picture (live view too) is to scale at that speed.
    /// </summary>
    public double BeltSpeedMmS { get; set; } = 50;

    // ---- Photo sensor (no-resistor wiring: idle High, product = Low) ----
    /// <summary>
    /// False: no photo sensor. A frame starts only when Capture (Manual page) is pressed - Manual trigger - and the
    /// sensor line is not listened to (an open input floats and would start frames at random).
    /// </summary>
    public bool UseSensor { get; set; } = true;

    /// <summary>
    /// True: every time the camera connects (the program starting, Reconnect) it is left in FREE RUN - no sensor, no
    /// Capture, frames one after another - after the saved setup is applied; Apply To Camera puts the mode above back.
    /// False: it starts in the mode set above (sensor, or the Capture button).
    /// </summary>
    public bool StartInFreeRun { get; set; } = true;

    /// <summary>Camera line the photo sensor output is wired to. A 24 V PNP sensor is only allowed on Line0 / Line4.</summary>
    public string SensorLine { get; set; } = "Line0";
    /// <summary>NPN (output to line +) or PNP (output to line -).</summary>
    public string SensorType { get; set; } = "NPN";
    /// <summary>Edge = fixed Height per product; Level = frame lasts while the sensor sees the product.</summary>
    public string SensorMode { get; set; } = "Level";
    /// <summary>Line level while a product is in front of the sensor: false = LOW (NPN no-resistor wiring), true = HIGH.</summary>
    public bool SensorActiveHigh { get; set; }
    /// <summary>
    /// Time from the sensor signal to the first captured line, in milliseconds (the sensor sits before the scan
    /// line). 0 = the frame starts when the sensor fires. Time based, so it is valid for one belt speed.
    /// </summary>
    public double SensorDelayMs { get; set; }

    /// <summary>
    /// Abort the running capture when the belt has not moved for this many seconds (partial frame discarded,
    /// camera re-armed). 0 = never abort: the capture just waits and continues when the belt moves again.
    /// </summary>
    public double BeltStopAbortSeconds { get; set; } = 2.0;

    // ---- Product / optics ----
    public double PixelSizeMm { get; set; } = 0.035;
    public double ProductLengthMm { get; set; } = 350;
    public double HeightMarginPercent { get; set; } = 5;


    /// <summary>Effective mm per camera count: the measured value wins over the mechanical estimate.</summary>
    [JsonIgnore]
    public double MmPerCount => EncoderMmPerCountMeasured > 0
        ? EncoderMmPerCountMeasured
        : EncoderMath.MmPerCount(EncoderMmPerRev, EncoderPulsesPerRev, EncoderCountsPerPulse);
}

/// <summary>Print inspection settings that stay with the station rather than with a model.</summary>
public class VisionConfig
{
    /// <summary>Model loaded automatically at program start.</summary>
    public string LastModelName { get; set; } = "";

    /// <summary>Inspect every film frame as soon as it arrives.</summary>
    public bool AutoInspect { get; set; } = true;

    /// <summary>Append one row per inspected film to Results\yyyyMMdd\inspection_log.csv.</summary>
    public bool AppendCsvLog { get; set; } = true;

    /// <summary>Write the picture of every failed film to Images\yyyyMMdd (one frame is large, so it is off by default).</summary>
    public bool SaveFailImages { get; set; }

    /// <summary>
    /// How many regions are judged at once (<see cref="Inspection.PrintInspector.Threads"/>): 0 = every core but one
    /// (the one left keeps the camera's frames and the screen going), 1 = one by one as before 1.4.35, N = N at once.
    /// </summary>
    public int InspectionThreads { get; set; }

    /// <summary>
    /// Flip every raw picture on the screen left to right. The film passes the scan line one way round only,
    /// so without it the print reads backwards. Picture only: nothing measured changes.
    /// </summary>
    public bool ModelViewMirrored { get; set; }

    /// <summary>
    /// Quarter turns CLOCKWISE given to every raw picture on the screen AFTER the mirror, 0 to 3, set on the
    /// Device page through the View Rotation dialog. Picture only.
    /// </summary>
    public int ViewRotationQuarters { get; set; }
}

/// <summary>The servo system: the PCI-1203 EtherCAT card and the four SV630N drives (X, Y, Z1, Z2).</summary>
public class ServoConfig
{
    /// <summary>EtherCAT ring the drives are on.</summary>
    public ushort Ring { get; set; }

    /// <summary>
    /// Open the card, start the ring and open every axis at program start; off = press Connect on the tab.
    /// The card serves one program at a time, so leave it off while ServoPci1203 or Motion Utility is in use.
    /// </summary>
    public bool AutoConnect { get; set; }

    /// <summary>Servo ON every axis once connected (ServoPci1203's AutoServoOn).</summary>
    public bool AutoServoOn { get; set; }
}

/// <summary>Application settings stored next to the executable: Settings\app.json.</summary>
public class AppSettings
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static string FilePath => Path.Combine(AppContext.BaseDirectory, "Settings", "app.json");

    public static AppSettings Current { get; private set; } = new();

    /// <summary>Serial number of the camera to connect to. Empty = first camera found.</summary>
    public string PreferredSerial { get; set; } = "";

    /// <summary>Folder where saved frames are written.</summary>
    public string SaveFolder { get; set; } = Path.Combine(AppContext.BaseDirectory, "Images");

    /// <summary>Start grabbing automatically as soon as the camera is opened.</summary>
    public bool AutoStartGrab { get; set; } = true;

    /// <summary>Apply Settings\camera_profile.json every time the camera connects (startup and reconnect).</summary>
    public bool AutoApplyProfile { get; set; } = true;

    /// <summary>Encoder / photo sensor hardware description.</summary>
    public ConveyorIoConfig Io { get; set; } = new();

    /// <summary>Print inspection settings.</summary>
    public VisionConfig Vision { get; set; } = new();

    /// <summary>servo system (Device page, Servo System tab).</summary>
    public ServoConfig Servo { get; set; } = new();

    public static void Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                AppSettings? loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath));
                if (loaded != null)
                {
                    Current = loaded;
                }
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("APP", "Settings load failed, defaults are used", ex);
            Current = new AppSettings();
        }

        if (string.IsNullOrWhiteSpace(Current.SaveFolder))
        {
            Current.SaveFolder = Path.Combine(AppContext.BaseDirectory, "Images");
        }

        Current.Io ??= new ConveyorIoConfig();
        Current.Vision ??= new VisionConfig();
        Current.Servo ??= new ServoConfig();
    }

    public static void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(Current, JsonOptions));
            AppLog.Info("APP", "Settings saved");
        }
        catch (Exception ex)
        {
            AppLog.Error("APP", "Settings save failed", ex);
        }
    }
}
