using System.Text.Json;

namespace LineCameraLab;

/// <summary>
/// What was chosen in the UI, kept between runs in %LOCALAPPDATA%\LineCameraLab\LabTeach\settings.json: the picture, the
/// merge, the pipeline stage shown, the grouping, the region picked, the films, the model folder and the window. The next start loads them
/// back and splits the same picture again. A missing or broken file just gives the defaults.
/// </summary>
public sealed class TeachSettings
{
    public string? Picture { get; set; }
    public string Mode { get; set; } = "fixed";
    public int Merge { get; set; } = 10;
    public int MergeY { get; set; } = 10;
    public double Alpha { get; set; } = 0.5;
    public double AlphaY { get; set; } = 0.5;
    public double Eps { get; set; } = 0.5;                  // the DBSCAN merge: eps across, in Graph α's scale
    public double EpsY { get; set; } = 0.5;
    public int MinSamples { get; set; } = 3;                // the pieces (itself counted) a core needs within eps
    public int Stage { get; set; } = 2;
    public double Similarity { get; set; } = 0.5;
    public int Turns { get; set; } = 1;
    public string Model { get; set; } = "small";            // DINOv2 "small" or "base", or "fourier"
    public string Method { get; set; } = "linkage";         // "linkage", "hdbscan" or "affinity"
    public int MinSize { get; set; } = 2;
    public double Preference { get; set; } = 0.5;
    public int AlwaysLack { get; set; } = 10;               // InkAlways: InkProb >= 255 - this is certain ink
    public int EverLevel { get; set; } = 6;                 // InkProb from which ink is allowed (InkEver)
    public double ThinCore { get; set; } = 1.5;             // px: a stroke this thin is kept whole in InkAlways
    public int Picked { get; set; } = -1;
    public string[]? Films { get; set; }                     // films 2..n
    public string? ModelFolder { get; set; }                 // where the model was saved last

    private static readonly string FilePath = Path.Combine(
        LabApp.DataFolderOf(TeachForm.Part), "settings.json");

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static TeachSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<TeachSettings>(File.ReadAllText(FilePath), Options) ?? new TeachSettings();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
        return new TeachSettings();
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
