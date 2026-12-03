using System.IO;
using System.IO.Pipes;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FilmVision.Models;
using FilmVision.Util;

namespace FilmVision.Core;

/// <summary>
/// Drives the program from outside without the mouse: JSON-RPC 2.0 over a named pipe, framed with Content-Length
/// headers (as LSP), so a script or Claude can change page, set a value, click a button, teach a picture, pick a
/// region, wait until the work is done, read the state and save a screenshot. Every command runs on the UI thread
/// through the handlers a click goes through (Click events, RadioButton.IsChecked, TextBox.Text); it needs neither
/// focus nor the window on screen. The protocol is in src/AUTOMATION.md, the client is src/tools/fvctl.py.
///
/// On in Debug builds, or with FILMVISION_AUTOMATION=1. The pipe is \\.\pipe\FilmVision.&lt;pid&gt;, for the current
/// user only; %LOCALAPPDATA%\FilmVision\automation.json names the pipe of the window started last.
/// </summary>
public sealed class AutomationServer : IDisposable
{
#if DEBUG
    public static bool Enabled => true;
#else
    public static bool Enabled => Environment.GetEnvironmentVariable("FILMVISION_AUTOMATION") == "1";
#endif

    public static string PipeName { get; } = $"FilmVision.{Environment.ProcessId}";

    private static readonly string Discovery = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FilmVision", "automation.json");

    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private readonly AutomationCommands _commands;
    private readonly CancellationTokenSource _stop = new();

    public AutomationServer(MainWindow window)
    {
        _commands = new AutomationCommands(window);
        _ = Task.Run(ListenAsync);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Discovery)!);
            File.WriteAllText(Discovery, JsonSerializer.Serialize(new { pipe = PipeName, pid = Environment.ProcessId, started = DateTime.Now }));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        AppLog.Info("AUTOMATION", $"Listening on \\\\.\\pipe\\{PipeName}");
    }

    private async Task ListenAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            NamedPipeServerStream pipe;
            try
            {
                pipe = new NamedPipeServerStream(PipeName, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances,
                                                 PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync(_stop.Token);
            }
            catch (OperationCanceledException) { return; }
            catch (Exception ex)
            {
                AppLog.Warn("AUTOMATION", "The pipe could not be opened: " + ex.Message);
                return;
            }
            _ = Task.Run(() => ServeAsync(pipe));                             // several clients at once
        }
    }

    private async Task ServeAsync(NamedPipeServerStream pipe)
    {
        using (pipe)
        {
            try
            {
                while (!_stop.IsCancellationRequested && await ReadMessageAsync(pipe) is string request)
                {
                    byte[] reply = Encoding.UTF8.GetBytes(await HandleAsync(request));
                    byte[] header = Encoding.ASCII.GetBytes($"Content-Length: {reply.Length}\r\n\r\n");
                    await pipe.WriteAsync(header);
                    await pipe.WriteAsync(reply);
                    await pipe.FlushAsync();
                }
            }
            catch (IOException) { }                                           // the client went away
        }
    }

    /// <summary>One Content-Length framed message, null at the end of the stream.</summary>
    private static async Task<string?> ReadMessageAsync(Stream stream)
    {
        int length = -1;
        var line = new List<byte>();
        byte[] one = new byte[1];
        while (true)
        {
            if (await stream.ReadAsync(one) == 0) return null;
            line.Add(one[0]);
            if (line.Count < 2 || line[^2] != '\r' || line[^1] != '\n') continue;
            string text = Encoding.ASCII.GetString(line.ToArray(), 0, line.Count - 2);
            line.Clear();
            if (text.Length == 0) break;
            int colon = text.IndexOf(':');
            if (colon > 0 && text[..colon].Trim().Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
                length = int.Parse(text[(colon + 1)..].Trim());
        }
        if (length < 0) return null;
        byte[] body = new byte[length];
        int read = 0;
        while (read < length)
        {
            int n = await stream.ReadAsync(body.AsMemory(read, length - read));
            if (n == 0) return null;
            read += n;
        }
        return Encoding.UTF8.GetString(body);
    }

    /// <summary>One JSON-RPC request in, its reply out: positional or named params, bound to AutomationCommands.</summary>
    private async Task<string> HandleAsync(string request)
    {
        JsonElement id = default;
        try
        {
            using JsonDocument doc = JsonDocument.Parse(request);
            JsonElement root = doc.RootElement;
            if (root.TryGetProperty("id", out JsonElement given)) id = given.Clone();
            string name = root.GetProperty("method").GetString() ?? "";
            MethodInfo? method = typeof(AutomationCommands).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .FirstOrDefault(m => m.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (method == null) return Error(id, -32601, $"unknown method: '{name}'");

            ParameterInfo[] parameters = method.GetParameters();
            object?[] args = new object?[parameters.Length];
            root.TryGetProperty("params", out JsonElement given2);
            for (int i = 0; i < parameters.Length; i++)
            {
                JsonElement value = default;
                bool has = given2.ValueKind == JsonValueKind.Array && i < given2.GetArrayLength() && (value = given2[i]).ValueKind != JsonValueKind.Undefined
                           || given2.ValueKind == JsonValueKind.Object && given2.TryGetProperty(parameters[i].Name!, out value);
                if (!has)
                {
                    if (!parameters[i].HasDefaultValue) return Error(id, -32602, $"{name} needs '{parameters[i].Name}'");
                    args[i] = parameters[i].DefaultValue;
                    continue;
                }
                args[i] = Convert(value, parameters[i].ParameterType);
            }

            object? result = method.Invoke(_commands, args);
            if (result is Task task)
            {
                await task;
                result = task.GetType().IsGenericType ? task.GetType().GetProperty("Result")!.GetValue(task) : null;
            }
            return JsonSerializer.Serialize(new { jsonrpc = "2.0", id, result }, Json);
        }
        catch (JsonException ex) { return Error(id, -32700, "parse error: " + ex.Message); }
        catch (TargetInvocationException ex) when (ex.InnerException != null) { return Error(id, -32000, ex.InnerException.Message); }
        catch (Exception ex) { return Error(id, -32000, ex.Message); }
    }

    private static object? Convert(JsonElement value, Type type)
    {
        Type t = Nullable.GetUnderlyingType(type) ?? type;
        if (value.ValueKind == JsonValueKind.Null) return null;
        if (t == typeof(string)) return value.ValueKind == JsonValueKind.String ? value.GetString() : value.GetRawText();
        if (t == typeof(int)) return value.ValueKind == JsonValueKind.String ? int.Parse(value.GetString()!) : value.GetInt32();
        if (t == typeof(double)) return value.ValueKind == JsonValueKind.String ? double.Parse(value.GetString()!, System.Globalization.CultureInfo.InvariantCulture) : value.GetDouble();
        if (t == typeof(bool)) return value.ValueKind == JsonValueKind.String ? bool.Parse(value.GetString()!) : value.GetBoolean();
        return JsonSerializer.Deserialize(value.GetRawText(), t, Json);
    }

    private static string Error(JsonElement id, int code, string message) =>
        JsonSerializer.Serialize(new { jsonrpc = "2.0", id, error = new { code, message } }, Json);

    public void Dispose()
    {
        _stop.Cancel();
        try
        {
            if (File.Exists(Discovery) && File.ReadAllText(Discovery).Contains($"\"{PipeName}\"")) File.Delete(Discovery);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}

/// <summary>The automation's methods (camelCase on the wire). Each one runs on the UI thread.</summary>
public sealed class AutomationCommands
{
    private readonly MainWindow _window;

    public AutomationCommands(MainWindow window) => _window = window;

    private Task<T> Ui<T>(Func<T> work) => _window.Dispatcher.InvokeAsync(work).Task;

    /// <summary>What the program shows, as data.</summary>
    public Task<object> State() => Ui<object>(() =>
    {
        PrintModel? model = AppState.Current.Model;
        var page = _window.ModelPage;
        PrintRoi? picked = page.Picked;
        return new
        {
            page = _window.PageName,
            stage = page.Stage,
            version = typeof(MainWindow).Assembly.GetName().Version?.ToString(3),
            camera = _window.CameraText,
            model = model?.Name,
            golden = model?.Golden is { Ready: true } g ? new { width = g.Width, height = g.Height, taught = g.TaughtCount } : null,
            films = model?.Films.Select(f => new { number = f.Number, source = f.Source, state = f.State.ToString(), align = f.AlignScore, note = f.Note, kept = f.Kept }).ToArray(),
            film = page.ShownFilm,
            regions = model?.Rois.Count ?? 0,
            groups = model?.Groups.Select(gr => new { name = gr.Name, preset = gr.Preset.ToString(), windows = model.Rois.Count(r => r.Group == gr.Number) }).ToArray(),
            regionSplit = model?.RegionSplit,
            grouping = model?.Grouping,
            picked = picked == null ? null : new { name = picked.Name, group = picked.Group, preset = picked.Kind.ToString(), inkPx = picked.AreaPx },
            status = page.StatusLine,
            busy = page.Busy,
            inspecting = AppState.Current.Inspecting
        };
    });

    /// <summary>Every named control and every button of the window and the page shown: what click / set take.</summary>
    public Task<object[]> Controls() => Ui(() => All().Where(c => c is ButtonBase or TextBox or ComboBox)
        .Select(c => (object)new
        {
            name = NameOf(c),
            type = c.GetType().Name,
            text = c switch { TextBox t => t.Text, ComboBox cb => cb.SelectedItem?.ToString(), ContentControl cc => cc.Content as string, _ => null },
            isChecked = (c as ToggleButton)?.IsChecked,
            enabled = c.IsEnabled,
            visible = c.IsVisible
        })
        .Where(c => !string.IsNullOrEmpty(((dynamic)c).name))
        .ToArray());

    /// <summary>What a click on the left nav does: test, model, setting, manual or log.</summary>
    public Task<bool> Page(string name) => Ui(() => { _window.ShowPage(name); return true; });

    /// <summary>A button by its name or its text: its Click handlers run. A radio button: checked. A check box: toggled. A tab: shown.</summary>
    public Task<bool> Click(string name) => Ui(() =>
    {
        switch (Find(name))
        {
            case RadioButton r:
                r.IsChecked = true;
                break;
            case CheckBox c:
                c.IsChecked = c.IsChecked != true;
                break;
            case TabItem t:
                t.IsSelected = true;
                break;
            case ButtonBase b when !b.IsVisible || !b.IsEnabled:
                throw new ArgumentException($"'{name}' is {(b.IsVisible ? "disabled" : "not shown: open its page first")}");
            case ButtonBase b:
                b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, b));
                if (b.Command?.CanExecute(b.CommandParameter) == true) b.Command.Execute(b.CommandParameter);
                break;
            case var c:
                throw new ArgumentException($"'{name}' is a {c.GetType().Name}: click takes a button, radio button, check box or tab");
        }
        return true;
    });

    /// <summary>A text box's text, a combo box's item (by its text) or a check box (true / false).</summary>
    public Task<string> Set(string name, string value) => Ui(() =>
    {
        switch (Find(name))
        {
            case TextBox t:
                t.Text = value;
                return t.Text;
            case ComboBox cb:
                object? item = cb.Items.Cast<object>().FirstOrDefault(i => string.Equals(i?.ToString(), value, StringComparison.OrdinalIgnoreCase))
                               ?? throw new ArgumentException($"'{name}' has no item '{value}'");
                cb.SelectedItem = item;
                return item.ToString() ?? "";
            case CheckBox c:
                c.IsChecked = bool.Parse(value);
                return value;
            case var c:
                throw new ArgumentException($"'{name}' is a {c.GetType().Name}: set takes a text box, combo box or check box");
        }
    });

    /// <summary>
    /// What Teach on the Model page does: learns from every film of the table (film 1 the golden). With a path, the
    /// picture is added to the table first, as a drop does. waitIdle returns once it is done.
    /// </summary>
    public Task<bool> Teach(string? path = null) => Ui(() =>
    {
        if (path != null && !File.Exists(path)) throw new ArgumentException($"no file {path}");
        _window.ShowPage("model");
        if (path != null) _window.ModelPage.AddFiles(new[] { path });
        _ = _window.ModelPage.TeachAll();
        return true;
    });

    /// <summary>
    /// A picture file into the Model page's films table, as Add film or a drop does. Waits until the page is idle first
    /// (film 1 goes through the pipeline as soon as it is added, and Add film is shut meanwhile).
    /// </summary>
    public async Task<bool> AddFilm(string path)
    {
        if (!File.Exists(path)) throw new ArgumentException($"no file {path}");
        await WaitIdle();
        return await Ui(() =>
        {
            _window.ShowPage("model");
            _window.ModelPage.AddFiles(new[] { path });
            return true;
        });
    }

    /// <summary>What Delete film does on the row of film N: it leaves the table; the next Teach learns without it.</summary>
    public Task<bool> DeleteFilm(int number) => Ui(() =>
    {
        _window.ShowPage("model");
        if (!_window.ModelPage.DeleteFilm(number)) throw new ArgumentException($"no film {number}: the films are 1 to {AppState.Current.Model?.Films.Count ?? 0}");
        return true;
    });

    /// <summary>What a click on a step of the Model page's pipeline does: 0 original, 1 ink mask, 2 regions, 3 groups; 4 the learned mask.</summary>
    public Task<bool> Stage(int index) => Ui(() =>
    {
        _window.ShowPage("model");
        _window.ModelPage.ShowStage(index);
        return true;
    });

    /// <summary>What a click on a row of the Model page's films table does: that film on the picture.</summary>
    public Task<bool> Film(int number) => Ui(() =>
    {
        _window.ShowPage("model");
        if (!_window.ModelPage.PickFilm(number)) throw new ArgumentException($"no film {number}: the films are 1 to {AppState.Current.Model?.Films.Count ?? 0}");
        return true;
    });

    /// <summary>A region picked by its name (G2-03), as a click on it on the Model page; no name drops the pick.</summary>
    public Task<bool> Pick(string? name = null) => Ui(() =>
    {
        if (!_window.ModelPage.PickRegion(name)) throw new ArgumentException($"no region named '{name}'");
        return true;
    });

    /// <summary>What a box drawn on the picture, a name typed and Add do: x, y, width, height in golden pixels.</summary>
    public Task<bool> AddRegion(int x, int y, int width, int height, string? name = null, string? group = null) => Ui(() =>
    {
        _window.ShowPage("model");
        if (!_window.ModelPage.AddRegion(x, y, width, height, name, group)) throw new ArgumentException(_window.ModelPage.StatusLine);
        return true;
    });

    /// <summary>What dragging a box on the picture does (golden pixels): the box waits for a name, a group and Add (`click AddRegionButton`).</summary>
    public Task<bool> DrawBox(int x, int y, int width, int height) => Ui(() =>
    {
        _window.ShowPage("model");
        if (!_window.ModelPage.HasDraft) _window.ModelPage.NewRegion();    // what + over the regions table does first
        _ = _window.ModelPage.DrawBox(new OpenCvSharp.Rect(x, y, width, height));   // film 1's golden first when needed: waitIdle
        return true;
    });

    /// <summary>What the settings button of pipeline step 2 or 3 does: the step shown and its config opened (then `click` / `set` in it).</summary>
    public Task<bool> Config(int stage) => Ui(() =>
    {
        _window.ShowPage("model");
        _window.ModelPage.ShowConfig(stage);
        return true;
    });

    /// <summary>What + in the groups table does: a new, empty group. Returns its name.</summary>
    public Task<string> AddGroup() => Ui(() => _window.ModelPage.AddGroup()?.Name ?? throw new ArgumentException("no model, or busy"));

    /// <summary>What the bin of the groups table does: the group goes, its regions are left in no group.</summary>
    public Task<bool> DeleteGroup(string name) => Ui(() =>
    {
        RoiGroup group = AppState.Current.Model?.Groups.FirstOrDefault(g => g.Name == name) ?? throw new ArgumentException($"no group named '{name}'");
        _window.ModelPage.DeleteGroup(group);
        return true;
    });

    /// <summary>What picking a group in the regions table (step 2) does: region <paramref name="name"/> moves to group <paramref name="group"/> ("" for none).</summary>
    public Task<bool> MoveRegion(string name, string group) => Ui(() =>
    {
        PrintRoi roi = AppState.Current.Model?.Rois.FirstOrDefault(r => r.Name == name) ?? throw new ArgumentException($"no region named '{name}'");
        if (!_window.ModelPage.MoveToGroup(roi, group)) throw new ArgumentException($"no group named '{group}'");
        return true;
    });

    /// <summary>What a rename in the Model page's groups table (step 3) does: group <paramref name="name"/> (G2) is called <paramref name="newName"/>.</summary>
    public Task<bool> RenameGroup(string name, string newName) => Ui(() =>
    {
        if (!_window.ModelPage.RenameGroup(name, newName)) throw new ArgumentException($"no group named '{name}'");
        return true;
    });

    /// <summary>What a rename in the Model page's regions table does: the region <paramref name="name"/> is called <paramref name="newName"/>.</summary>
    public Task<bool> Rename(string name, string newName) => Ui(() =>
    {
        if (!_window.ModelPage.RenameRegion(name, newName)) throw new ArgumentException($"no region named '{name}'");
        return true;
    });

    /// <summary>Waits until the Model page is done (teaching, finding regions), then returns the state.</summary>
    public async Task<object> WaitIdle(int timeoutMs = 600000)
    {
        DateTime until = DateTime.Now.AddMilliseconds(timeoutMs);
        await Task.Delay(50);                                               // let a click just sent start its work
        while (await Ui(() => _window.ModelPage.Busy))
        {
            if (DateTime.Now > until) throw new TimeoutException($"still busy after {timeoutMs} ms");
            await Task.Delay(100);
        }
        return await State();
    }

    /// <summary>
    /// A PNG of the window ("window"), of the page shown ("page") or of the Model page's picture ("picture"), drawn
    /// by WPF itself. A minimised window is opened off screen without being activated for the drawing, then minimised
    /// again: it never shows and never takes the focus. Returns the full path.
    /// </summary>
    public Task<string> Screenshot(string path, string what = "window") => Ui(() =>
    {
        bool minimised = _window.WindowState == WindowState.Minimized;
        IntPtr handle = new WindowInteropHelper(_window).Handle;
        var saved = new WindowPlacement { Length = Marshal.SizeOf<WindowPlacement>() };
        if (minimised)
        {
            GetWindowPlacement(handle, ref saved);
            WindowPlacement away = saved;
            int w = saved.Normal.Right - saved.Normal.Left, h = saved.Normal.Bottom - saved.Normal.Top;
            away.Normal = new Rect32 { Left = -32000, Top = -32000, Right = -32000 + w, Bottom = -32000 + h };
            away.ShowCmd = ShowNoActivate;
            SetWindowPlacement(handle, ref away);
            _window.UpdateLayout();
        }
        try
        {
            FrameworkElement target = what switch
            {
                "window" => (FrameworkElement)_window.Content,
                "page" => (FrameworkElement)_window.PageHostContent,
                "picture" => _window.ModelPage.Viewer,
                _ => throw new ArgumentException("what is window, page or picture")
            };
            target.UpdateLayout();
            DpiScale dpi = VisualTreeHelper.GetDpi(target);
            int width = (int)Math.Ceiling(target.ActualWidth * dpi.DpiScaleX), height = (int)Math.Ceiling(target.ActualHeight * dpi.DpiScaleY);
            if (width < 1 || height < 1) throw new InvalidOperationException($"'{what}' has no size on screen");
            var bitmap = new RenderTargetBitmap(width, height, 96 * dpi.DpiScaleX, 96 * dpi.DpiScaleY, PixelFormats.Pbgra32);
            var drawing = new DrawingVisual();
            using (DrawingContext dc = drawing.RenderOpen())
            {
                dc.DrawRectangle(Brushes.White, null, new Rect(0, 0, target.ActualWidth, target.ActualHeight));
                dc.DrawRectangle(new VisualBrush(target), null, new Rect(0, 0, target.ActualWidth, target.ActualHeight));
            }
            bitmap.Render(drawing);
            string full = Path.GetFullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bitmap));
            using (FileStream file = File.Create(full)) png.Save(file);
            return full;
        }
        finally
        {
            if (minimised)
            {
                saved.ShowCmd = ShowMinNoActive;
                SetWindowPlacement(handle, ref saved);
            }
        }
    });

    // ------------------------------------------------------------------ finding controls

    /// <summary>Every control of the window and of the page shown, depth first.</summary>
    private IEnumerable<FrameworkElement> All()
    {
        var stack = new Stack<object>();
        stack.Push(_window);
        while (stack.Count > 0)
        {
            object node = stack.Pop();
            if (node is FrameworkElement fe) yield return fe;
            if (node is DependencyObject d)
                foreach (object child in LogicalTreeHelper.GetChildren(d)) stack.Push(child);
        }
    }

    private static string NameOf(FrameworkElement c) =>
        !string.IsNullOrEmpty(c.Name) ? c.Name : c is ContentControl { Content: string text } ? text : "";

    /// <summary>A control by its x:Name, or a button by its text.</summary>
    private FrameworkElement Find(string name)
    {
        List<FrameworkElement> all = All().ToList();
        return all.FirstOrDefault(c => c.Name == name)
               ?? all.FirstOrDefault(c => c is ButtonBase { Content: string text } && string.Equals(text, name, StringComparison.OrdinalIgnoreCase))
               ?? throw new ArgumentException($"no control named '{name}' on the window or the page shown ({_window.PageName})");
    }

    // ------------------------------------------------------------------ Win32 for the minimised screenshot

    private const int ShowNoActivate = 4, ShowMinNoActive = 7;               // SW_SHOWNOACTIVATE, SW_SHOWMINNOACTIVE

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect32 { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point32 { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowPlacement
    {
        public int Length, Flags, ShowCmd;
        public Point32 Min, Max;
        public Rect32 Normal;
    }

    [DllImport("user32.dll")]
    private static extern bool GetWindowPlacement(IntPtr hWnd, ref WindowPlacement placement);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPlacement(IntPtr hWnd, ref WindowPlacement placement);
}
