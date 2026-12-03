using System.Text.Json;

namespace LineCameraLab;

/// <summary>
/// What was chosen in Inspect, kept between runs in %LOCALAPPDATA%\LineCameraLab\LabInspect\settings.json: the
/// model, the test case or frame, the pipeline stage shown and the window. The next start opens them
/// again. A missing or broken file just gives the defaults.
/// </summary>
public sealed class InspectSettings
{
    public string? Model { get; set; }                      // a model folder saved by Teach
    public string? Frame { get; set; }                      // the frame file inspected last
    public int Stage { get; set; }

    private static readonly string FilePath = Path.Combine(LabApp.DataFolderOf(InspectForm.Part), "settings.json");

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static InspectSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<InspectSettings>(File.ReadAllText(FilePath), Options) ?? new InspectSettings();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
        return new InspectSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Options));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }   // not saved: next run starts fresh
    }
}
