using System.Diagnostics;
using System.Text;
using System.Text.Json;
using StreamJsonRpc;

namespace LineCameraLab;

public sealed class ObjInfo
{
    public int Id { get; set; }
    public string Layer { get; set; } = "";                    // "dense", "sparse" (fixed merge) or "graph"
    public int[] Box { get; set; } = Array.Empty<int>();       // x, y, w, h in picture pixels
    public int Ink { get; set; }
    public int Pieces { get; set; }
    public int Holes { get; set; }
    public int[][] Hull { get; set; } = Array.Empty<int[]>();  // convex hull of all its pieces, picture pixels
    public string Mask { get; set; } = "";                     // base64 PNG of the region's ink, cut to Box
}

public sealed class LoadResult
{
    public string Path { get; set; } = "";
    public int Width { get; set; }
    public int Height { get; set; }
    public int Threshold { get; set; }
    public bool InkIsDark { get; set; }
    public string Mode { get; set; } = "fixed";                // "fixed" (grow by X x Y px), "graph", "dbscan" (join pieces) or "none"
    public int Merge { get; set; }
    public int MergeY { get; set; }
    public double Alpha { get; set; }
    public double AlphaY { get; set; }
    public double Eps { get; set; }                            // dbscan: eps across and down, as alpha
    public double EpsY { get; set; }
    public int MinSamples { get; set; }                        // dbscan: the pieces a core needs within eps
    public int Pieces { get; set; }                            // graph, dbscan: 8-connected pieces of ink
    public string InkMask { get; set; } = "";                  // base64 PNG of the whole Otsu ink mask
    public ObjInfo[] Objects { get; set; } = Array.Empty<ObjInfo>();
    public double Ms { get; set; }
}

public sealed class PieceInfo
{
    public int Region { get; set; }
    public int[] Box { get; set; } = Array.Empty<int>();       // x, y, w, h in picture pixels
    public int Ink { get; set; }
}

public sealed class GroupResult
{
    public string Model { get; set; } = "";
    public string Method { get; set; } = "";                         // "linkage", "hdbscan" or "affinity"
    public int MinSize { get; set; }                                 // HDBSCAN: the smallest group
    public double Preference { get; set; }                           // Affinity Propagation: how readily a region is its own exemplar
    public bool Converged { get; set; } = true;                      // Affinity Propagation settled
    public int Turns { get; set; }
    public double Similarity { get; set; }
    public int[] Ids { get; set; } = Array.Empty<int>();
    public double[][] Sim { get; set; } = Array.Empty<double[]>();   // how alike two regions' pieces are, in the order of Ids
    public int[][] Groups { get; set; } = Array.Empty<int[]>();      // region ids, biggest group first
    public PieceInfo[] Pieces { get; set; } = Array.Empty<PieceInfo>();
    public double EmbedMs { get; set; }
    public double Ms { get; set; }
}

/// <summary>
/// Owns the Python worker process and speaks JSON-RPC 2.0 to it over stdio,
/// framed with Content-Length headers - the same transport LSP and DAP use.
/// StreamJsonRpc handles request correlation, cancellation and error mapping.
/// </summary>
public sealed class PythonBackend : IDisposable
{
    private readonly Process _proc;
    private readonly JsonRpc _rpc;
    private readonly StringBuilder _stderr = new();
    private volatile bool _disposed;

    /// <summary>A line the worker writes to stderr as "progress: ..." (DINOv2: "embedding k / n pieces"), on a
    /// background thread.</summary>
    public event Action<string>? Progress;

    public string ScriptPath { get; }
    public string WorkingDirectory { get; }

    /// <summary>The worker of one part of the lab: `app` names the folder its pictures go to.</summary>
    public PythonBackend(string pythonExe, string scriptPath, string app)
    {
        ScriptPath = scriptPath;
        WorkingDirectory = Path.GetDirectoryName(scriptPath)!;

        var psi = new ProcessStartInfo
        {
            FileName = pythonExe,
            WorkingDirectory = WorkingDirectory,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardErrorEncoding = Encoding.UTF8,
        };
        // -u keeps the worker unbuffered, otherwise replies sit in a pipe buffer
        psi.ArgumentList.Add("-u");
        psi.ArgumentList.Add(scriptPath);
        psi.Environment["LAB_APP"] = app;                            // its pictures go to %TEMP%\LineCameraLab\<app>

        _proc = Process.Start(psi) ?? throw new InvalidOperationException(
            $"Could not start '{pythonExe}'.");

        _ = Task.Run(ErrorLoop);

        // The worker emits camelCase keys, so map them onto PascalCase members
        var formatter = new SystemTextJsonFormatter
        {
            JsonSerializerOptions = new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                PropertyNameCaseInsensitive = true,
            },
        };
        var handler = new HeaderDelimitedMessageHandler(
            _proc.StandardInput.BaseStream,
            _proc.StandardOutput.BaseStream,
            formatter);

        _rpc = new JsonRpc(handler);
        _rpc.StartListening();
    }

    private async Task ErrorLoop()
    {
        try
        {
            while (await _proc.StandardError.ReadLineAsync() is { } line)
            {
                if (line.StartsWith("progress: ", StringComparison.Ordinal))
                {
                    Progress?.Invoke(line["progress: ".Length..]);
                    continue;
                }
                lock (_stderr)
                {
                    _stderr.AppendLine(line);
                    if (_stderr.Length > 8000) _stderr.Remove(0, 4000);
                }
            }
        }
        catch { /* the process is going away */ }
    }

    private string Stderr
    {
        get { lock (_stderr) return _stderr.ToString(); }
    }

    /// <summary>
    /// A dead worker surfaces as ConnectionLostException with nothing to explain
    /// it; attach the buffered traceback so the UI can show the real cause.
    /// </summary>
    private async Task<T> InvokeAsync<T>(string method, object? args)
    {
        try
        {
            return await _rpc.InvokeWithParameterObjectAsync<T>(method, args);
        }
        catch (ConnectionLostException ex)
        {
            string tail = Stderr;
            throw new IOException(
                "Python worker exited." + (tail.Length > 0 ? Environment.NewLine + tail : ""),
                ex);
        }
    }

    public Task<LoadResult> LoadAsync(string path, string mode, int merge, int mergeY, double alpha, double alphaY,
                                      double eps, double epsY, int minSamples) =>
        InvokeAsync<LoadResult>("load", new { path, mode, merge, merge_y = mergeY, alpha, alpha_y = alphaY, eps, eps_y = epsY,
                                              min_samples = minSamples });

    public Task<GroupResult> GroupAsync(double similarity, int turns, string model, string method, int minSize, double preference) =>
        InvokeAsync<GroupResult>("group", new { similarity, turns, model, method, min_size = minSize, preference });

    // Teach and Inspect: the replies are long and read in a few places, so they stay JSON (lab_backend.py lists them)


    /// <summary>Teach from the films, film 1 being the picture loaded and its regions grouped as last asked.</summary>
    /// <summary>Teach over the films; the maps are cut from InkProb at `alwaysLevel` (InkAlways), `everLevel`
    /// (InkEver), strokes up to `thinCore` px from middle to edge kept whole.</summary>
    public Task<JsonElement> TeachAsync(IEnumerable<string> films, int alwaysLevel, int everLevel, double thinCore) =>
        InvokeAsync<JsonElement>("teach", new { films = films.ToArray(), always_level = alwaysLevel, ever_level = everLevel, thin_core = thinCore });

    /// <summary>Every region of a group takes this tolerance and smallest defect (px): {regions}.</summary>
    /// <summary>Every region of a group takes these limits, written into the model at once: {regions}.</summary>
    public Task<JsonElement> LimitsAsync(int group, double tolerance, int minArea, int minThickness, double matchMin,
        double inkMin, double inkMax) =>
        InvokeAsync<JsonElement>("limits", new
        {
            group, tolerance, min_area = minArea, min_thickness = minThickness, match_min = matchMin, ink_min = inkMin, ink_max = inkMax,
        });

    /// <summary>Regions out of the split (their ids): grouping and teaching go on without them; the groups are dropped.</summary>
    public Task<JsonElement> RemoveAsync(IEnumerable<int> ids) => InvokeAsync<JsonElement>("remove", new { ids = ids.ToArray() });

    public Task<JsonElement> SaveModelAsync(string folder) => InvokeAsync<JsonElement>("saveModel", new { folder });

    public Task<JsonElement> OpenModelAsync(string folder) => InvokeAsync<JsonElement>("openModel", new { folder });

    /// <summary>Defect `index` (worst first) of the last inspection zoomed, drawn now: {picture}.</summary>
    public Task<JsonElement> CardAsync(int index) => InvokeAsync<JsonElement>("card", new { index });

    /// <summary>A frame from a file through the inspector, every step drawn.</summary>
    public Task<JsonElement> InspectAsync(string path) => InvokeAsync<JsonElement>("inspect", new { path });

    public Task<JsonElement> PingAsync() => InvokeAsync<JsonElement>("ping", null);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        // Disposing the connection closes stdin; the worker reads EOF and exits.
        try { _rpc.Dispose(); } catch { }
        try
        {
            if (!_proc.WaitForExit(1500)) _proc.Kill(entireProcessTree: true);
        }
        catch
        {
            try { _proc.Kill(entireProcessTree: true); } catch { }
        }
        _proc.Dispose();
    }

    /// <summary>Walk up from the executable to find the repo file layout.</summary>
    public static string LocateScript(string fileName)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(dir.FullName, fileName);
            if (File.Exists(candidate)) return candidate;
            dir = dir.Parent;
        }
        throw new FileNotFoundException($"Could not locate {fileName}.");
    }
}
