using System.Diagnostics;
using System.IO;

namespace FilmVision.Core;

/// <summary>
/// One diagnostic log per day next to the executable: Debug\Debug_yyyyMMdd.txt.
/// Every method swallows its own errors so logging can never crash the application.
/// </summary>
public static class AppLog
{
    private static readonly object Lock = new();

    public static string Folder => Path.Combine(AppContext.BaseDirectory, "Debug");

    /// <summary>Raised on the calling thread for every line written (UI marshals it itself).</summary>
    public static event Action<string>? Written;

    public static void Info(string category, string message) => Write("INFO ", category, message);

    public static void Warn(string category, string message) => Write("WARN ", category, message);

    public static void Error(string category, string message, Exception? ex = null)
    {
        if (ex != null)
        {
            message += $" | {ex.GetType().Name}: {ex.Message}";
        }
        Write("ERROR", category, message);
    }

    private static void Write(string level, string category, string message)
    {
        string line = $"{DateTime.Now:HH:mm:ss.fff} [{level}] [{category,-6}] {message}";

        lock (Lock)
        {
            try
            {
                Directory.CreateDirectory(Folder);
                string file = Path.Combine(Folder, $"Debug_{DateTime.Now:yyyyMMdd}.txt");
                File.AppendAllText(file, line + Environment.NewLine);
            }
            catch
            {
                // Never let logging break the application.
            }
        }

        Debug.WriteLine(line);

        try { Written?.Invoke(line); } catch { }
    }

    /// <summary>Delete log files older than the given number of days.</summary>
    public static void Cleanup(int keepDays = 60)
    {
        try
        {
            if (!Directory.Exists(Folder)) return;
            foreach (string file in Directory.GetFiles(Folder, "Debug_*.txt"))
            {
                if (File.GetLastWriteTime(file) < DateTime.Now.AddDays(-keepDays))
                {
                    File.Delete(file);
                }
            }
        }
        catch
        {
        }
    }
}
