using System.Text.Json;

namespace LineCameraLab;

/// <summary>
/// The lab's one window: Teach (films -> golden, regions, groups, InkProb and the maps -> a model, saved by itself) and
/// Inspect (that model against a frame), a bar on top to go from one to the other. Both parts live the whole run, each
/// with its own Python worker and automation pipe, so going back and forth keeps what each shows. Inspect, shown
/// again, opens the model Teach saved since.
/// </summary>
public sealed class LabForm : Form
{
    /// <summary>The window's own settings folder (its size, the part shown), beside the parts' LabTeach and LabInspect.</summary>
    public const string Part = "Lab";

    private readonly TeachForm _teach = new();
    private readonly InspectForm _inspect = new();
    private readonly Button _teachTab = Tab("Teach", "lab.teach");
    private readonly Button _inspectTab = Tab("Inspect", "lab.inspect");
    private readonly Button _restart = Tab("Restart backend", "lab.restart");   // the Python worker of the part in front
    private readonly LabSettings _settings = LabSettings.Load();
    private Form _shown;

    public LabForm()
    {
        Text = "Line camera lab  -  C# UI / Python backend";
        BackColor = Noir.Bg;
        ForeColor = Noir.Text;
        Font = Noir.Body;
        ClientSize = new Size(1500, 940);
        StartPosition = FormStartPosition.CenterScreen;
        Restore();

        var body = new Panel { Dock = DockStyle.Fill, BackColor = Noir.Bg };
        body.Controls.Add(_teach);
        body.Controls.Add(_inspect);
        var bar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top, Height = 38, WrapContents = false, BackColor = Noir.Panel, Padding = new Padding(12, 5, 12, 0),
        };
        bar.Controls.Add(_teachTab);
        bar.Controls.Add(_inspectTab);
        bar.Controls.Add(_restart);
        bar.Controls.Add(new Label
        {
            Text = "Teach makes the model and saves it by itself; Inspect opens the model Teach saved last.",
            AutoSize = true, ForeColor = Noir.Muted, Margin = new Padding(12, 7, 0, 0),
        });
        Controls.Add(body);                                          // filled first, so the bar docks above it
        Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Noir.LineStrong });
        Controls.Add(bar);

        _shown = _settings.Part == "inspect" ? _inspect : _teach;
        _teachTab.Click += async (_, _) => await ShowPartAsync(_teach);
        _inspectTab.Click += async (_, _) => await ShowPartAsync(_inspect);
        _restart.Width = 150;
        PaintTab(_restart, false);
        _restart.Click += async (_, _) => await ((ILabWindow)_shown).RestartBackendAsync();
        _teach.ShowMe = () => _ = ShowPartAsync(_teach);
        _inspect.ShowMe = () => _ = ShowPartAsync(_inspect);
        HandleCreated += (_, _) => Noir.DarkTitleBar(Handle);
        Load += (_, _) =>
        {
            // both parts start now (their workers, the model, the picture of the last run), only one is in front
            _teach.Show();
            _inspect.Show();
            Front(_shown);
        };
        FormClosing += (_, _) =>
        {
            Remember();
            _teach.Close();                                          // each saves its settings, stops its worker
            _inspect.Close();
        };
    }

    /// <summary>A part in front; Inspect opens the model Teach saved since it last looked.</summary>
    private async Task ShowPartAsync(Form part)
    {
        Front(part);
        if (part == _inspect) await _inspect.ShownAgainAsync();
    }

    private void Front(Form part)
    {
        _shown = part;
        _teach.Visible = part == _teach;
        _inspect.Visible = part == _inspect;
        PaintTab(_teachTab, part == _teach);
        PaintTab(_inspectTab, part == _inspect);
    }

    private static Button Tab(string text, string name)
    {
        var b = new Button
        {
            Text = text, Name = name, Width = 120, Height = 28, FlatStyle = FlatStyle.Flat, Font = Noir.Bold,
            Margin = new Padding(0, 0, 6, 0), Cursor = Cursors.Hand, TabStop = false,
        };
        b.FlatAppearance.BorderColor = Noir.LineStrong;
        return b;
    }

    /// <summary>The part in front reads as paper, as a stage picked in the pipeline; the other as a button.</summary>
    private static void PaintTab(Button tab, bool on)
    {
        tab.BackColor = on ? Noir.Paper : Noir.Black;
        tab.ForeColor = on ? Noir.Black : Noir.Head;
        tab.FlatAppearance.MouseOverBackColor = on ? Noir.Paper : Noir.Line;
        tab.FlatAppearance.MouseDownBackColor = Noir.Paper;
    }

    private void Restore()
    {
        if (_settings.Window is { Length: 4 } w)
        {
            var bounds = new Rectangle(w[0], w[1], w[2], w[3]);
            if (Screen.AllScreens.Any(sc => sc.WorkingArea.IntersectsWith(bounds)))   // not on a screen gone since
            {
                StartPosition = FormStartPosition.Manual;
                Bounds = bounds;
            }
        }
        if (_settings.Maximized) WindowState = FormWindowState.Maximized;
    }

    private void Remember()
    {
        _settings.Part = _shown == _inspect ? "inspect" : "teach";
        _settings.Maximized = WindowState == FormWindowState.Maximized;
        var b = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
        _settings.Window = new[] { b.X, b.Y, b.Width, b.Height };
        _settings.Save();
    }
}

/// <summary>The window's own: where it was, and which part was in front.</summary>
public sealed class LabSettings
{
    public string Part { get; set; } = "teach";              // "teach" or "inspect"
    public int[]? Window { get; set; }                       // x, y, w, h when not maximised
    public bool Maximized { get; set; }

    private static readonly string FilePath = Path.Combine(LabApp.DataFolderOf(LabForm.Part), "settings.json");
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static LabSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<LabSettings>(File.ReadAllText(FilePath), Options) ?? new LabSettings();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
        return new LabSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Options));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
