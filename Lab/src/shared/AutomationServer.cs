using System.IO.Pipes;
using System.Text.Json;
using StreamJsonRpc;

namespace LineCameraLab;

/// <summary>
/// Drives the window from outside without the mouse: JSON-RPC 2.0 over a named pipe (Content-Length framing, as the
/// Python worker), so a script or Claude can open a picture, click a stage, set a value, pick a region, wait until
/// the backend is done, read the state and save a screenshot. Every command runs on the UI thread and goes through
/// the handlers a click goes through (Button.PerformClick, RadioButton.Checked, NoirNumber.Value, StageClicked,
/// ObjectClicked); it needs neither focus nor the window on screen. The protocol is in AUTOMATION.md.
///
/// On in Debug builds, or with LAB_AUTOMATION=1. Each part of the lab has its own pipe, \\.\pipe\&lt;part&gt;.&lt;pid&gt;
/// (LabTeach or LabInspect), for the current user only; %LOCALAPPDATA%\LineCameraLab\&lt;part&gt;\automation.json names
/// the pipe of the lab started last.
/// </summary>
public sealed class AutomationServer : IDisposable
{
#if DEBUG
    public static bool Enabled => true;
#else
    public static bool Enabled => Environment.GetEnvironmentVariable("LAB_AUTOMATION") == "1";
#endif

    public string PipeName { get; }

    private readonly string Discovery;

    private readonly ILabWindow _form;
    private readonly CancellationTokenSource _stop = new();

    /// <summary>The pipe of one part of the lab: `part` "LabTeach" or "LabInspect".</summary>
    public AutomationServer(ILabWindow form, string part)
    {
        _form = form;
        PipeName = $"{part}.{Environment.ProcessId}";
        Discovery = Path.Combine(LabApp.DataFolderOf(part), "automation.json");
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Discovery)!);
            File.WriteAllText(Discovery, JsonSerializer.Serialize(new
            {
                pipe = PipeName,
                pid = Environment.ProcessId,
                started = DateTime.Now.ToString("s"),
            }));
        }
        catch (IOException) { }                                     // the client can still list the pipes
        _ = Task.Run(AcceptLoopAsync);
    }

    private async Task AcceptLoopAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            var pipe = new NamedPipeServerStream(PipeName, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances,
                PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            try
            {
                await pipe.WaitForConnectionAsync(_stop.Token);
            }
            catch (OperationCanceledException)
            {
                await pipe.DisposeAsync();
                return;
            }
            _ = Task.Run(() => ServeAsync(pipe));                    // one client at a time each, several at once
        }
    }

    private async Task ServeAsync(NamedPipeServerStream pipe)
    {
        await using (pipe)
        {
            var formatter = new SystemTextJsonFormatter
            {
                JsonSerializerOptions = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase },
            };
            using var rpc = new JsonRpc(new HeaderDelimitedMessageHandler(pipe, pipe, formatter));
            rpc.AddLocalRpcTarget(new AutomationCommands(_form),
                new JsonRpcTargetOptions { MethodNameTransform = CommonMethodNameTransforms.CamelCase });
            rpc.StartListening();
            try { await rpc.Completion; }
            catch (Exception) { /* the client went away */ }
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        try
        {
            // leave the discovery file to a window started later
            if (File.Exists(Discovery) && File.ReadAllText(Discovery).Contains($"\"{PipeName}\"")) File.Delete(Discovery);
        }
        catch (IOException) { }
    }
}

/// <summary>The methods of the automation pipe (camelCase on the wire). See AUTOMATION.md.</summary>
public sealed class AutomationCommands
{
    private readonly ILabWindow _form;

    public AutomationCommands(ILabWindow form) => _form = form;

    /// <summary>Run f on the UI thread and hand back what it returns.</summary>
    private Task<T> Ui<T>(Func<T> f)
    {
        var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        _form.Window.BeginInvoke(() =>
        {
            try { done.SetResult(f()); }
            catch (Exception ex) { done.SetException(ex); }
        });
        return done.Task;
    }

    private Control Find(string name)
    {
        var all = _form.AllControls().ToList();
        return all.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase))
            ?? all.FirstOrDefault(c => c is Button && string.Equals(c.Text, name, StringComparison.OrdinalIgnoreCase))
            ?? throw new ArgumentException($"no control named '{name}': call controls for the list");
    }

    /// <summary>The window as data: picture, stage, values, groups, picked region, status, busy.</summary>
    public Task<object> State() => Ui(() => _form.State());

    /// <summary>The controls automation can reach: name, type, text, value or checked, enabled.</summary>
    public Task<object[]> Controls() => Ui(() => _form.AllControls()
        .Where(c => c is Button || (!string.IsNullOrEmpty(c.Name) && c is NoirNumber or RadioButton or PipelineView or MapView))
        .Select(c => (object)new
        {
            name = c.Name,
            type = c.GetType().Name,
            text = c.Text,
            value = c is NoirNumber n ? (double?)n.Value : null,
            @checked = c is RadioButton r ? (bool?)r.Checked : null,
            enabled = c.Enabled,
        }).ToArray());

    /// <summary>Click a button (its Click handler runs) or a radio button (checked, its CheckedChanged runs).</summary>
    public Task<bool> Click(string name) => Ui(() =>
    {
        switch (Find(name))
        {
            // PerformClick does nothing on a hidden button
            case Button { Visible: false }:
                throw new ArgumentException($"'{name}' is not shown: open its pipeline stage first");
            case Button b: b.PerformClick(); break;
            case RadioButton r: r.Checked = true; break;
            case var c: throw new ArgumentException($"'{name}' is a {c.GetType().Name}: click takes a button or a radio button");
        }
        return true;
    });

    /// <summary>Set a number box as if typed (clamped to its range; its ValueChanged handlers run).</summary>
    public Task<double> Set(string name, double value) => Ui(() =>
    {
        if (Find(name) is not NoirNumber n) throw new ArgumentException($"'{name}' is not a number box");
        n.Value = (decimal)value;
        return (double)n.Value;
    });

    /// <summary>Open a picture: what Browse... does once a file is picked.</summary>
    public Task<bool> Open(string path) => Ui(() =>
    {
        if (!File.Exists(path)) throw new FileNotFoundException("no such picture", path);
        _ = _form.OpenAsync(Path.GetFullPath(path));
        return true;
    });

    /// <summary>Click a pipeline stage (each window's stages are in AUTOMATION.md).</summary>
    public Task<bool> Stage(int index) => Ui(() => { _form.Pipeline.PerformStageClick(index); return true; });

    /// <summary>Click region id on the map (-1: empty film); clear is a right click.</summary>
    public Task<bool> Pick(int id, bool clear = false) => Ui(() => { _form.Map.PerformPick(id, clear); return true; });

    /// <summary>A window's own command (teach, saveModel, openModel, plate, case...) with its argument.</summary>
    public Task<object?> Do(string action, string? arg = null) => Ui(() => _form.Do(action, arg));

    /// <summary>A double click on the map: fit the picture.</summary>
    public Task<bool> Fit() => Ui(() => { _form.Map.Fit(); return true; });

    /// <summary>Wait until no backend call is under way and no change waits for its timer; then the state.</summary>
    public async Task<object> WaitIdle(int timeoutMs = 300000)
    {
        var until = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (await Ui(() => _form.Busy))
        {
            if (DateTime.UtcNow > until) throw new TimeoutException($"still busy after {timeoutMs} ms");
            await Task.Delay(50);
        }
        return await State();
    }

    /// <summary>Save a PNG of the window ("window") or of the map alone ("map"), drawn by the controls themselves:
    /// no focus or screen needed. Returns the full path.</summary>
    public Task<string> Screenshot(string path, string what = "window") => Ui(() =>
    {
        Control c = what switch
        {
            "map" => _form.Map,
            "window" => _form.Window,
            _ => throw new ArgumentException("what is 'window' or 'map'"),
        };
        // a window started minimised has never been laid out (its controls are 0 x 0): open it off screen without
        // activating it, draw, and put it back - it neither shows nor takes the focus
        bool minimised = _form.Window.WindowState == FormWindowState.Minimized;
        var saved = new WindowPlacement { Length = System.Runtime.InteropServices.Marshal.SizeOf<WindowPlacement>() };
        if (minimised)
        {
            GetWindowPlacement(_form.Window.Handle, ref saved);
            var away = saved;
            int w = saved.Normal.Right - saved.Normal.Left, h = saved.Normal.Bottom - saved.Normal.Top;
            away.Normal = new Rect { Left = -32000, Top = -32000, Right = -32000 + w, Bottom = -32000 + h };
            away.ShowCmd = ShowNoActivate;
            SetWindowPlacement(_form.Window.Handle, ref away);
            _form.Window.PerformLayout();
        }
        try
        {
            var size = c == _form.Window ? _form.Window.Size : c.ClientSize;
            using var bmp = new Bitmap(size.Width, size.Height);
            c.DrawToBitmap(bmp, new Rectangle(Point.Empty, size));
            string full = Path.GetFullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            bmp.Save(full, System.Drawing.Imaging.ImageFormat.Png);
            return full;
        }
        finally
        {
            if (minimised)
            {
                saved.ShowCmd = ShowMinNoActive;
                SetWindowPlacement(_form.Window.Handle, ref saved);
            }
        }
    });

    private const int ShowNoActivate = 4, ShowMinNoActive = 7;               // SW_SHOWNOACTIVATE, SW_SHOWMINNOACTIVE

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct WindowPlacement
    {
        public int Length, Flags, ShowCmd;
        public Point Min, Max;
        public Rect Normal;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool GetWindowPlacement(IntPtr hWnd, ref WindowPlacement placement);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool SetWindowPlacement(IntPtr hWnd, ref WindowPlacement placement);
}
