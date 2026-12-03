using System.IO;
using System.Text.Json;
using FilmVision.Core;
using FilmVision.Devices;

namespace FilmVision.Models;

/// <summary>
/// The complete camera setup that must be restored every time the camera connects:
/// image format, exposure / gain, colour and shading switches, and which triggers are in use.
/// Saved as &lt;exe&gt;\Settings\camera_profile.json by "Save Camera Settings" on the Device page.
/// </summary>
public class CameraProfile
{
    // ---- Image format ----
    public string PixelFormat { get; set; } = "BayerRG8";
    public long Width { get; set; } = 8192;
    public long OffsetX { get; set; }
    public long Height { get; set; } = 1024;
    public bool ReverseX { get; set; }
    public bool ReverseScanDirection { get; set; }
    public double LineRateRatio { get; set; } = 1.0;

    // ---- Acquisition ----
    public long AcquisitionLineRate { get; set; } = 500;
    public bool AcquisitionLineRateEnable { get; set; } = true;
    public double ExposureTimeUs { get; set; } = 300;
    /// <summary>Empty = leave the camera's current analog gain.</summary>
    public string PreampGain { get; set; } = "";
    public bool DigitalShiftEnable { get; set; }
    public double DigitalShift { get; set; }

    // ---- Colour / shading ----
    public bool UserFlatFieldCorrection { get; set; }
    /// <summary>White balance ratios (1024 = 1.0). 0 = not captured, leave the camera values.</summary>
    public long BalanceRatioRed { get; set; }
    public long BalanceRatioGreen { get; set; }
    public long BalanceRatioBlue { get; set; }

    // ---- Triggers ----
    /// <summary>Line trigger from the encoder (rows are captured only while the belt moves).</summary>
    public bool EncoderLineTrigger { get; set; }
    /// <summary>Frame trigger from the photo sensor (a frame starts only when a product is detected).</summary>
    public bool SensorFrameTrigger { get; set; }

    /// <summary>One-shot: after the next successful apply also store everything in the camera's UserSet1.</summary>
    public bool SaveToUserSetOnApply { get; set; }

    public DateTime Saved { get; set; } = DateTime.Now;
}

/// <summary>Capture / save / load / apply of the camera profile.</summary>
public static class CameraProfileStore
{
    private const string Cat = "PROFIL";
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static string FilePath => Path.Combine(AppContext.BaseDirectory, "Settings", "camera_profile.json");

    public static bool Exists => File.Exists(FilePath);

    public static CameraProfile? Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return null;
            return JsonSerializer.Deserialize<CameraProfile>(File.ReadAllText(FilePath));
        }
        catch (Exception ex)
        {
            AppLog.Error(Cat, "Camera profile could not be read", ex);
            return null;
        }
    }

    public static bool Save(CameraProfile profile, out string error)
    {
        error = "";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            profile.Saved = DateTime.Now;
            File.WriteAllText(FilePath, JsonSerializer.Serialize(profile, JsonOptions));
            AppLog.Info(Cat, "Camera profile saved: " + FilePath);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            AppLog.Error(Cat, "Camera profile save failed", ex);
            return false;
        }
    }

    /// <summary>Read the live camera into a profile.</summary>
    public static CameraProfile Capture(LineScanCamera cam)
    {
        var p = new CameraProfile();

        if (cam.TryGetEnum("PixelFormat", out string pixelFormat, out _)) p.PixelFormat = pixelFormat;
        if (cam.TryGetInt("Width", out long width)) p.Width = width;
        if (cam.TryGetInt("OffsetX", out long offsetX)) p.OffsetX = offsetX;
        if (cam.TryGetInt("Height", out long height)) p.Height = height;
        if (cam.TryGetBool("ReverseX", out bool reverseX)) p.ReverseX = reverseX;
        if (cam.TryGetBool("ReverseScanDirection", out bool reverseScan)) p.ReverseScanDirection = reverseScan;
        if (cam.TryGetFloat("LineRateRatio", out float ratio)) p.LineRateRatio = ratio;

        if (cam.TryGetInt("AcquisitionLineRate", out long lineRate)) p.AcquisitionLineRate = lineRate;
        if (cam.TryGetBool("AcquisitionLineRateEnable", out bool lineRateEnable)) p.AcquisitionLineRateEnable = lineRateEnable;
        if (cam.TryGetFloat("ExposureTime", out float exposure)) p.ExposureTimeUs = exposure;
        if (cam.TryGetEnum("PreampGain", out string gain, out _)) p.PreampGain = gain;
        if (cam.TryGetBool("DigitalShiftEnable", out bool shiftEnable)) p.DigitalShiftEnable = shiftEnable;
        if (cam.TryGetFloat("DigitalShift", out float shift)) p.DigitalShift = shift;

        if (cam.TryGetBool("UserFlatFieldCorrection", out bool ffc)) p.UserFlatFieldCorrection = ffc;
        p.BalanceRatioRed = ReadBalance(cam, "Red");
        p.BalanceRatioGreen = ReadBalance(cam, "Green");
        p.BalanceRatioBlue = ReadBalance(cam, "Blue");

        p.EncoderLineTrigger = cam.SetEnumQuiet("TriggerSelector", "LineStart")
                               && cam.TryGetEnum("TriggerMode", out string lineMode, out _) && lineMode == "On";
        p.SensorFrameTrigger = cam.SetEnumQuiet("TriggerSelector", "FrameBurstStart")
                               && cam.TryGetEnum("TriggerMode", out string frameMode, out _) && frameMode == "On";
        return p;
    }

    private static long ReadBalance(LineScanCamera cam, string channel)
    {
        return cam.SetEnumQuiet("BalanceRatioSelector", channel) && cam.TryGetInt("BalanceRatio", out long value) ? value : 0;
    }

    /// <summary>
    /// Write the profile to the camera. Image format first (those nodes are locked while grabbing, so grabbing is
    /// stopped and restarted), then exposure / gain / colour, then the triggers through <see cref="ConveyorIo"/>
    /// with the machine's encoder / sensor description. Returns what could not be applied.
    /// </summary>
    public static List<string> Apply(LineScanCamera cam, CameraProfile p, ConveyorIoConfig io)
    {
        var errors = new List<string>();
        if (!cam.IsConnected)
        {
            errors.Add("Camera is not connected");
            return errors;
        }

        bool wasGrabbing = cam.IsGrabbing;
        cam.StopGrab();
        ConveyorIo.LiveViewActive = false;
        ConveyorIo.ManualTriggerActive = false;                          // the sensor starts frames again

        // ---- image format
        if (!string.IsNullOrWhiteSpace(p.PixelFormat)) Check(cam.SetEnumFuzzy("PixelFormat", p.PixelFormat), "PixelFormat=" + p.PixelFormat, cam, errors);
        cam.SetInt("OffsetX", 0);
        Check(cam.SetInt("Width", p.Width), "Width", cam, errors);
        Check(cam.SetInt("OffsetX", p.OffsetX), "OffsetX", cam, errors);
        Check(cam.SetHeight(p.Height), "Height", cam, errors);
        if (cam.TryGetBool("ReverseX", out _)) Optional(cam.SetBool("ReverseX", p.ReverseX), "ReverseX", cam);
        Check(cam.SetBool("ReverseScanDirection", p.ReverseScanDirection), "ReverseScanDirection", cam, errors);
        Optional(cam.SetFloat("LineRateRatio", (float)p.LineRateRatio), "LineRateRatio", cam);

        // ---- acquisition
        Check(cam.SetEnumFuzzy("ExposureAuto", "Off"), "ExposureAuto=Off", cam, errors);
        Check(cam.SetFloat("ExposureTime", (float)p.ExposureTimeUs), "ExposureTime", cam, errors);
        if (!string.IsNullOrWhiteSpace(p.PreampGain)) Check(cam.SetEnumFuzzy("PreampGain", p.PreampGain), "PreampGain=" + p.PreampGain, cam, errors);
        Check(cam.SetBool("DigitalShiftEnable", p.DigitalShiftEnable), "DigitalShiftEnable", cam, errors);
        if (p.DigitalShiftEnable) Check(cam.SetFloat("DigitalShift", (float)p.DigitalShift), "DigitalShift", cam, errors);
        Check(cam.SetInt("AcquisitionLineRate", p.AcquisitionLineRate), "AcquisitionLineRate", cam, errors);
        Check(cam.SetBool("AcquisitionLineRateEnable", p.AcquisitionLineRateEnable), "AcquisitionLineRateEnable", cam, errors);

        // ---- colour / shading
        Optional(cam.SetBool("UserFlatFieldCorrection", p.UserFlatFieldCorrection), "UserFlatFieldCorrection", cam);
        if (p.BalanceRatioRed > 0 && p.BalanceRatioGreen > 0 && p.BalanceRatioBlue > 0)
        {
            Optional(cam.SetEnumFuzzy("BalanceWhiteAuto", "Off"), "BalanceWhiteAuto=Off", cam);
            WriteBalance(cam, "Red", p.BalanceRatioRed);
            WriteBalance(cam, "Green", p.BalanceRatioGreen);
            WriteBalance(cam, "Blue", p.BalanceRatioBlue);
        }

        // ---- triggers: encoder first (the sensor's line-based delay needs the line trigger to be on)
        if (p.EncoderLineTrigger)
        {
            errors.AddRange(ConveyorIo.ApplyEncoderLineTrigger(cam, io, out string encoderSummary));
            AppLog.Info(Cat, "Encoder: " + encoderSummary);
        }
        else
        {
            Check(cam.SetTrigger("LineStart", "Off", null), "Line trigger off", cam, errors);
        }

        if (!io.UseSensor)
        {
            // No photo sensor: a frame starts only when Capture is pressed (Manual page), never by itself.
            errors.AddRange(ConveyorIo.ApplyManualFrameTrigger(cam, io));
            AppLog.Info(Cat, "No sensor: a frame starts when Capture is pressed (Manual page)");
        }
        else if (p.SensorFrameTrigger)
        {
            errors.AddRange(ConveyorIo.ApplySensorFrameTrigger(cam, io, out string sensorSummary));
            AppLog.Info(Cat, "Sensor: " + sensorSummary);
        }
        else
        {
            Check(cam.SetTrigger("FrameBurstStart", "Off", null), "Frame trigger off", cam, errors);
            cam.ProductMode = false;
        }

        if (wasGrabbing) cam.StartGrab();

        AppLog.Info(Cat, errors.Count == 0
            ? "Camera profile applied"
            : $"Camera profile applied with {errors.Count} error(s): {string.Join(" | ", errors)}");
        return errors;
    }

    /// <summary>Store the current camera state in UserSet1 and make it the power-on default.</summary>
    public static bool SaveToUserSet(LineScanCamera cam)
    {
        bool ok = cam.SetEnumFuzzy("UserSetSelector", "UserSet1") && cam.Execute("UserSetSave") && cam.SetEnumFuzzy("UserSetDefault", "UserSet1");
        AppLog.Info(Cat, ok ? "Saved to camera UserSet1 (power-on default)" : "UserSet1 save failed: " + cam.LastError);
        return ok;
    }

    /// <summary>
    /// Called on the connect thread right after the camera opens and before grabbing starts:
    /// restores the saved profile so the machine always comes up in the saved state.
    /// </summary>
    public static void ApplyOnConnect(LineScanCamera cam)
    {
        CameraProfile? profile = Load();
        if (profile == null)
        {
            AppLog.Info(Cat, "No saved camera profile - camera keeps its own settings");
            return;
        }

        List<string> errors = Apply(cam, profile, AppSettings.Current.Io);
        if (errors.Count == 0 && profile.SaveToUserSetOnApply)
        {
            if (SaveToUserSet(cam))
            {
                profile.SaveToUserSetOnApply = false;
                Save(profile, out _);
            }
        }
    }

    private static void WriteBalance(LineScanCamera cam, string channel, long value)
    {
        if (!(cam.SetEnumQuiet("BalanceRatioSelector", channel) && cam.SetInt("BalanceRatio", value)))
        {
            AppLog.Warn(Cat, $"BalanceRatio {channel} not applied: {cam.LastError}");
        }
    }

    private static void Check(bool ok, string what, LineScanCamera cam, List<string> errors)
    {
        if (!ok) errors.Add($"{what}: {cam.LastError}");
    }

    private static void Optional(bool ok, string what, LineScanCamera cam)
    {
        if (!ok) AppLog.Warn(Cat, $"{what} not applied (optional): {cam.LastError}");
    }
}
