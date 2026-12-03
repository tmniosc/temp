using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace LineCameraLab;

public sealed class MissingModule
{
    public string Module { get; set; } = "";
    public string Package { get; set; } = "";
    public string Error { get; set; } = "";
}

public sealed class EnvReport
{
    public string Python { get; set; } = "";
    public string Executable { get; set; } = "";
    public MissingModule[] Missing { get; set; } = Array.Empty<MissingModule>();
}

/// <summary>
/// Runs backend\lab_check.py before the worker starts, so a missing package
/// shows up as a list the UI can offer to install rather than as a bare
/// "Python worker exited." once the first call fails.
/// </summary>
public static class PythonSetup
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public static async Task<EnvReport> CheckAsync(string pythonExe, string backendDir)
    {
        var (code, stdout, stderr) = await RunAsync(pythonExe, backendDir, null,
            TimeSpan.FromSeconds(60), Path.Combine(backendDir, "lab_check.py"));

        // lab_check.py prints a single JSON line; anything else means Python itself
        // did not run it (the Windows Store stub, a broken install, ...)
        string? line = stdout.Split('\n').Select(l => l.Trim()).LastOrDefault(l => l.StartsWith('{'));
        if (line is null)
        {
            throw new InvalidOperationException(
                $"'{pythonExe}' could not run the dependency check (exit {code})."
                + Environment.NewLine + (stderr + stdout).Trim());
        }
        return JsonSerializer.Deserialize<EnvReport>(line, Json)!;
    }

    /// <summary>
    /// Where InstallAsync puts packages: the interpreter itself when it already
    /// lives in a venv, otherwise a .venv at the project root. A system Python
    /// is never pip-installed into.
    /// </summary>
    public static string InstallTarget(string pythonExe, string projectRoot) =>
        IsVenv(pythonExe) ? pythonExe : Path.Combine(projectRoot, ".venv", "Scripts", "python.exe");

    /// <summary>Install the packages and return the interpreter to use from now on.</summary>
    public static async Task<string> InstallAsync(
        string pythonExe, string projectRoot, IEnumerable<string> packages, IProgress<string> progress)
    {
        string target = InstallTarget(pythonExe, projectRoot);
        if (!File.Exists(target))
        {
            progress.Report("Creating .venv...");
            await RunCheckedAsync(pythonExe, projectRoot, progress, TimeSpan.FromMinutes(2),
                "-m", "venv", ".venv");
        }

        progress.Report("Installing " + string.Join(", ", packages) + "...");
        await RunCheckedAsync(target, projectRoot, progress, TimeSpan.FromMinutes(10),
            new[] { "-m", "pip", "install", "--disable-pip-version-check" }.Concat(packages).ToArray());
        return target;
    }

    private static bool IsVenv(string pythonExe)
    {
        if (!Path.IsPathRooted(pythonExe)) return false;        // a bare "python" off PATH
        string? scripts = Path.GetDirectoryName(pythonExe);
        string? env = scripts is null ? null : Path.GetDirectoryName(scripts);
        return env is not null && File.Exists(Path.Combine(env, "pyvenv.cfg"));
    }

    private static async Task RunCheckedAsync(
        string exe, string workDir, IProgress<string> progress, TimeSpan timeout, params string[] args)
    {
        var (code, _, stderr) = await RunAsync(exe, workDir, progress, timeout, args);
        if (code != 0)
        {
            string tail = stderr.Length > 1500 ? stderr[^1500..] : stderr;
            throw new InvalidOperationException(
                $"{Path.GetFileName(exe)} {string.Join(' ', args)} failed (exit {code})."
                + Environment.NewLine + tail.Trim());
        }
    }

    private static async Task<(int Code, string Stdout, string Stderr)> RunAsync(
        string exe, string workDir, IProgress<string>? progress, TimeSpan timeout, params string[] args)
    {
        var psi = new ProcessStartInfo
        {
            FileName = exe,
            WorkingDirectory = workDir,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var a in args) psi.ArgumentList.Add(a);
        psi.Environment["PYTHONIOENCODING"] = "utf-8";

        Process proc;
        try
        {
            proc = Process.Start(psi) ?? throw new InvalidOperationException($"Could not start '{exe}'.");
        }
        catch (Win32Exception ex)
        {
            throw new InvalidOperationException(
                $"Could not start '{exe}': {ex.Message.TrimEnd('.')}. Install Python 3, or set LAB_PYTHON to a python.exe.",
                ex);
        }

        using (proc)
        {
            var stdout = new StringBuilder();
            var stderr = new StringBuilder();
            proc.OutputDataReceived += (_, e) =>
            {
                if (e.Data is null) return;
                lock (stdout) stdout.AppendLine(e.Data);
                progress?.Report(e.Data);
            };
            proc.ErrorDataReceived += (_, e) =>
            {
                if (e.Data is null) return;
                lock (stderr) stderr.AppendLine(e.Data);
            };
            proc.BeginOutputReadLine();
            proc.BeginErrorReadLine();

            using var cts = new CancellationTokenSource(timeout);
            try
            {
                await proc.WaitForExitAsync(cts.Token);
            }
            catch (OperationCanceledException)
            {
                try { proc.Kill(entireProcessTree: true); } catch { }
                throw new TimeoutException($"'{exe}' did not finish within {timeout.TotalSeconds:0} s.");
            }

            lock (stdout) lock (stderr)
                return (proc.ExitCode, stdout.ToString(), stderr.ToString());
        }
    }
}
