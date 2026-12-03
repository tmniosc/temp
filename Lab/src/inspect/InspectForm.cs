using System.Text.Json;

namespace LineCameraLab;

/// <summary>
/// Inspect, Phần 2 of the lab (a part of its window, LabForm): a model saved by Teach against a frame from a file (a line-scan picture, or a
/// test case written by tools/run_cases.py). The Python worker aligns it onto the golden, pulls every region back
/// onto it, compares it with each region's tolerance, names the blobs left and decides PASS / FAIL; each of those
/// steps is a stage of the pipeline, its picture on the map when it is clicked. What is chosen is kept for the next
/// run (Settings).
/// </summary>
public sealed class InspectForm : Form, ILabWindow
{
    private const int SideWidth = 372;            // controls inside the side panel

    private const int ModelStage = 0;
    private const int FrameStage = 1;
    private const int AlignStage = 2;
    private const int ShiftStage = 3;
    private const int CompareStage = 4;
    private const int BlobStage = 5;
    private const int ResultStage = 6;

    private readonly MapView _map = new() { Dock = DockStyle.Fill, Placeholder = "Starting Python worker..." };
    private readonly Label _modelFile = new();
    private readonly PipelineView _pipeline = new();
    private readonly ViewBar _views = new(SideWidth);
    private readonly Label _info = new();
    private readonly Label _status = new();
    private readonly Label _frameFile = new();

    // 6 · Result: the whole frame and every defect card in a table, the row picked on the map (drawn white)
    private readonly ListView _cardList = new()
    {
        View = View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = false, OwnerDraw = true,
        HeaderStyle = ColumnHeaderStyle.None, BorderStyle = BorderStyle.FixedSingle, BackColor = Noir.Black,
        ForeColor = Noir.Text, Width = SideWidth, Height = 230, Name = "cards", Visible = false, Margin = new Padding(0, 0, 0, 4),
    };
    private bool _fillingCards;

    /// <summary>One colour a kind of defect, as 6 · Result paints them (draw.py CODE_COLOUR).</summary>
    private static readonly Dictionary<string, Color> DefectColour = new()
    {
        ["Open"] = Color.FromArgb(235, 60, 60), ["Short"] = Color.FromArgb(200, 60, 200), ["Missing"] = Color.FromArgb(50, 120, 255),
        ["Void"] = Color.FromArgb(230, 220, 0), ["Spot"] = Color.FromArgb(255, 150, 0), ["NoMatch"] = Color.FromArgb(0, 200, 220),
        ["InkLow"] = Color.FromArgb(170, 160, 255), ["InkHigh"] = Color.FromArgb(170, 110, 60),
    };
    // the table's column titles, drawn here: Windows' own header paints white past the columns (over the scroll bar)
    private readonly Panel _cardHead = new() { Width = SideWidth, Height = 22, Visible = false, Margin = new Padding(0, 2, 0, 0) };
    // which defects the table shows: all, or one kind ("Open", "Spot"...), kept from one frame to the next
    private readonly ComboBox _cardKind = new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 20,
        BackColor = Noir.Black, ForeColor = Noir.Text, Width = SideWidth - 136, Name = "cards.kind", Visible = false, Margin = new Padding(0, 2, 6, 2),
    };
    private string? _cardFilter;                  // null: every kind
    private Button? _wholeFrame;                  // the result on the whole frame (not one defect) on the map
    private bool _showingWhole = true;
    private FlowLayoutPanel? _cardBar;            // 6 · Result's box: the kind list and Whole frame, the titles, the table
    private readonly ToolTip _tip = new();
    private readonly Shots _shots = new();
    private readonly Dictionary<int, GroupLimits> _groupLimits = new();   // of the model open (set in Teach)
    private readonly Dictionary<int, string> _viewOf = new();    // the view last picked on each stage
    private readonly InspectSettings _settings = InspectSettings.Load();

    private PythonBackend? _backend;
    private JsonElement? _model;                  // the openModel reply
    private DateTime _modelSaved;                 // when its model.json was written, as opened (or as we wrote it)
    private JsonElement? _result;                 // the last inspect reply
    private string? _frame;                       // the frame file inspected
    private int _seq;                             // drops stale replies
    private int _busy;                            // backend calls under way (UI thread only)
    private AutomationServer? _automation;

    /// <summary>This part's name: its automation pipe, its settings folder, its worker's pictures.</summary>
    public const string Part = "LabInspect";

    /// <summary>Brings this part to the front of the lab (automation's `do show`); set by LabForm.</summary>
    public Action? ShowMe { get; set; }

    public InspectForm()
    {
        Text = "Line camera lab · Inspect  -  C# UI / Python backend";
        BackColor = Noir.Bg;
        ForeColor = Noir.Text;
        Font = Noir.Body;
        TopLevel = false;                         // a part of the lab's window (LabForm), shown or hidden by its bar
        FormBorderStyle = FormBorderStyle.None;
        Dock = DockStyle.Fill;

        Restore();
        BuildLayout();
        (_pipeline.Name, _map.Name) = ("pipeline", "map");
        if (AutomationServer.Enabled) _automation = new AutomationServer(this, Part);
        _pipeline.Selected = Math.Clamp(_settings.Stage, 0, ResultStage);
        Load += async (_, _) => await StartBackendAsync();
        FormClosing += (_, _) => Remember();
        FormClosed += (_, _) =>
        {
            _automation?.Dispose();
            _backend?.Dispose();
            _map.Shot = null;
            _shots.Dispose();
        };
    }

    // ======================= SETTINGS =======================
    private void Restore()
    {
        var s = _settings;
        _frame = s.Frame;
    }

    private void Remember()
    {
        var s = _settings;
        s.Model = _model?.Str("folder") ?? s.Model;
        s.Frame = _frame;
        s.Stage = _pipeline.Selected;
        s.Save();
    }

    // ======================= LAYOUT =======================
    private void BuildLayout()
    {
        var mapPanel = new Panel { Dock = DockStyle.Fill, BackColor = Noir.Black };
        mapPanel.Controls.Add(_map);

        var right = new Panel { Dock = DockStyle.Right, Width = SideWidth + 40, BackColor = Noir.Panel };
        var side = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(12, 4, 12, 12),
            AutoScroll = true,
            BackColor = Noir.Panel,
        };
        var edge = new Panel { Dock = DockStyle.Right, Width = 1, BackColor = Noir.LineStrong };

        // ---- the model taught by Teach
        side.Controls.Add(Header("Model"));
        Muted(_modelFile, 18);
        side.Controls.Add(_modelFile);
        side.Controls.Add(Btn("Load model", SideWidth, LoadModelAsync));
        _tip.SetToolTip(_modelFile, "The model Teach saved last (it saves after every change, the groups' limits too): Load model opens it again.");

        // ---- the frame: a picture from a file (the test cases too: tools/run_cases.py writes them to inputs/cases)
        side.Controls.Add(Header("Frame"));
        Muted(_frameFile, 18);
        side.Controls.Add(_frameFile);
        side.Controls.Add(Row(Btn("Open frame...", (SideWidth - 6) / 2, OpenFrameDialogAsync), Btn("Inspect", (SideWidth - 6) / 2, InspectAsync)));

        // ---- the pipeline (its own column, left of the map): one box a step of the inspection, click one to show it
        _pipeline.AddStage("0 · Model", "golden, regions, InkProb");
        _pipeline.AddStage("1 · Frame", "what is inspected");
        _pipeline.AddStage("2 · Align", "the frame onto the golden");
        _pipeline.AddStage("3 · Local shifts", "each region pulled back");
        _pipeline.AddStage("4 · Compare", "missing and extra ink, with tolerance");
        _pipeline.AddStage("5 · Blobs", "what is left, named");
        _pipeline.AddStage("6 · Result", "PASS / FAIL");
        _pipeline.StageClicked += _ => { ShowViews(); Remember(); };

        side.Controls.Add(Header("Stage"));
        side.Controls.Add(_views);
        _views.ViewPicked += async name => await ShowShotAsync(name);

        foreach (var (text, width) in new[] { ("#", 36), ("Defect", 74), ("Region", 74), ("Area px", 54), ("At (x, y)", 96) })
            _cardList.Columns.Add(text, width);
        // the last column takes the width left, so no blank header (drawn white by Windows) shows after it
        void FillLastColumn()
        {
            int used = _cardList.Columns.Cast<ColumnHeader>().Take(_cardList.Columns.Count - 1).Sum(c => c.Width);
            int left = _cardList.ClientSize.Width - used;
            if (left > 20 && _cardList.Columns[^1].Width != left) _cardList.Columns[^1].Width = left;
        }
        _cardList.ClientSizeChanged += (_, _) => FillLastColumn();
        _cardList.HandleCreated += (_, _) => FillLastColumn();
        _cardHead.Paint += (_, e) =>
        {
            e.Graphics.Clear(Noir.Panel);
            int x = 1;
            foreach (ColumnHeader c in _cardList.Columns)
            {
                TextRenderer.DrawText(e.Graphics, c.Text, Noir.Small, new Rectangle(x + 4, 0, c.Width - 6, _cardHead.Height),
                    Noir.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
                x += c.Width;
            }
            using var line = new Pen(Noir.LineStrong);
            e.Graphics.DrawLine(line, 0, _cardHead.Height - 1, _cardHead.Width, _cardHead.Height - 1);
        };
        _cardList.ColumnWidthChanged += (_, _) => _cardHead.Invalidate();
        _cardList.DrawSubItem += (_, e) =>
        {
            bool on = e.Item?.Selected == true;
            using (var fill = new SolidBrush(on ? Noir.Paper : Noir.Black)) e.Graphics.FillRectangle(fill, e.Bounds);
            // the Defect column in its kind's colour, as on the picture (a swatch where the row is picked)
            var colour = e.ColumnIndex == 1 && DefectColour.TryGetValue(e.SubItem?.Text ?? "", out var c) ? c : (Color?)null;
            if (colour is { } k && on)
                using (var swatch = new SolidBrush(k)) e.Graphics.FillRectangle(swatch, e.Bounds.X + 1, e.Bounds.Y + 3, 3, e.Bounds.Height - 6);
            TextRenderer.DrawText(e.Graphics, e.SubItem?.Text, on ? Noir.Bold : Noir.Body, new Rectangle(e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Width - 8, e.Bounds.Height),
                on ? Noir.Black : colour ?? Noir.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        };
        _cardList.SelectedIndexChanged += async (_, _) =>
        {
            if (_fillingCards || _cardList.SelectedItems.Count != 1) return;
            _showingWhole = false;                                    // a defect on the map, not the whole frame
            await ShowShotAsync((string)_cardList.SelectedItems[0].Tag!);
        };
        _cardKind.DrawItem += (_, e) =>
        {
            if (e.Index < 0) return;
            bool on = (e.State & DrawItemState.Selected) != 0;
            using (var fill = new SolidBrush(on ? Noir.Paper : Noir.Black)) e.Graphics.FillRectangle(fill, e.Bounds);
            string text = _cardKind.Items[e.Index]?.ToString() ?? "";
            // a small square in the kind's colour, as the mask paints it ("All defects" has none)
            if (DefectColour.TryGetValue(text.Split(' ')[0], out var colour))
                using (var dot = new SolidBrush(colour))
                    e.Graphics.FillRectangle(dot, e.Bounds.X + 6, e.Bounds.Y + (e.Bounds.Height - 10) / 2, 10, 10);
            TextRenderer.DrawText(e.Graphics, text, Noir.Body, new Rectangle(e.Bounds.X + 22, e.Bounds.Y, e.Bounds.Width - 24, e.Bounds.Height),
                on ? Noir.Black : Noir.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        };
        _cardKind.SelectedIndexChanged += (_, _) =>
        {
            if (_fillingCards || _cardKind.SelectedIndex < 0) return;
            _cardFilter = _cardKind.SelectedIndex == 0 ? null : ((string)_cardKind.SelectedItem!).Split(' ')[0];
            ShowCards();
        };
        _wholeFrame = Btn("Whole frame", 130, ShowWholeFrameAsync);
        _wholeFrame.Margin = new Padding(0, 2, 0, 2);               // with the kind list: the side panel's full width
        // the kind list and Whole frame on one line, the titles, the table: one box, shown with 6 · Result only
        _cardBar = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Margin = new Padding(0), Visible = false,
        };
        _cardKind.Visible = _cardHead.Visible = _cardList.Visible = true;
        _cardBar.Controls.Add(Row(_cardKind, _wholeFrame));
        _cardBar.Controls.Add(_cardHead);
        _cardBar.Controls.Add(_cardList);
        side.Controls.Add(_cardBar);
        _info.AutoSize = false;
        _info.Size = new Size(SideWidth, 220);
        _info.ForeColor = Noir.Text;
        side.Controls.Add(_info);

        var foot = new Panel { Dock = DockStyle.Bottom, Height = 60, Padding = new Padding(12, 0, 28, 12), BackColor = Noir.Panel };
        _status.AutoSize = false;
        _status.Dock = DockStyle.Fill;
        _status.Padding = new Padding(0, 6, 0, 4);
        _status.ForeColor = Noir.Muted;
        foot.Controls.Add(_status);
        foot.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Noir.Line });

        right.Controls.Add(foot);
        right.Controls.Add(side);
        side.BringToFront();
        Noir.Apply(right);

        Controls.Add(mapPanel);
        Controls.Add(edge);
        Controls.Add(right);
        Controls.Add(_pipeline.InColumn());                          // left of the map
        ShowFiles();
    }

    private static Label Header(string text) => Noir.CardHead(text, SideWidth);

    private static void Muted(Label l, int height)
    {
        l.AutoSize = false;
        l.Size = new Size(SideWidth, height);
        l.AutoEllipsis = true;
        l.ForeColor = Noir.Muted;
    }

    private static Button Btn(string text, int width, Func<Task> click)
    {
        var b = new Button { Text = text, Name = text, Width = width, Height = 28, Margin = new Padding(0, 2, 6, 2) };
        b.Click += async (_, _) => await click();
        return b;
    }

    private static FlowLayoutPanel Row(params Control[] controls)
    {
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 2, 0, 2) };
        row.Controls.AddRange(controls);
        return row;
    }

    /// <summary>The model and the case or frame chosen, in the side panel.</summary>
    private void ShowFiles()
    {
        _modelFile.Text = _model?.Str("folder") ?? "(no model yet: teach one in the Teach tab, then Load model)";
        _tip.SetToolTip(_modelFile, _modelFile.Text);
        _frameFile.Text = _frame ?? "(Open frame... a picture; the test cases: tools/run_cases.py, then inputs/cases)";
        _tip.SetToolTip(_frameFile, _frameFile.Text);
    }

    // ======================= BACKEND =======================
    private async Task StartBackendAsync()
    {
        _busy++;
        try
        {
            _backend?.Dispose();
            _backend = null;
            _status.Text = "Starting Python worker...";
            _backend = await LabWorker.StartAsync(this, line => _status.Text = line, Part);
            _status.Text = "";
            // what was open last run
            // the model Teach saved last, else the one open last time
            if ((LabApp.CurrentModel ?? (Directory.Exists(_settings.Model) ? _settings.Model : null)) is { } folder)
                await OpenModelCoreAsync(folder);
            ShowFiles();
            if (_model is null)
            {
                _map.Placeholder = "No model yet: teach one in the Teach tab, then Load model";
                _map.Invalidate();
            }
            else if (File.Exists(_frame)) await InspectCoreAsync();
            else ShowViews();
        }
        catch (Exception ex)
        {
            _status.Text = "Backend failed: " + ex.Message;
        }
        finally { _busy--; }
    }

    // ======================= MODEL, PLATE, FRAME =======================
    /// <summary>The model Teach saved last, opened (again): what was changed in Teach since comes over; the
    /// case or frame chosen is inspected again with it.</summary>
    private async Task LoadModelAsync()
    {
        if (LabApp.CurrentModel is not { } folder)
        {
            _status.Text = "No model yet: the Teach tab saves one as soon as it has taught (Browse... a golden).";
            return;
        }
        await OpenModelAsync(folder);
    }

    /// <summary>Inspect shown again (its tab picked): a model Teach saved since the one open was opened (another, or
    /// the same taught again) is opened, and the frame inspected again with it.</summary>
    public async Task ShownAgainAsync()
    {
        if (_backend is null || _busy > 0 || LabApp.CurrentModel is not { } folder) return;
        bool same = _model?.Str("folder") is { } open
                    && string.Equals(Path.GetFullPath(open), Path.GetFullPath(folder), StringComparison.OrdinalIgnoreCase);
        if (same && ModelSaved(folder) <= _modelSaved) return;
        await OpenModelAsync(folder);
    }

    private static DateTime ModelSaved(string folder)
    {
        string json = Path.Combine(folder, "model.json");
        return File.Exists(json) ? File.GetLastWriteTimeUtc(json) : default;
    }

    private async Task OpenModelAsync(string folder)
    {
        _busy++;
        try
        {
            await OpenModelCoreAsync(folder);
            if (_model is not null && File.Exists(_frame)) await InspectCoreAsync();
        }
        finally { _busy--; }
    }

    private async Task OpenModelCoreAsync(string folder)
    {
        _modelSaved = ModelSaved(folder);
        if (_backend is null) { _status.Text = "Backend is not running."; return; }
        try
        {
            var r = await _backend.OpenModelAsync(folder);
            Forget();
            _model = r;
            _map.Shot = null;
            _shots.Set(r.GetProperty("pictures"));
            _groupLimits.Clear();
            foreach (var g in r.GetProperty("groups").EnumerateArray())
                _groupLimits[g.Int("group")] = new GroupLimits(g.Num("tolerance"), g.Int("minArea"), g.Int("minThickness"),
                    g.Num("matchMin"), g.Num("inkMin"), g.Num("inkMax"));
            _pipeline.SetDetail(ModelStage, $"{r.Int("width")} × {r.Int("height")} px · {r.Int("rois")} regions · "
                + $"{r.Int("taught")} films taught");
            _status.Text = "";
            ShowFiles();
            ShowViews();
            Remember();
        }
        catch (Exception ex)
        {
            _status.Text = "Open model failed: " + ex.Message;
        }
    }

    private async Task OpenFrameDialogAsync()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "A frame to inspect: a film as big as the golden",
            Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff|All files|*.*",
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        await FrameAsync(dlg.FileName);
    }

    private async Task FrameAsync(string path)
    {
        _frame = Path.GetFullPath(path);
        ShowFiles();
        await InspectAsync();
    }

    // ======================= INSPECT =======================
    /// <summary>The last inspection no longer holds: its pictures go, the model's stay.</summary>
    private void Forget()
    {
        _seq++;
        _result = null;
        _map.Shot = null;
        _shots.Dispose();
        if (_model is { } m) _shots.Set(m.GetProperty("pictures"));
        for (int i = FrameStage; i <= ResultStage; i++) _pipeline.SetDetail(i, "not inspected yet");
    }

    private async Task InspectAsync()
    {
        _busy++;
        try { await InspectCoreAsync(); }
        finally { _busy--; }
    }

    private async Task InspectCoreAsync()
    {
        if (_backend is null) { _status.Text = "Backend is not running."; return; }
        if (_model is null) { _status.Text = "Load model first: teach one in the Teach tab."; return; }
        if (_frame is null) { _status.Text = "Open frame... a picture to inspect."; return; }
        Forget();
        int seq = _seq;
        string what = Path.GetFileName(_frame);
        _status.Text = $"Inspecting {what}: align, pull each region back, compare, name the blobs...";
        try
        {
            var r = await _backend.InspectAsync(_frame);
            if (seq != _seq) return;
            _result = r;
            var pictures = new Dictionary<string, string>();
            foreach (var p in _model!.Value.GetProperty("pictures").EnumerateObject()) pictures[p.Name] = p.Value.GetString()!;
            foreach (var p in r.GetProperty("pictures").EnumerateObject()) pictures[p.Name] = p.Value.GetString()!;
            _map.Shot = null;                                         // let go before the old pictures are disposed
            _shots.Set(JsonSerializer.SerializeToElement(pictures));
            ShowDetails(r);
            _status.Text = $"{what}: {r.Str("summary")}";
            ShowViews();
            Remember();
        }
        catch (Exception ex)
        {
            if (seq == _seq) _status.Text = "Inspect failed: " + ex.Message;
        }
    }

    /// <summary>One line a stage, in the pipeline.</summary>
    private void ShowDetails(JsonElement r)
    {
        int failed = r.Get("failed")?.GetArrayLength() ?? 0, defects = r.Get("defects")?.GetArrayLength() ?? 0;
        _pipeline.SetDetail(FrameStage, Path.GetFileName(_frame!));
        _pipeline.SetDetail(AlignStage, r.Get("align") is { } a
            ? $"{a.Int("used")}/{a.Int("tried")} anchors · score {a.Num("score"):0.00}" + (r.Get("located")?.GetBoolean() == true ? "" : " · not found")
            : "not found");
        bool located = r.Get("located")?.GetBoolean() == true;
        _pipeline.SetDetail(ShiftStage, located ? "each region matched again near its place" : "the frame was not located");
        _pipeline.SetDetail(CompareStage, located ? $"{failed} region{(failed == 1 ? "" : "s")} off" : "-");
        _pipeline.SetDetail(BlobStage, r.Get("blobs") is { } b
            ? $"{defects} defect{(defects == 1 ? "" : "s")} of {b.Int("all")} blobs ({b.Int("dropped")} dropped)" : "-");
        string verdict = r.Get("passed")?.GetBoolean() == true ? "PASS" : "FAIL";
        _pipeline.SetDetail(ResultStage, verdict);
    }

    /// <summary>What the stage shown measured, in lines.</summary>
    private string StageText(int stage)
    {
        string nl = Environment.NewLine;
        if (stage == ModelStage)
        {
            if (_model is not { } m) return "No model: teach one in the Teach tab, then Load model.";
            return $"{m.Int("width")} × {m.Int("height")} px · Otsu {m.Int("threshold")} · {(m.Get("inkIsDark")?.GetBoolean() == true ? "dark" : "bright")} ink"
                + nl + $"{m.Int("taught")} films taught · {m.Int("rois")} regions" + nl
                + string.Join(nl, m.GetProperty("groups").EnumerateArray().Select(g =>
                    (g.Int("group") == 0 ? "ungrouped" : $"G{g.Int("group")}") + $": {g.Int("regions")} regions, "
                    + (_groupLimits.TryGetValue(g.Int("group"), out var lim) ? lim.ToString() : "")));
        }
        if (_result is not { } r) return "Not inspected yet: pick a test case or Open frame...";
        bool located = r.Get("located")?.GetBoolean() == true;
        switch (stage)
        {
            case FrameStage:
                return $"Frame {_frame}";
            case AlignStage:
                return (r.Get("align") is { } a ? Reply.Alignment(a) : "")
                    + (located ? "" : nl + "not located: " + r.Str("reason"))
                    + nl + $"locate {r.Num("locateMs"):0} ms";
            case ShiftStage:
                return "Each region is matched again within ±8 px of where the frame's alignment puts it, and compared "
                    + "where it fits best. Arrows: the shift of each region, 10× longer." + nl
                    + Lines(r.Get("failed"), f => $"{f.Str("region")}: shift ({f.GetProperty("shift")[0]}, {f.GetProperty("shift")[1]}) px", 8);
            case CompareStage:
                return "Golden ink missing in the frame (red) and extra ink (blue), what is left beyond each region's "
                    + "tolerance band (Trace 1 px, Pad 2.5 px, others 2 px)." + nl + $"compare {r.Num("compareMs"):0} ms" + nl
                    + Lines(r.Get("failed"), f => $"{f.Str("region")}: match {f.Num("match"):0.00}, ink {f.Num("inkRatio"):0.00}", 8);
            case BlobStage:
                return (r.Get("blobs") is { } b ? $"{b.Int("all")} blobs, {b.Int("dropped")} dropped by the size limits (grey); "
                        + "the rest named by what they do to the print." + nl : "")
                    + Lines(r.Get("defects"), d => $"{d.Str("code")} in {d.Str("region")}: {d.Int("area")} px at ({d.Int("x")}, {d.Int("y")})", 10);
            default:
                return r.Str("summary") + (r.Str("reason") is { Length: > 0 } why ? nl + why : "") + nl
                    + "colours: Open red, Short magenta, Missing blue, Void yellow, Spot orange; whole region: NoMatch cyan, "
                    + "InkLow lavender, InkHigh brown" + nl
                    + Lines(r.Get("failed"), f => $"{f.Str("region")} {f.Str("code")}: {f.Str("reason")}", 8);
        }
    }

    private static string Lines(JsonElement? list, Func<JsonElement, string> line, int most)
    {
        if (list is not { } l || l.GetArrayLength() == 0) return "";
        var all = l.EnumerateArray().ToArray();
        return string.Join(Environment.NewLine, all.Take(most).Select(line))
            + (all.Length > most ? Environment.NewLine + $"... {all.Length - most} more" : "");
    }

    /// <summary>The pictures of a stage, in the order they are offered.</summary>
    private IEnumerable<(string Name, string Text)> ViewsOf(int stage)
    {
        var all = stage switch
        {
            ModelStage => new[] { ("golden", "Golden"), ("regions", "Regions"), ("inkprob", "InkProb") },
            FrameStage => new[] { ("frame", "Frame") },
            AlignStage => new[] { ("coarse", "Coarse"), ("fine", "Fine"), ("second", "Second pass"), ("before_after", "Before / after") },
            ShiftStage => new[] { ("shifts", "Shifts") },
            CompareStage => new[] { ("compare", "Missing / extra") },
            BlobStage => new[] { ("blobs", "Blobs") },
            _ => Array.Empty<(string, string)>(),                  // Result: its radio beside the kind list, the table
        };
        return all.Where(v => _shots.PathOf(v.Item1) is not null);
    }

    /// <summary>6 · Result's table: the whole frame, then the defect cards (golden | film | missing / extra, zoomed),
    /// worst first; the row picked last on the map.</summary>
    private void ShowCards()
    {
        var cards = (_result?.Get("cards")?.EnumerateArray() ?? Enumerable.Empty<JsonElement>()).Select((c, i) => (c, i)).ToArray();
        _fillingCards = true;
        // the kinds found, with how many of each: the table shows one kind or all
        var kinds = cards.GroupBy(x => x.c.Str("code")).Select(g => $"{g.Key} ({g.Count()})").ToList();
        _cardKind.BeginUpdate();
        _cardKind.Items.Clear();
        _cardKind.Items.Add($"All defects ({cards.Length})");
        _cardKind.Items.AddRange(kinds.ToArray<object>());
        int shown = _cardFilter is null ? 0 : kinds.FindIndex(k => k.StartsWith(_cardFilter + " ")) + 1;
        _cardKind.SelectedIndex = shown;                              // 0 when that kind is not in this frame
        _cardKind.EndUpdate();
        string? filter = shown == 0 ? null : _cardFilter;
        _cardList.BeginUpdate();
        _cardList.Items.Clear();
        foreach (var (c, i) in cards.Where(x => filter is null || x.c.Str("code") == filter))
            _cardList.Items.Add(new ListViewItem(new[]
            {
                $"{i + 1}", c.Str("code"), c.Str("region"), $"{c.Int("area")}", $"({c.Int("x")}, {c.Int("y")})",
            }) { Tag = $"card_{i:00}" });
        _cardList.EndUpdate();
        _fillingCards = false;
        int width = _cardList.ClientSize.Width - _cardList.Columns.Cast<ColumnHeader>().Take(_cardList.Columns.Count - 1).Sum(c => c.Width);
        if (width > 20) _cardList.Columns[^1].Width = width;         // the scroll bar came or went
        // the defect picked last, if it is in the table; else the whole frame (Result) stays on the map
        var pick = _cardList.Items.Cast<ListViewItem>().FirstOrDefault(r => (string)r.Tag! == _viewOf.GetValueOrDefault(ResultStage));
        if (pick is null)
        {
            _ = ShowWholeFrameAsync();
            return;
        }
        pick.Selected = true;                                         // shows it (SelectedIndexChanged)
        pick.EnsureVisible();
    }

    /// <summary>6 · Result on the whole frame: every defect's pixels in its kind's colour; no row picked.</summary>
    private async Task ShowWholeFrameAsync()
    {
        _fillingCards = true;
        _cardList.SelectedItems.Clear();
        _fillingCards = false;
        _showingWhole = true;
        await ShowShotAsync("result");
    }

    /// <summary>The picture shown: the view of the stage, or 6 · Result's row.</summary>
    private string? ShownView => _pipeline.Selected != ResultStage ? _views.Selected
        : _cardList.SelectedItems.Count == 1 ? (string)_cardList.SelectedItems[0].Tag!
        : _showingWhole ? "result" : null;

    private void ShowViews()
    {
        int stage = _pipeline.Selected;
        _info.Text = StageText(stage);
        var views = ViewsOf(stage).ToArray();
        if (views.Length == 0 && stage != ResultStage) _map.Shot = null;
        _views.SetViews(views, _viewOf.GetValueOrDefault(stage));
        if (_cardBar is not null) _cardBar.Visible = stage == ResultStage;
        if (stage == ResultStage) ShowCards();
    }

    private async Task ShowShotAsync(string name)
    {
        int stage = _pipeline.Selected;
        _viewOf[stage] = name;
        _busy++;
        try
        {
            // a defect's zoomed card is drawn the first time it is picked
            if (name.StartsWith("card_") && _shots.PathOf(name) is null && _backend is not null)
                _shots.Add(name, (await _backend.CardAsync(int.Parse(name[5..]))).Str("picture"));
            var bmp = await _shots.GetAsync(name);
            if (_pipeline.Selected == stage && ShownView == name && bmp is not null && _shots.Holds(bmp)) _map.Shot = bmp;
            if (name.StartsWith("card_") && _result?.Get("cards") is { } cards)
            {
                var c = cards[int.Parse(name[5..])];
                _info.Text = StageText(stage) + Environment.NewLine + Environment.NewLine + "card: " + c.Str("text");
            }
            else _info.Text = StageText(stage);
        }
        catch (Exception ex)
        {
            _status.Text = $"Cannot show {name}: {ex.Message}";
        }
        finally { _busy--; }
    }

    // ======================= AUTOMATION =======================
    public Form Window => this;
    public MapView Map => _map;
    public PipelineView Pipeline => _pipeline;
    public bool Busy => _busy > 0;

    public Task RestartBackendAsync() => StartBackendAsync();

    /// <summary>Open a frame file and inspect it.</summary>
    public Task OpenAsync(string path) => FrameAsync(path);

    public IEnumerable<Control> AllControls()
    {
        var stack = new Stack<Control>(new[] { (Control)this });
        while (stack.Count > 0)
        {
            var c = stack.Pop();
            yield return c;
            foreach (Control child in c.Controls) stack.Push(child);
        }
    }

    /// <summary>This window's own commands (AUTOMATION.md). The slow ones start and return; waitIdle waits for them.</summary>
    public object? Do(string action, string? arg)
    {
        string Arg() => arg ?? throw new ArgumentException($"{action} needs an argument");
        switch (action)
        {
            case "show":                                                 // this part in front
                ShowMe?.Invoke();
                return true;
            case "loadModel":                                            // the model Teach saved last
                _ = LoadModelAsync();
                return true;
            case "openModel":
                if (!Directory.Exists(Arg())) throw new DirectoryNotFoundException($"no such folder: {arg}");
                _ = OpenModelAsync(Path.GetFullPath(Arg()));
                return true;
            case "frame":
                if (!File.Exists(Arg())) throw new FileNotFoundException("no such picture", arg);
                _ = FrameAsync(Arg());
                return true;
            case "inspect":
                _ = InspectAsync();
                return true;
            case "restart":                                              // the worker started again, as the bar's button
                _ = StartBackendAsync();
                return true;
            case "kind":                                                 // Result's table: one kind of defect ("Spot"), or all
                int k = Arg() == "all" ? 0 : _cardKind.Items.Cast<object>().ToList().FindIndex(i => i.ToString()!.StartsWith(Arg() + " "));
                if (k < 0) throw new ArgumentException($"no {arg} in this frame");
                _cardKind.SelectedIndex = k;
                return true;
            case "view":                                                 // a view of the stage, or a row of Result's table
                if (_pipeline.Selected == ResultStage && Arg() == "result")
                    _ = ShowWholeFrameAsync();
                else if (_pipeline.Selected == ResultStage && Arg().StartsWith("card_"))
                    (_cardList.Items.Cast<ListViewItem>().FirstOrDefault(r => (string)r.Tag! == Arg())
                        ?? throw new ArgumentException($"no row {arg} in the table (the kind shown: do kind all)")).Selected = true;
                else
                    (_views.Controls.OfType<RadioButton>().FirstOrDefault(r => (string)r.Tag! == Arg())
                        ?? throw new ArgumentException($"no view {arg} on this stage")).Checked = true;
                return true;
            default:
                throw new ArgumentException($"Inspect has no command '{action}': loadModel, openModel, frame, inspect, view, kind, restart");
        }
    }

    public object State() => new
    {
        model = _model?.Str("folder"),
        limits = _groupLimits.ToDictionary(p => $"G{p.Key}", p => p.Value),
        frame = _frame,
        stage = _pipeline.Selected,
        stages = _pipeline.Stages.Select(s => new { title = s.Title, detail = s.Detail }).ToArray(),
        views = _pipeline.Selected == ResultStage
            ? new[] { "result" }.Concat(_cardList.Items.Cast<ListViewItem>().Select(r => (string)r.Tag!)).ToArray()
            : _views.Controls.OfType<RadioButton>().Select(r => (string)r.Tag!).ToArray(),
        view = ShownView,
        result = _result is { } r ? new
        {
            passed = r.Get("passed")?.GetBoolean(),
            located = r.Get("located")?.GetBoolean(),
            summary = r.Str("summary"),
            failed = r.Get("failed")?.GetArrayLength() ?? 0,
            defects = r.Get("defects")?.GetArrayLength() ?? 0,
            cards = r.Get("cards")?.GetArrayLength() ?? 0,
        } : null,
        info = _info.Text,
        status = _status.Text,
        busy = Busy,
        backend = _backend is not null,
    };
}
