using System.IO;
using System.Globalization;

namespace FilmVision.Motion;

/// <summary>
/// The PPU that makes one user unit one millimetre, per axis, measured by moving the axis and measuring the real
/// travel. Kept in &lt;exe&gt;\Settings\axis-units.txt as "SlaveID 1 (sub 0)|485444|1000" (key|PPU|denominator),
/// the format ServoPci1203 writes, and applied every time the axis is opened.
/// </summary>
public static class AxisCalibration
{
    public static string FilePath => Path.Combine(Util.AppPaths.SettingsDirectory, "axis-units.txt");

    /// <summary>PPU and its denominator by the axis' <see cref="ServoAxis.OpenedAs"/>.</summary>
    public static Dictionary<string, (uint Ppu, uint Denominator)> Load()
    {
        var map = new Dictionary<string, (uint, uint)>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(FilePath)) return map;
        foreach (string line in File.ReadAllLines(FilePath))
        {
            string[] parts = line.Split('|');
            if (parts.Length == 3
                && uint.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out uint ppu)
                && uint.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out uint den)
                && ppu != 0 && den != 0)
            {
                map[parts[0].Trim()] = (ppu, den);
            }
        }
        return map;
    }

    public static bool TryGet(string axisKey, out uint ppu, out uint denominator)
    {
        bool found = Load().TryGetValue(axisKey, out (uint Ppu, uint Denominator) value);
        (ppu, denominator) = value;
        return found;
    }

    public static void Save(string axisKey, uint ppu, uint denominator)
    {
        Dictionary<string, (uint Ppu, uint Denominator)> map = Load();
        map[axisKey] = (ppu, denominator);
        File.WriteAllLines(FilePath, map.Select(kv => string.Format(CultureInfo.InvariantCulture, "{0}|{1}|{2}", kv.Key, kv.Value.Ppu, kv.Value.Denominator)));
    }

    /// <summary>
    /// Pulses per millimetre as a PPU over 1, 10, 100, 1000 or 10000: the smallest denominator that keeps it to
    /// one part in a million.
    /// </summary>
    public static (uint Ppu, uint Denominator) ChoosePpu(double pulsesPerMm)
    {
        uint ppu = 0, den = 1;
        foreach (uint d in new uint[] { 1, 10, 100, 1000, 10000 })
        {
            double scaled = Math.Round(pulsesPerMm * d);
            if (scaled < 1 || scaled > uint.MaxValue) break;
            ppu = (uint)scaled;
            den = d;
            if (Math.Abs(scaled / d - pulsesPerMm) / pulsesPerMm < 1e-6) break;
        }
        if (ppu == 0) throw new InvalidOperationException($"Result is out of range for PPU ({pulsesPerMm} pulse/mm)");
        return (ppu, den);
    }
}
