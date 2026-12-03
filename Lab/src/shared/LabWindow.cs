namespace LineCameraLab;

/// <summary>Where the lab keeps what it remembers. Its two parts, Teach and Inspect, go by the names they had as two
/// programs, "LabTeach" and "LabInspect": they name their automation pipes and the folders their settings live in.</summary>
public static class LabApp
{
    /// <summary>%LOCALAPPDATA%\LineCameraLab\&lt;part&gt;: settings.json, automation.json ("Lab": the window's own).</summary>
    public static string DataFolderOf(string part) => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LineCameraLab", part);

    /// <summary>%LOCALAPPDATA%\LineCameraLab\model.txt: the folder of the model Teach saved last, which Inspect's
    /// Load model opens.</summary>
    public static string CurrentModelFile => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LineCameraLab", "model.txt");

    /// <summary>The folder of the model Teach saved last, if it is still there.</summary>
    public static string? CurrentModel
    {
        get
        {
            try
            {
                string folder = File.ReadAllText(CurrentModelFile).Trim();
                return Directory.Exists(folder) ? folder : null;
            }
            catch (IOException) { return null; }
        }
        set
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(CurrentModelFile)!);
                File.WriteAllText(CurrentModelFile, value ?? "");
            }
            catch (IOException) { }
        }
    }
}

/// <summary>What the automation pipe needs from a part of the lab (Teach or Inspect).</summary>
public interface ILabWindow
{
    Form Window { get; }
    MapView Map { get; }
    PipelineView Pipeline { get; }
    bool Busy { get; }
    object State();
    Task OpenAsync(string path);
    IEnumerable<Control> AllControls();

    /// <summary>Its Python worker stopped and started again (the window's bar: Restart backend).</summary>
    Task RestartBackendAsync();

    /// <summary>A window's own command; returns at once, waitIdle waits for the work it starts.</summary>
    object? Do(string action, string? arg);
}
