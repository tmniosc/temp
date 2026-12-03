namespace LineCameraLab;

/// <summary>Starting the Python worker both parts of the lab use (each its own) (src\backend\lab_backend.py): find an interpreter, make sure
/// it can import what the worker needs (offering to install what is missing), start it.</summary>
public static class LabWorker
{
    /// <summary>The Lab folder: src, .venv, inputs, models.</summary>
    public static string LabRoot => ProjectRoot(PythonBackend.LocateScript(BackendScript));

    /// <summary>The worker of one part of the lab ("LabTeach", "LabInspect"), started; `status` hears what is under way.</summary>
    public static async Task<PythonBackend> StartAsync(IWin32Window owner, Action<string> status, string app)
    {
        string script = PythonBackend.LocateScript(BackendScript);
        string python = await EnsurePackagesAsync(owner, status, FindPython(), script);
        return new PythonBackend(python, script, app);
    }

    /// <summary>
    /// Make sure the interpreter can import what the worker needs, offering to install anything missing.
    /// Returns the interpreter to start the worker with.
    /// </summary>
    private static async Task<string> EnsurePackagesAsync(IWin32Window owner, Action<string> status, string python, string script)
    {
        string backendDir = Path.GetDirectoryName(script)!;
        status("Checking Python packages...");
        var report = await PythonSetup.CheckAsync(python, backendDir);
        if (report.Missing.Length == 0) return python;

        string[] packages = report.Missing.Select(m => m.Package).ToArray();
        string target = PythonSetup.InstallTarget(python, ProjectRoot(script));
        string nl = Environment.NewLine;
        var answer = MessageBox.Show(owner,
            $"Python {report.Python} ({report.Executable}) cannot import:" + nl
            + string.Join(nl, report.Missing.Select(m => $"    {m.Module}    - pip package {m.Package}")) + nl + nl
            + "Install them now into" + nl + target + " ?",
            "Line camera lab - missing Python packages",
            MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
        if (answer != DialogResult.Yes)
        {
            throw new InvalidOperationException(
                "missing " + string.Join(", ", packages) + ". Run: pip install -r src\\backend\\requirements.txt");
        }

        var progress = new Progress<string>(status);
        python = await PythonSetup.InstallAsync(python, ProjectRoot(script), packages, progress);
        report = await PythonSetup.CheckAsync(python, backendDir);
        if (report.Missing.Length > 0)
            throw new InvalidOperationException("still cannot import after installing: " + report.Missing[0].Error);
        return python;
    }

    /// <summary>Prefer an explicit override, then a venv, then whatever is on PATH.</summary>
    private static string FindPython()
    {
        string? env = Environment.GetEnvironmentVariable("LAB_PYTHON");
        if (!string.IsNullOrWhiteSpace(env)) return env;
        try
        {
            string script = PythonBackend.LocateScript(BackendScript);
            string src = Path.GetDirectoryName(Path.GetDirectoryName(script)!)!;
            foreach (var root in new[] { ProjectRoot(script), src })
            foreach (var rel in new[] { @".venv\Scripts\python.exe", @"venv\Scripts\python.exe" })
            {
                string candidate = Path.Combine(root, rel);
                if (File.Exists(candidate)) return candidate;
            }
        }
        catch (FileNotFoundException) { /* fall through to PATH */ }
        return "python";
    }

    /// <summary>The worker script, relative to the src folder that LocateScript walks up to.</summary>
    private static readonly string BackendScript = Path.Combine("backend", "lab_backend.py");

    /// <summary>src\backend\lab_backend.py -> the folder holding src and .venv.</summary>
    private static string ProjectRoot(string script) =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(script)!, "..", ".."));
}
