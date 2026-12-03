using System.Text.Json;

namespace LineCameraLab;

/// <summary>What a group's regions are allowed to do (RoiLimits): tolerance and smallest defect (px), the thinnest
/// defect (px), the smallest match score, the ink ratio range.</summary>
public sealed record GroupLimits(double Tolerance, int MinArea, int MinThickness, double MatchMin, double InkMin, double InkMax)
{
    public static readonly GroupLimits Default = new(2.0, 24, 2, 0.55, 0.80, 1.20);

    public override string ToString() =>
        $"tolerance {Tolerance:0.#} px, defects from {MinArea} px and {MinThickness} px thick, match {MatchMin:0.00}, ink {InkMin:0.00}-{InkMax:0.00}";

    /// <summary>The groups of a saved model as its model.json holds them: each group, how many regions, the limits
    /// of its first region (a group's regions all take the same). Empty when there is no model there.</summary>
    public static List<(int Group, int Regions, GroupLimits Limits)> OfModel(string? folder)
    {
        var groups = new SortedDictionary<int, (int Regions, GroupLimits Limits)>();
        if (folder is null || !File.Exists(Path.Combine(folder, "model.json"))) return new();
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "model.json")));
            foreach (var roi in doc.RootElement.GetProperty("rois").EnumerateArray())
            {
                int g = roi.TryGetProperty("group", out var gp) && gp.ValueKind == JsonValueKind.Number ? gp.GetInt32() : 0;
                if (groups.TryGetValue(g, out var had)) { groups[g] = (had.Regions + 1, had.Limits); continue; }
                var l = roi.GetProperty("limits");
                double D(string name, double or) => l.TryGetProperty(name, out var v) ? v.GetDouble() : or;
                groups[g] = (1, new GroupLimits(D("tolerance_px", Default.Tolerance), (int)D("min_defect_area_px", Default.MinArea),
                    (int)D("min_defect_thickness_px", Default.MinThickness), D("match_score_min", Default.MatchMin),
                    D("ink_ratio_min", Default.InkMin), D("ink_ratio_max", Default.InkMax)));
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or KeyNotFoundException or InvalidOperationException) { return new(); }
        return groups.Select(p => (p.Key, p.Value.Regions, p.Value.Limits)).ToList();
    }
}
