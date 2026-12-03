using System.IO;

namespace FilmVision.Core;

/// <summary>
/// Raw I/O polling trace for diagnosing "the encoder value stops": one CSV row per fast poll in
/// &lt;exe&gt;\Debug\IoTrace_yyyyMMdd.csv. It records what was actually read (or failed to read) from
/// the camera, how long the poll took and the SDK error code, so a frozen value can be told apart
/// from a failed read, a stuck poll loop or an encoder that really stopped.
/// </summary>
public static class IoTrace
{
    private static readonly object Lock = new();
    private const string Header =
        "time,state,grabbing,counter_ok,counter,counts_per_s,mm_per_s,trig_rate_hz,line_rate_hz,line0,line1,line3,line4,status_all,poll_ms,last_read_code,note";

    public static bool Enabled { get; set; } = true;

    public static string FilePath => Path.Combine(AppLog.Folder, $"IoTrace_{DateTime.Now:yyyyMMdd}.csv");

    public static void Write(string state, bool grabbing, bool counterOk, long counter, double countsPerSecond, double mmPerSecond,
        long trigRate, long lineRate, string line0, string line1, string line3, string line4, long statusAll, double pollMs, int lastReadCode, string note)
    {
        if (!Enabled) return;
        string row = string.Join(",",
            DateTime.Now.ToString("HH:mm:ss.fff"), state, grabbing ? 1 : 0, counterOk ? 1 : 0, counter,
            countsPerSecond.ToString("F1", System.Globalization.CultureInfo.InvariantCulture),
            mmPerSecond.ToString("F2", System.Globalization.CultureInfo.InvariantCulture),
            trigRate, lineRate, line0, line1, line3, line4, "0x" + statusAll.ToString("X"),
            pollMs.ToString("F0", System.Globalization.CultureInfo.InvariantCulture),
            "0x" + lastReadCode.ToString("X8"), note.Replace(',', ';'));

        lock (Lock)
        {
            try
            {
                Directory.CreateDirectory(AppLog.Folder);
                string path = FilePath;
                bool isNew = !File.Exists(path);
                using var writer = new StreamWriter(path, append: true);
                if (isNew) writer.WriteLine(Header);
                writer.WriteLine(row);
            }
            catch
            {
                // Tracing must never break the application.
            }
        }
    }

    /// <summary>Delete trace files older than the given number of days.</summary>
    public static void Cleanup(int keepDays = 7)
    {
        try
        {
            if (!Directory.Exists(AppLog.Folder)) return;
            foreach (string file in Directory.GetFiles(AppLog.Folder, "IoTrace_*.csv"))
            {
                if (File.GetLastWriteTime(file) < DateTime.Now.AddDays(-keepDays)) File.Delete(file);
            }
        }
        catch
        {
        }
    }
}
