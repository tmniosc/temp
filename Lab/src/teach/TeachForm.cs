using System.Text.Json;

namespace LineCameraLab;

/// <summary>
/// Teach, Phần 1 of the lab (a part of its window, LabForm): a golden picture split into regions, the regions grouped by how alike their pieces
/// are, then the model taught from the films (film 1 the golden, every further film aligned onto it and its ink
/// added) and saved for Inspect.
/// The Python worker finds the ink (Otsu), merges its pieces into regions (fixed X x Y px as the lab, or a graph of
/// pieces joined by a gap scaled to their size) and groups them by the DINOv2 embeddings of their pieces, as many
/// groups as there are kinds; this form picks the picture, the merge and the similarity, and shows each step of the
/// pipeline (original, Otsu ink mask, regions, groups, align, InkProb, maps) when it is clicked. What is chosen is kept for the next run
/// (Settings). Dark noir theme, as the docs.
/// </summary>
public sealed class TeachForm : Form, ILabWindow
{
    private const int SideWidth = 372;            // controls inside the side panel

    private readonly MapView _map = new() { Dock = DockStyle.Fill };
    private readonly Label _file = new();
    private readonly Label _imageInfo = new();     // not shown (the pipeline's boxes say it): State's imageInfo
    private readonly NoirRadio _fixedMerge = new() { Text = "Fixed (px)", Checked = true, Width = 90 };
    private readonly NoirRadio _graphMerge = new() { Text = "Graph α", Width = 90 };
    private readonly NoirRadio _noMerge = new() { Text = "None: every piece a region", Width = 260 };
    private readonly NoirRadio _dbMerge = new() { Text = "DBSCAN", Width = 90 };
    private readonly NoirNumber _eps = new() { Minimum = 0.1m, Maximum = 3m, Increment = 0.1m, DecimalPlaces = 2, Value = 0.5m, Width = 62 };
    private readonly NoirNumber _epsY = new() { Minimum = 0.1m, Maximum = 3m, Increment = 0.1m, DecimalPlaces = 2, Value = 0.5m, Width = 62 };
    private readonly NoirNumber _minSamples = new() { Minimum = 1, Maximum = 50, Value = 3, Width = 46 };
    private readonly NoirNumber _merge = new() { Minimum = 2, Maximum = 200, Value = 10, Width = 62 };
    // where the maps are cut from InkProb (0..255): InkEver from `ever` up, InkAlways where InkProb lacks at most
    // `lack` of 255 (InkProb >= 255 - lack); strokes up to `thin` px from their middle to their edge are kept whole
    private readonly NoirNumber _everLevel = new() { Minimum = 1, Maximum = 255, Value = 6, Width = 52, Name = "levels.ever" };
    private readonly NoirNumber _alwaysLack = new() { Minimum = 0, Maximum = 254, Value = 10, Width = 52, Name = "levels.alwaysLack" };
    private readonly NoirNumber _thinCore = new()
    {
        Minimum = 0, Maximum = 10, Increment = 0.5m, DecimalPlaces = 1, Value = 1.5m, Width = 52, Name = "levels.thinCore",
    };
    // the limits a group's regions are checked with (RoiKind's presets are pairs of tolerance and smallest defect:
    // Area 2 / 24, Text 2 / 16, Trace 1 / 16, Pad 2.5 / 40); written into the saved model, which Inspect opens
    private readonly ComboBox _limitGroup = new()
    {
        DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 20,
        BackColor = Noir.Black, ForeColor = Noir.Text, Width = SideWidth - 50, Name = "limits.group", Margin = new Padding(0, 2, 0, 2),
    };
    private readonly List<int> _groupIds = new();                 // the group of each line of _limitGroup
    private int LimitGroup => _limitGroup.SelectedIndex >= 0 ? _groupIds[_limitGroup.SelectedIndex] : -1;
    private readonly NoirNumber _tolerance = new()
    {
        Minimum = 0, Maximum = 10, Increment = 0.5m, DecimalPlaces = 1, Value = 2, Width = 56, Name = "limits.tolerance",
    };
    private readonly NoirNumber _minArea = new() { Minimum = 1, Maximum = 5000, Value = 24, Width = 62, Name = "limits.minArea" };
    private readonly NoirNumber _minThickness = new() { Minimum = 0, Maximum = 50, Value = 2, Width = 56, Name = "limits.minThickness" };
    private readonly NoirNumber _matchMin = new()
    {
        Minimum = -1, Maximum = 1, Increment = 0.05m, DecimalPlaces = 2, Value = 0.55m, Width = 62, Name = "limits.matchMin",
    };
    private readonly NoirNumber _inkMin = new()
    {
        Minimum = 0, Maximum = 10, Increment = 0.05m, DecimalPlaces = 2, Value = 0.8m, Width = 62, Name = "limits.inkMin",
    };
    private readonly NoirNumber _inkMax = new()
    {
        Minimum = 0, Maximum = 10, Increment = 0.05m, DecimalPlaces = 2, Value = 1.2m, Width = 62, Name = "limits.inkMax",
    };
    private readonly Dictionary<int, GroupLimits> _groupLimits = new();   // of the saved model
    private readonly System.Windows.Forms.Timer _relimit = new() { Interval = 400 };
    private bool _fillingLimits;
    private string? _workerModel;                  // the model folder the worker holds (taught and saved, or opened)
    private readonly NoirNumber _mergeY = new() { Minimum = 1, Maximum = 200, Value = 10, Width = 62 };
    private readonly NoirNumber _alpha = new() { Minimum = 0.1m, Maximum = 3m, Increment = 0.1m, DecimalPlaces = 2, Value = 0.5m, Width = 62 };
    private readonly NoirNumber _alphaY = new() { Minimum = 0.1m, Maximum = 3m, Increment = 0.1m, DecimalPlaces = 2, Value = 0.5m, Width = 62 };
    private readonly NoirNumber _similarity = new() { Minimum = 0.1m, Maximum = 0.95m, Increment = 0.05m, DecimalPlaces = 2, Value = 0.5m, Width = 62 };
    private readonly NoirNumber _turns = new() { Minimum = 1, Maximum = 8, Value = 1, Width = 62 };
    private readonly NoirRadio _small = new() { Text = "DINOv2-small", Checked = true, Width = 112 };
    private readonly NoirRadio _base = new() { Text = "DINOv2-base", Width = 106 };
    private readonly NoirRadio _fourier = new() { Text = "Fourier", Width = 76 };
    private readonly NoirRadio _linkage = new() { Text = "Linkage", Checked = true, Width = 90 };
    private readonly NoirRadio _hdbscan = new() { Text = "HDBSCAN", Width = 90 };
    private readonly NoirNumber _minSize = new() { Minimum = 2, Maximum = 50, Value = 2, Width = 62 };
    private readonly NoirRadio _affinity = new() { Text = "Affinity", Width = 90 };
    private readonly NoirNumber _preference = new() { Minimum = 0m, Maximum = 1m, Increment = 0.05m, DecimalPlaces = 2, Value = 0.5m, Width = 62 };
    private readonly PipelineView _pipeline = new();
    private readonly Label _groupInfo = new();     // not shown either: State's groupInfo
    private readonly Label _picked = new();               // the picked region's measures: the list's tooltip, automation's `region`
    // every region of the golden, one row each (its group's colour, G, size, ink); a row picks it on the map and back
    private readonly ListBox _regionList = new()
    {
        DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 22, IntegralHeight = false, BorderStyle = BorderStyle.FixedSingle,
        BackColor = Noir.Black, ForeColor = Noir.Text, Width = PipelineView.ColumnWidth, Name = "regions", Margin = new Padding(0, 2, 0, 0),
        SelectionMode = SelectionMode.MultiExtended,           // Ctrl / Shift for several
    };
    private readonly ContextMenuStrip _regionMenu = new();
    private bool _fillingRegions;
    private readonly Label _status = new();
    private readonly ToolTip _tip = new();
    private readonly System.Windows.Forms.Timer _reload = new() { Interval = 400 };
    private readonly System.Windows.Forms.Timer _regroup = new() { Interval = 300 };
    private readonly System.Windows.Forms.Timer _reteach = new() { Interval = 500 };   // teach again (and save) after a change
    private readonly TeachSettings _settings = TeachSettings.Load();

    private readonly List<string> _films = new();             // films 2..n: aligned onto film 1, their ink added
    // one row a film, the merged ink last; the row picked is the pipeline shown, drawn white as the pipeline's stage
    private readonly ListBox _filmList = new()
    {
        DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 24, IntegralHeight = false, BorderStyle = BorderStyle.FixedSingle,
        BackColor = Noir.Black, ForeColor = Noir.Text, Width = SideWidth, Name = "films", Margin = new Padding(0, 2, 0, 4),
    };
    private readonly Dictionary<(string Path, bool Ink, int Threshold), Scene.FilmShot> _filmShots = new();   // stages 0, 1 of film 2..
    private readonly ViewBar _views = new(PipelineView.ColumnWidth);
    private readonly Label _teachInfo = new();
    private readonly Shots _shots = new();
    private readonly Dictionary<Step, string> _viewOf = new();  // the view last picked on each stage

    // Each film has its own pipeline: the golden's steps (Teach 1, 2), a film's (its picture, its ink, its alignment:
    // Teach 3), and the ink of all the films merged (Teach 4), picked in the Films list.
    private enum Step { Original, Ink, Regions, Groups, Align, InkProb, Maps }

    private static readonly Step[] GoldenSteps = { Step.Original, Step.Ink, Step.Regions, Step.Groups };
    private static readonly Step[] FilmSteps = { Step.Original, Step.Ink, Step.Align };
    private static readonly Step[] MergeSteps = { Step.InkProb, Step.Maps };
    private const int Merge = 0;                                          // _film of the merged ink



    private PythonBackend? _backend;
    private Scene? _scene;
    private int _seq;                             // drops stale replies
    private int _groupSeq;                        // the same for grouping
    private int _teachSeq;                        // and for teaching
    private JsonElement? _taught;                 // the last teach reply; null once the picture, groups or films change
    private string? _saved;                       // the folder the model was saved to last
    private bool _fillingFilms;
    private bool _restoring;                      // the last run's picture loading at start: not taught again
    private int _film = 1;                        // whose pipeline is shown: 1 the golden, 2.. a film added, 0 (Merge) all
    private readonly Dictionary<Step, string> _details = new();          // the golden's and the merge's stage lines
    private int _restorePick = -1;                // the region picked last run, picked again after the first load
    private int _busy;                            // backend calls under way (UI thread only)
    private AutomationServer? _automation;

    /// <summary>This part's name: its automation pipe, its settings folder, its worker's pictures.</summary>
    public const string Part = "LabTeach";

    /// <summary>Brings this part to the front of the lab (automation's `do show`); set by LabForm.</summary>
    public Action? ShowMe { get; set; }

    public TeachForm()
    {
        Text = "Line camera lab · Teach  -  C# UI / Python backend";
        BackColor = Noir.Bg;
        ForeColor = Noir.Text;
        Font = Noir.Body;
        TopLevel = false;                         // a part of the lab's window (LabForm), shown or hidden by its bar
        FormBorderStyle = FormBorderStyle.None;
        Dock = DockStyle.Fill;

        Restore();                                // before the layout wires the change events: no reload yet
        BuildLayout();
        // the names automation finds the controls by (buttons go by their text)
        (_fixedMerge.Name, _graphMerge.Name, _merge.Name, _mergeY.Name) = ("mode.fixed", "mode.graph", "merge.x", "merge.y");
        (_noMerge.Name, _dbMerge.Name, _eps.Name, _epsY.Name, _minSamples.Name)
            = ("mode.none", "mode.dbscan", "eps.x", "eps.y", "min.samples");
        (_alpha.Name, _alphaY.Name, _similarity.Name, _turns.Name) = ("alpha.x", "alpha.y", "similarity", "turns");
        _fourier.Name = "model.fourier";
        (_small.Name, _base.Name, _linkage.Name, _hdbscan.Name, _minSize.Name)
            = ("model.small", "model.base", "method.linkage", "method.hdbscan", "min.size");
        (_affinity.Name, _preference.Name) = ("method.affinity", "preference");
        (_pipeline.Name, _map.Name) = ("pipeline", "map");
        // the values of the merge and grouping options not chosen are drawn faint (they still take input)
        foreach (var radio in new[] { _fixedMerge, _graphMerge, _dbMerge, _noMerge, _linkage, _hdbscan, _affinity })
            radio.CheckedChanged += (_, _) => ShowChoice(radio);
        foreach (var radio in new[] { _fixedMerge, _graphMerge, _dbMerge, _linkage, _hdbscan, _affinity }) ShowChoice(radio);
        if (AutomationServer.Enabled) _automation = new AutomationServer(this, Part);
        _pipeline.Selected = Math.Clamp(_settings.Stage, 0, GoldenSteps.Length - 1);
        _reload.Tick += async (_, _) => { _reload.Stop(); if (_scene is not null) await LoadImageAsync(_scene.Info.Path); };
        _regroup.Tick += async (_, _) => { _regroup.Stop(); await GroupAsync(); };
        _reteach.Tick += async (_, _) => { _reteach.Stop(); if (_scene is not null && _backend is not null) await TeachAsync(); };
        Load += async (_, _) => await StartBackendAsync();
        FormClosing += (_, _) => Remember();
        FormClosed += (_, _) =>
        {
            _automation?.Dispose();
            _backend?.Dispose();
            _map.Shot = null;
            _shots.Dispose();
            DropFilmShots();
            _scene?.Dispose();
        };
    }

    // ======================= SETTINGS =======================
    /// <summary>Put last run's choices back into the controls and the window.</summary>
    private void Restore()
    {
        var s = _settings;
        _graphMerge.Checked = s.Mode == "graph";
        _dbMerge.Checked = s.Mode == "dbscan";
        _noMerge.Checked = s.Mode == "none";
        _eps.Value = (decimal)Math.Clamp(s.Eps, 0.1, 3);
        _epsY.Value = (decimal)Math.Clamp(s.EpsY, 0.1, 3);
        _minSamples.Value = Math.Clamp(s.MinSamples, 1, 50);
        _fixedMerge.Checked = s.Mode is not ("graph" or "dbscan" or "none");
        _merge.Value = s.Merge;
        _mergeY.Value = s.MergeY;
        _alpha.Value = (decimal)s.Alpha;
        _alphaY.Value = (decimal)s.AlphaY;
        _similarity.Value = (decimal)s.Similarity;
        _turns.Value = s.Turns;
        _base.Checked = s.Model == "base";
        _fourier.Checked = s.Model == "fourier";
        _small.Checked = !_base.Checked && !_fourier.Checked;
        _turns.Dim = _fourier.Checked;
        _hdbscan.Checked = s.Method == "hdbscan";
        _affinity.Checked = s.Method == "affinity";
        _linkage.Checked = !_hdbscan.Checked && !_affinity.Checked;
        _minSize.Value = Math.Clamp(s.MinSize, 2, 50);
        _preference.Value = (decimal)Math.Clamp(s.Preference, 0, 1);
        _everLevel.Value = Math.Clamp(s.EverLevel, 1, 255);
        _alwaysLack.Value = Math.Clamp(s.AlwaysLack, 0, 254);
        _thinCore.Value = (decimal)Math.Clamp(s.ThinCore, 0, 10);
        _restorePick = s.Picked;
        _films.AddRange((s.Films ?? Array.Empty<string>()).Where(File.Exists));
        _saved = s.ModelFolder;
    }

    /// <summary>Write what is chosen now to the settings file.</summary>
    private void Remember()
    {
        var s = _settings;
        if (_scene is not null) s.Picture = _scene.Info.Path;
        s.Mode = MergeMode;
        s.Merge = (int)_merge.Value;
        s.MergeY = (int)_mergeY.Value;
        s.Alpha = (double)_alpha.Value;
        s.AlphaY = (double)_alphaY.Value;
        s.Eps = (double)_eps.Value;
        s.EpsY = (double)_epsY.Value;
        s.MinSamples = (int)_minSamples.Value;
        s.Stage = _film == 1 ? _pipeline.Selected : s.Stage;
        s.Similarity = (double)_similarity.Value;
        s.Turns = (int)_turns.Value;
        s.Model = Model;
        s.Method = Method;
        s.MinSize = (int)_minSize.Value;
        s.Preference = (double)_preference.Value;
        s.EverLevel = (int)_everLevel.Value;
        s.AlwaysLack = (int)_alwaysLack.Value;
        s.ThinCore = (double)_thinCore.Value;
        s.Picked = _map.SelectedObject;
        s.Films = _films.ToArray();
        s.ModelFolder = _saved;
        s.Save();
    }

    // ======================= LAYOUT =======================
    private void BuildLayout()
    {
        var mapPanel = new Panel { Dock = DockStyle.Fill, BackColor = Noir.Black };
        mapPanel.Controls.Add(_map);

        // the right panel: the settings scroll, the status stays at the bottom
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
        var edge = new Panel { Dock = DockStyle.Right, Width = 1, BackColor = Noir.LineStrong };   // the line before the panel

        // ---- picture
        side.Controls.Add(Header("Golden picture"));
        _file.AutoSize = false;
        _file.Size = new Size(SideWidth, 18);
        _file.AutoEllipsis = true;
        _file.ForeColor = Noir.Muted;
        side.Controls.Add(_file);
        side.Controls.Add(Btn("Browse...", SideWidth, async () => await BrowseAsync()));

        // ---- films 2..n: aligned onto the golden and their ink added when taught
        side.Controls.Add(Header("Films"));
        side.Controls.Add(_filmList);
        _filmList.DrawItem += DrawFilm;
        _filmList.SelectedIndexChanged += (_, _) =>
        {
            if (!_fillingFilms && _filmList.SelectedIndex >= 0) PickFilm(FilmAt(_filmList.SelectedIndex));
        };
        side.Controls.Add(Row(Btn("Add film...", 116, AddFilmAsync), Btn("Remove film", 116, RemoveFilmAsync),
            Btn("Clear films", 116, async () => await FilmsChangedAsync(() => _films.Clear()))));
        _filmList.KeyDown += async (_, e) => { if (e.KeyCode == Keys.Delete) await RemoveFilmAsync(); };
        _tip.SetToolTip(_filmList, "Film 1 is the golden picture above. Every further film is aligned onto it "
            + "and its ink added (InkProb) when taught. Pick a film to see its steps: 0 · Original, 1 · Ink mask "
            + "(by the golden's threshold), 4 · Align, 5 · InkProb; regions, groups and maps are the golden's.");

        // ---- the pipeline (its own column, left of the map): one box a step, click one to show it on the map
        BuildPipeline(Step.Regions);
        _pipeline.StageClicked += async _ =>
        {
            ShowLayer();
            Remember();
            if (Current == Step.Groups && _scene is { Groups: null }) await GroupAsync();
            else if (TeachStep && _taught is not null) ShowViews();     // else the teach under way shows them
        };

        // ---- regions (the merge): from no merge to the cleverest - none, grow the ink by X x Y px (the lab), join
        // 8-connected pieces by a gap scaled to their size, or group them by HDBSCAN on that gap
        side.Controls.Add(Header("Region config"));
        Label Axis(string t) => new() { Text = t, AutoSize = true, Margin = new Padding(6, 6, 2, 0) };
        side.Controls.Add(Row(_noMerge));
        _tip.SetToolTip(_noMerge, "No merge: every 8-connected piece of ink is a region of its own. Pieces under 30 px of ink are dropped.");
        side.Controls.Add(Row(_fixedMerge, Axis("X"), _merge, Axis("Y"), _mergeY));
        side.Controls.Add(Row(_graphMerge, Axis("X"), _alpha, Axis("Y"), _alphaY));
        _tip.SetToolTip(_fixedMerge, "As the lab: the dense ink grown by an X x Y px ellipse, the rest grown in the room left. "
            + "Regions under 10 px (dense) / 30 px (sparse) of ink are dropped.");
        _tip.SetToolTip(_graphMerge, "Join 8-connected pieces when their gaps gx, gy satisfy (gx/(αX·s))² + (gy/(αY·s))² ≤ 1, "
            + "s = the longer side of the smaller piece. Regions under 30 px of ink are dropped.");
        side.Controls.Add(Row(_dbMerge, Axis("X"), _eps, Axis("Y"), _epsY, Axis("Min"), _minSamples));
        // for every merge, so a row of its own under them, as Group under the grouping
        side.Controls.Add(Row(Btn("Find again", 84, async () => { if (_scene is not null) await LoadImageAsync(_scene.Info.Path); })));
        _tip.SetToolTip(_dbMerge, "DBSCAN on the pieces, X and Y as Graph α's: a piece with at least Min pieces (itself "
            + "counted) within that gap is a core; cores within it join, a piece near a core joins it, any other piece "
            + "is a region of its own. Min 1 or 2 is Graph α. Regions under 30 px of ink are dropped.");
        // the radios sit in rows of their own, so WinForms does not make them exclusive by itself; one reload a switch
        var modes = new[] { _fixedMerge, _graphMerge, _dbMerge, _noMerge };
        foreach (var radio in modes)
            radio.CheckedChanged += (_, _) =>
            {
                if (!radio.Checked) return;
                foreach (var other in modes) if (other != radio) other.Checked = false;
                Kick(_reload);
            };
        foreach (var n in new[] { _merge, _mergeY })
            n.ValueChanged += (_, _) => { _fixedMerge.Checked = true; Kick(_reload); };
        foreach (var n in new[] { _alpha, _alphaY })
            n.ValueChanged += (_, _) => { _graphMerge.Checked = true; Kick(_reload); };
        foreach (var n in new[] { _eps, _epsY, _minSamples })
            n.ValueChanged += (_, _) => { _dbMerge.Checked = true; Kick(_reload); };
        // X across, Y down, told on the boxes; what the split found is on the pipeline's boxes (and in State)
        foreach (var n in new[] { _merge, _mergeY, _alpha, _alphaY, _eps, _epsY })
            _tip.SetToolTip(n, "X across, Y down: a Y below X joins the words of a line without joining the lines.");

        // ---- groups: regions whose pieces are on average at least this alike
        side.Controls.Add(Header("Group config"));
        side.Controls.Add(Row(Axis("Model"), _small, _base, _fourier));
        _tip.SetToolTip(_small, "Each piece through DINOv2-small: 384 numbers, about 60 ms a piece a turn the first time.");
        _tip.SetToolTip(_base, "Each piece through DINOv2-base: 768 numbers, a bigger model, slower; "
            + "needs models/dinov2_base.onnx.");
        _tip.SetToolTip(_fourier, "Each piece by the Fourier descriptor of its outline: a fraction of a second for the whole "
            + "picture, blind to holes (an O and a dot look the same) and to turning, so Turns does not matter.");
        side.Controls.Add(Row(_linkage, Axis("Similarity ≥"), _similarity));
        side.Controls.Add(Row(_hdbscan, Axis("Min group"), _minSize));
        side.Controls.Add(Row(_affinity, Axis("Preference"), _preference));
        side.Controls.Add(Row(Axis("Turns"), _turns,
            Btn("Group", 64, GroupAsync)));
        _tip.SetToolTip(_linkage, "Two regions are as alike as their pieces: each piece's best DINOv2 match in the other "
            + "region, only among pieces at most 2x apart in size, weighted by ink, the lower of the two ways. "
            + "Groups by average linkage: "
            + "a group's regions are on average at least Similarity alike. Every piece is compared, none left out.");
        _tip.SetToolTip(_hdbscan, "The same similarity, grouped by HDBSCAN: no threshold, it keeps the groups that stay "
            + "together longest, each of at least Min group regions; a region in none is a group of one.");
        _tip.SetToolTip(_affinity, "The same similarity, grouped by Affinity Propagation: each region picks an exemplar among "
            + "the regions. Preference is how readily a region is its own exemplar: higher, more groups.");
        _tip.SetToolTip(_turns, "The crop turned to 0, 360/turns, ... degrees and the embeddings averaged: "
            + "1 for print that is never turned; more makes a turned copy count as alike (slower, once per count).");
        void Regroup() { if (_scene?.Groups is not null || Current == Step.Groups) Kick(_regroup); }
        // the method radios sit in rows of their own, so they are made exclusive here; the model radios share a row
        var methods = new[] { _linkage, _hdbscan, _affinity };
        foreach (var radio in methods.Concat(new[] { _small, _base, _fourier }))
            radio.CheckedChanged += (_, _) =>
            {
                _turns.Dim = _fourier.Checked;                        // the descriptor does not see turning
                if (!radio.Checked) return;
                if (methods.Contains(radio))
                    foreach (var other in methods) if (other != radio) other.Checked = false;
                Remember();
                Regroup();
            };
        _similarity.ValueChanged += (_, _) => { _linkage.Checked = true; Regroup(); };
        _minSize.ValueChanged += (_, _) => { _hdbscan.Checked = true; Regroup(); };
        _preference.ValueChanged += (_, _) => { _affinity.Checked = true; Regroup(); };
        _turns.ValueChanged += (_, _) => { if (_scene?.Groups is not null) Kick(_regroup); };
        _groupInfo.Text = "Click 3 · Groups (or Group) to embed the regions.";   // not shown: the pipeline's box says it (State keeps it)

        // ---- the limits each group's regions are checked with, kept in the saved model (Inspect uses them)
        side.Controls.Add(Header("Group limits"));
        side.Controls.Add(Row(Axis("Group"), _limitGroup));
        side.Controls.Add(Row(Axis("Tolerance"), _tolerance, Axis("px"), Axis("Smallest defect"), _minArea, Axis("px")));
        side.Controls.Add(Row(Axis("Thinnest defect"), _minThickness, Axis("px"), Axis("Match min"), _matchMin));
        side.Controls.Add(Row(Axis("Ink ratio"), _inkMin, Axis("to"), _inkMax));
        _limitGroup.DrawItem += (_, e) =>
        {
            if (e.Index < 0) return;
            bool on = (e.State & DrawItemState.Selected) != 0;
            using (var fill = new SolidBrush(on ? Noir.Paper : Noir.Black)) e.Graphics.FillRectangle(fill, e.Bounds);
            TextRenderer.DrawText(e.Graphics, _limitGroup.Items[e.Index]?.ToString(), Noir.Body, new Rectangle(e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Width - 8, e.Bounds.Height),
                on ? Noir.Black : Noir.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        };
        _tip.SetToolTip(_tolerance, "How far the print may sit from the golden before it is wrong: ink is grown by this much "
            + "on both sides before comparing, so a gap of twice it closes (fine traces: 1 px).");
        _tip.SetToolTip(_minArea, "A blob of missing or extra ink smaller than this is dust (Open and Short go by a smaller "
            + "floor, as dust cannot cut a stroke).");
        _tip.SetToolTip(_minThickness, "A blob thinner than this is a one-pixel edge, not a defect (Open and Short "
            + "go by the area floor only).");
        _tip.SetToolTip(_matchMin, "Correlation of golden and film over the region's shape grown by its tolerance + 2 px: "
            + "below this the region does not look like the golden (NoMatch).");
        _tip.SetToolTip(_inkMin, "Film ink / golden ink in the region: below this it is faded (InkLow).");
        _tip.SetToolTip(_inkMax, "Film ink / golden ink in the region: above this it is heavy (InkHigh).");
        _limitGroup.SelectedIndexChanged += (_, _) => ShowLimits();
        foreach (var n in new[] { _tolerance, _minArea, _minThickness, _matchMin, _inkMin, _inkMax })
            n.ValueChanged += (_, _) => { if (!_fillingLimits) { _relimit.Stop(); _relimit.Start(); } };
        _relimit.Tick += async (_, _) => { _relimit.Stop(); if (LimitGroup >= 0) await SetLimitsAsync(LimitGroup, LimitsShown()); };

        // ---- teach, in the left column under the pipeline: the golden, its regions in their groups, every further
        // film aligned and added
        const int column = PipelineView.ColumnWidth;
        Label Level(string t) => new() { Text = t, AutoSize = true, Margin = new Padding(0, 6, 2, 0) };
        var teach = new List<Control>
        {
            Row(Btn("Teach", 100, TeachAsync)),
            Row(Level("InkEver ≥"), _everLevel),
            Row(Level("InkAlways lack ≤"), _alwaysLack),
            Row(Level("Thin stroke ≤"), _thinCore, Level("px")),
        };
        _tip.SetToolTip(_everLevel, "InkProb (0-255, the share of taught films with ink there) from which a pixel is "
            + "InkEver: where ink is allowed. 6 = ink in about one film in 40.");
        _tip.SetToolTip(_alwaysLack, "How far below 255 InkProb may be for a pixel to be certain ink (InkAlways, what "
            + "must be printed): 255 - InkProb <= this. 0 = ink in every film; 10 = InkProb 245 and up.");
        _tip.SetToolTip(_thinCore, "A stroke this thin from its middle to its edge is kept whole in InkAlways (and is "
            + "InkThin, judged at 1 px); thicker ink loses its 1 px rim.");
        foreach (var n in new[] { _everLevel, _alwaysLack, _thinCore })
            n.ValueChanged += (_, _) =>
            {
                if (!LevelsFit()) return;
                InvalidateTaught();                                    // taught (and saved) again with them
            };
        teach.Add(_views);
        _views.ViewPicked += async name => await ShowShotAsync(name);
        _teachInfo.AutoSize = false;
        _teachInfo.Size = new Size(column, 190);
        _teachInfo.ForeColor = Noir.Muted;
        teach.Add(_teachInfo);
        ShowFilms();

        // ---- the regions, in the left column too: the list fills its part; the picked one's measures are its tooltip
        _regionList.DrawItem += DrawRegion;
        _regionList.SelectedIndexChanged += (_, _) =>
        {
            if (_fillingRegions) return;
            var ids = PickedRegions();
            if (ids.Count == 1) { Pick(ids[0]); return; }
            _map.SelectedObject = -1;
            _map.Marked = ids;
            _picked.Text = ids.Count == 0 ? "None." : $"{ids.Count} regions picked";
            _tip.SetToolTip(_regionList, ids.Count == 0 ? "Click a region (here or on the map) to see its measures"
                : $"{ids.Count} regions picked: right click (or Delete) to delete them");
            _regionList.Invalidate();
        };
        // right click: the row under it joins the pick if it is not in it, then a menu to delete them
        var deleteItem = new ToolStripMenuItem("Delete");
        deleteItem.Click += async (_, _) => await DeleteRegionsAsync(PickedRegions());
        _regionMenu.Items.Add(deleteItem);
        _regionList.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Right) return;
            int row = _regionList.IndexFromPoint(e.Location);
            if (row < 0) return;
            if (!_regionList.GetSelected(row)) { _regionList.ClearSelected(); _regionList.SetSelected(row, true); }
            int n = _regionList.SelectedIndices.Count;
            deleteItem.Text = n == 1 ? $"Delete #{_regionList.Items[row]}" : $"Delete {n} regions";
            _regionMenu.Show(_regionList, e.Location);
        };
        _regionList.KeyDown += async (_, e) => { if (e.KeyCode == Keys.Delete) await DeleteRegionsAsync(PickedRegions()); };
        _regionList.ParentChanged += (_, _) =>
        {
            if (_regionList.Parent is not Control part) return;
            void Fit() => _regionList.Height = Math.Max(60, part.ClientSize.Height - _regionList.Top - part.Padding.Bottom - 2);
            part.Resize += (_, _) => Fit();
            part.Layout += (_, _) => Fit();
        };

        var foot = new Panel { Dock = DockStyle.Bottom, Height = 60, Padding = new Padding(12, 0, 28, 12), BackColor = Noir.Panel };
        _status.AutoSize = false;
        _status.Dock = DockStyle.Fill;
        _status.Padding = new Padding(0, 6, 0, 4);
        _status.ForeColor = Noir.Muted;
        foot.Controls.Add(_status);
        foot.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = Noir.Line });   // the line above it

        _map.ObjectClicked += Pick;
        _map.ClearClicked += () => Pick(-1);
        Pick(-1);
        LoadLimits();                                                 // the saved model's, before any teach

        right.Controls.Add(foot);
        right.Controls.Add(side);
        side.BringToFront();                                          // the fill docks last, in the room left
        Noir.Apply(right);

        Controls.Add(mapPanel);
        Controls.Add(edge);
        Controls.Add(right);
        // left of the map, in three parts: the pipeline, Teach, Regions (the list wants the room Region info gave up)
        Controls.Add(_pipeline.InColumn(new[] { 1f, 1f, 1f }, ("Teach", teach.ToArray()), ("Regions", new Control[] { _regionList })));
    }

    private static Label Header(string text) => Noir.CardHead(text, SideWidth);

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

    private static void Kick(System.Windows.Forms.Timer t)
    {
        // debounce: a drag raises many events, only the last one should do work
        t.Stop();
        t.Start();
    }

    private Layer ShownLayer => Current switch
    {
        Step.Original => Layer.Original, Step.Ink => Layer.Ink, Step.Groups => Layer.Groups, Step.Regions => Layer.Regions,
        _ => Layer.Original,          // a teach step before its picture comes: the film, not the regions
    };

    // ======================= PIPELINES =======================
    /// <summary>The steps of the pipeline shown: the golden's, a film's, or the merge's.</summary>
    private Step[] Steps => _film == 1 ? GoldenSteps : _film == Merge ? MergeSteps : FilmSteps;

    /// <summary>The step shown.</summary>
    private Step Current => Steps[Math.Clamp(_pipeline.Selected, 0, Steps.Length - 1)];

    /// <summary>A step of teaching (a film aligned, the ink merged): the backend's pictures, the Teach panel.</summary>
    private bool TeachStep => Current is Step.Align or Step.InkProb or Step.Maps;

    private static string Title(Step step) => step switch
    {
        Step.Ink => "Ink mask", _ => step.ToString(),
    };

    /// <summary>The pipeline of the film picked, on the step `keep` if it has one, else its first.</summary>
    private void BuildPipeline(Step keep)
    {
        var steps = Steps;
        _pipeline.SetStages(steps.Select((st, i) => ($"{i} · {Title(st)}", DetailOf(st))), Math.Max(0, Array.IndexOf(steps, keep)));
    }

    /// <summary>A stage line of the golden or of the merge (a film's are worked out each time).</summary>
    private void SetDetail(Step step, string detail)
    {
        _details[step] = detail;
        int i = Array.IndexOf(Steps, step);
        if (i >= 0) _pipeline.SetDetail(i, DetailOf(step));
    }

    private string DetailOf(Step step)
    {
        if (_film > 1 && _scene is { } scene)
        {
            var info = scene.Info;
            switch (step)
            {
                case Step.Original: return $"film {_film}, in grey";
                case Step.Ink:
                    // once drawn, what the film's own Otsu would add: the faint ink teaching loses (orange)
                    return FilmPath(_film) is { } path && _filmShots.TryGetValue((path, true, info.Threshold), out var shot)
                        ? $"Otsu {info.Threshold} · own {shot.OwnThreshold}: {shot.Faint:N0} px faint"
                        : $"by the golden's Otsu {info.Threshold} · {(info.InkIsDark ? "dark" : "bright")} ink";
                case Step.Align:
                    var a = FilmAlign(_film);
                    return _taught is null ? "onto the golden · not taught yet"
                        : a is { } al ? $"{al.Int("used")}/{al.Int("tried")} anchors, residual {al.Num("residual"):0.00} px"
                        : "not aligned";
            }
        }
        return _details.GetValueOrDefault(step, step switch
        {
            Step.Original => "the picture in grey",
            Step.Ink => "Otsu threshold",
            Step.Regions => "merge",
            Step.Groups => "alike pieces",
            Step.InkProb => "how often a pixel is ink",
            _ => "certain, InkAlways, InkEver, InkThin",
        });
    }

    private void ShowLayer()
    {
        _map.Picking = !TeachStep;                                    // InkProb, the maps, an alignment: no regions to pick
        if (TeachStep && _map.SelectedObject >= 0) Pick(-1);        // and no region left picked
        if (!TeachStep) _map.Shot = null;                              // the teach stages show the backend's pictures
        if (!TeachStep) _teachInfo.Text = TeachText(Current);          // the Teach part: the model, not a film's alignment
        if (_scene is null) return;
        _scene.Shown = ShownLayer;
        _map.Invalidate();
        if (_film > 1 && Current is Step.Original or Step.Ink) _ = ShowFilmShotAsync();   // a film added: its picture or ink
    }

    /// <summary>Film 2.. on stage 0 (in grey) or 1 (its ink by the golden's threshold), made the first time.</summary>
    private async Task ShowFilmShotAsync()
    {
        if (_scene is null || FilmPath(_film) is not { } path) return;
        Step stage = Current;
        int film = _film;
        var key = (path, stage == Step.Ink, _scene.Info.Threshold);
        bool dark = _scene.Info.InkIsDark;
        _busy++;
        try
        {
            if (!_filmShots.TryGetValue(key, out var shot))
            {
                shot = await Task.Run(() => Scene.FilmPicture(key.Item1, key.Item3, dark, key.Item2));
                if (_filmShots.TryGetValue(key, out var other)) { shot.Picture.Dispose(); shot = other; }
                else _filmShots[key] = shot;
            }
            if (_film != film || !_filmShots.ContainsValue(shot)) return;      // dropped meanwhile
            if (Current == stage) _map.Shot = shot.Picture;
            if (key.Item2) BuildPipeline(Current);                    // the Ink mask line: own Otsu, faint ink
        }
        catch (Exception ex)
        {
            _status.Text = $"Cannot show film {film}: {ex.Message}";
        }
        finally { _busy--; }
    }

    /// <summary>The films' pictures go (the map lets go of them first).</summary>
    private void DropFilmShots()
    {
        if (_filmShots.Values.Any(f => ReferenceEquals(f.Picture, _map.Shot))) _map.Shot = null;
        foreach (var f in _filmShots.Values) f.Picture.Dispose();
        _filmShots.Clear();
    }

    // ======================= BACKEND =======================
    private async Task StartBackendAsync()
    {
        _busy++;
        try { await StartBackendCoreAsync(); }
        finally { _busy--; }
    }

    private async Task StartBackendCoreAsync()
    {
        _backend?.Dispose();
        _backend = null;
        _workerModel = null;
        _status.Text = "Starting Python worker...";
        try
        {
            _backend = await LabWorker.StartAsync(this, line => _status.Text = line, Part);
            _backend.Progress += p => BeginInvoke(() => SetDetail(Step.Groups, p));   // embedding k / n pieces
            if (_scene is null && !File.Exists(_settings.Picture))
            {
                _status.Text = "Worker up. Browse... a golden picture to start.";
                _map.Placeholder = "Browse... a golden picture (film only) to start";
                _map.Invalidate();
                return;
            }
            // the picture of before (or of the last run) is loaded again, not taught again: the model saved stays
            _restoring = true;
            try { await LoadImageAsync(_scene?.Info.Path ?? _settings.Picture!); }
            finally { _restoring = false; }
        }
        catch (Exception ex)
        {
            _status.Text = "Backend failed: " + ex.Message;
        }
    }

    // ======================= LOAD =======================
    private async Task BrowseAsync()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "Pick the golden picture (film only: dark ink on light film, or the other way round)",
            InitialDirectory = _scene is not null ? Path.GetDirectoryName(_scene.Info.Path) : null,
            Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff|All files|*.*",
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        await LoadImageAsync(dlg.FileName);
    }

    private async Task LoadImageAsync(string path)
    {
        _busy++;
        try { await LoadImageCoreAsync(path); }
        finally { _busy--; }
    }

    private async Task LoadImageCoreAsync(string path)
    {
        if (_backend is null) { _status.Text = "Backend is not running."; return; }
        int seq = ++_seq;
        _status.Text = $"Splitting {Path.GetFileName(path)} into regions...";
        try
        {
            var info = await _backend.LoadAsync(path, MergeMode,
                (int)_merge.Value, (int)_mergeY.Value, (double)_alpha.Value, (double)_alphaY.Value,
                (double)_eps.Value, (double)_epsY.Value, (int)_minSamples.Value);
            var scene = await Task.Run(() => Scene.Build(info));
            if (seq != _seq) { scene.Dispose(); return; }

            // the map lets go of the old scene BEFORE it is disposed: a repaint in between would read its bitmaps
            var old = _scene;
            _scene = scene;
            scene.Shown = ShownLayer;
            _map.SelectedObject = -1;
            _map.Scene = scene;
            ShowRegions();
            old?.Dispose();

            _file.Text = info.Path;
            _tip.SetToolTip(_file, info.Path);
            SetDetail(Step.Original, $"{info.Width} × {info.Height} px, in grey");
            SetDetail(Step.Ink, $"Otsu {info.Threshold} · {(info.InkIsDark ? "dark" : "bright")} ink");
            SetDetail(Step.Regions, (info.Mode switch
            {
                "graph" => $"graph α {info.Alpha:0.##} × {info.AlphaY:0.##}",
                "dbscan" => $"DBSCAN {info.Eps:0.##} × {info.EpsY:0.##}, min {info.MinSamples}",
                "none" => "no merge",
                _ => $"fixed {info.Merge} × {info.MergeY} px",
            }) + $" · {info.Objects.Length} regions");
            int dense = info.Objects.Count(o => o.Layer == "dense");
            string how = info.Mode switch
            {
                "graph" => $"{info.Pieces} pieces joined at α {info.Alpha:0.##} × {info.AlphaY:0.##}",
                "dbscan" => $"{info.Pieces} pieces by DBSCAN at {info.Eps:0.##} × {info.EpsY:0.##}, min {info.MinSamples}",
                "none" => "no merge: a region a piece, under 30 px of ink dropped",
                _ => $"{dense} dense, {info.Objects.Length - dense} sparse · merge {info.Merge} × {info.MergeY} px",
            };
            _imageInfo.Text = $"{info.Width} × {info.Height} px · Otsu threshold {info.Threshold} · {(info.InkIsDark ? "dark" : "bright")} ink"
                + Environment.NewLine + $"{info.Objects.Length} regions ({how}) · {info.Ms:0} ms";
            _status.Text = "";
            SetDetail(Step.Groups, "alike pieces · not grouped yet");
            _groupInfo.Text = "Click 3 · Groups (or Group) to embed the regions.";
            Pick(_restorePick);
            _restorePick = -1;
            InvalidateTaught();
            DropFilmShots();
            ShowFilms();
            BuildPipeline(Current);
            Remember();
            if (_film > 1 && Current is Step.Original or Step.Ink) await ShowFilmShotAsync();
            if (Current == Step.Groups) await GroupAsync();                 // a new split, the old groups are gone
        }
        catch (Exception ex)
        {
            if (seq == _seq) _status.Text = "Load failed: " + ex.Message;
        }
    }

    /// <summary>Group the regions of the scene shown (the embeddings are made once a picture and turn count).</summary>
    private async Task GroupAsync()
    {
        _busy++;
        try { await GroupCoreAsync(); }
        finally { _busy--; }
    }

    private async Task GroupCoreAsync()
    {
        if (_backend is null || _scene is null) return;
        var scene = _scene;
        int seq = ++_groupSeq;
        double similarity = (double)_similarity.Value;
        int turns = (int)_turns.Value, minSize = (int)_minSize.Value;
        double preference = (double)_preference.Value;
        string model = Model, method = Method;
        SetDetail(Step.Groups, "embedding the pieces...");
        _status.Text = model == "fourier"
            ? $"Grouping {scene.Objects.Length} regions (the Fourier descriptor of every piece)..."
            : $"Grouping {scene.Objects.Length} regions (DINOv2-{model} on every piece, "
              + (model == "base" ? "a few times slower than small" : "about 60-90 ms a piece a turn") + " the first time)...";
        try
        {
            var groups = await _backend.GroupAsync(similarity, turns, model, method, minSize, preference);
            if (seq != _groupSeq || scene != _scene) return;
            scene.Groups = groups;
            ShowRegions();
            int all = groups.Groups.Length, single = groups.Groups.Count(g => g.Length == 1);
            SetDetail(Step.Groups, (method switch
                {
                    "hdbscan" => $"HDBSCAN ≥ {minSize}",
                    "affinity" => $"affinity {preference:0.00}" + (groups.Converged ? "" : " (not settled)"),
                    _ => $"≥ {similarity:0.00}",
                })
                + $" · {all} group{(all == 1 ? "" : "s")}");
            _groupInfo.Text = $"{groups.Model}, {groups.Turns} turn{(groups.Turns > 1 ? "s" : "")}: {groups.Pieces.Length} pieces compared, "
                + $"none left out; {single} group{(single == 1 ? "" : "s")} of one region"
                + Environment.NewLine + $"embedding {groups.EmbedMs:0} ms · grouping {groups.Ms:0} ms";
            _status.Text = "";
            InvalidateTaught();                                        // the regions are taught in their groups
            Pick(_map.SelectedObject);
            _map.Invalidate();
            Remember();
        }
        catch (Exception ex)
        {
            if (seq != _groupSeq) return;
            SetDetail(Step.Groups, "not grouped: see below");
            _status.Text = "Grouping failed: " + ex.Message;
        }
    }

    /// <summary>A region clicked on the map (-1: none): shaded stronger, its measures in the side panel.</summary>
    private void Pick(int id)
    {
        _map.SelectedObject = id;
        _map.Marked = Array.Empty<int>();
        _fillingRegions = true;
        _regionList.ClearSelected();
        int row = id >= 0 ? _regionList.Items.IndexOf(id) : -1;
        if (row >= 0) { _regionList.SetSelected(row, true); _regionList.TopIndex = Math.Max(0, Math.Min(_regionList.TopIndex, row)); }
        _fillingRegions = false;
        if (_scene is null || id < 0 || id >= _scene.Objects.Length)
        {
            _picked.Text = "None.";
            _tip.SetToolTip(_regionList, "Click a region (here or on the map) to see its measures");
            return;
        }
        var o = _scene.Objects[id];
        var b = o.Box;
        string nl = Environment.NewLine;
        _picked.Text = $"Region #{id} · {o.Info.Layer}" + nl
            + $"box ({b.X}, {b.Y}) {b.Width} × {b.Height}" + nl
            + $"ink {o.Info.Ink} px · {o.Info.Pieces} pieces · {o.Info.Holes} holes";
        if (_scene.Groups is null) return;
        int group = _scene.GroupOf(id);
        var members = group >= 0 ? _scene.Groups.Groups[group] : Array.Empty<int>();
        // the regions most alike to this one, whatever their group
        var alike = _scene.Objects.Select(x => x.Info.Id).Where(j => j != id)
            .Select(j => (Id: j, Sim: _scene.Similarity(id, j))).Where(t => !double.IsNaN(t.Sim))
            .OrderByDescending(t => t.Sim).Take(4).Select(t => $"#{t.Id} {t.Sim:0.00}");
        int pieces = _scene.PiecesOf(id).Count();
        _picked.Text += nl + (group < 0 ? "not grouped"
                : $"G{group + 1} · " + (members.Length > 1 ? $"{members.Length} regions" : "1 region, like no other"))
            + $" · {pieces} piece{(pieces == 1 ? "" : "s")} compared"
            + nl + "most alike: " + string.Join(", ", alike);
        _tip.SetToolTip(_regionList, _picked.Text);
    }

    /// <summary>The list of regions, again: after a split (new regions) and after a grouping (their groups).</summary>
    private void ShowRegions()
    {
        int picked = _map.SelectedObject;
        _fillingRegions = true;
        _regionList.BeginUpdate();
        _regionList.Items.Clear();
        if (_scene is not null)
            foreach (int id in _scene.Kept.Select(o => o.Info.Id).OrderBy(i => _scene.GroupOf(i) < 0 ? int.MaxValue : _scene.GroupOf(i)).ThenBy(i => i))
                _regionList.Items.Add(id);
        _regionList.EndUpdate();
        _fillingRegions = false;
        Pick(picked);
    }

    /// <summary>The regions picked in the list.</summary>
    private List<int> PickedRegions() => _regionList.SelectedItems.OfType<int>().ToList();

    /// <summary>
    /// Regions out (a right click's Delete, or the Delete key): gone from the map and the list, and the backend groups
    /// and teaches without them; grouped again if they were grouped, then taught again. A new split brings them back.
    /// </summary>
    private async Task DeleteRegionsAsync(List<int> ids)
    {
        if (_backend is null || _scene is null || ids.Count == 0) return;
        var scene = _scene;
        _busy++;
        try
        {
            await _backend.RemoveAsync(ids);
            if (scene != _scene) return;
            bool grouped = scene.Groups is not null;
            scene.Removed.UnionWith(ids);
            scene.Groups = null;                                       // the backend dropped them: made with these regions
            scene.Shown = ShownLayer;                                  // the regions picture again, without them
            _map.Scene = scene;
            ShowRegions();
            Pick(-1);
            _status.Text = $"{ids.Count} region{(ids.Count == 1 ? "" : "s")} deleted, {scene.Kept.Count()} left"
                + (grouped ? ": grouped again" : "");
            SetDetail(Step.Regions, $"{scene.Kept.Count()} regions ({scene.Removed.Count} deleted)");
            InvalidateTaught();
            if (grouped || Current == Step.Groups) await GroupAsync();
        }
        catch (Exception ex)
        {
            _status.Text = "Delete failed: " + ex.Message;
        }
        finally { _busy--; }
    }

    /// <summary>A row: its group's colour (its own before grouping), #id, G, size, ink.</summary>
    private void DrawRegion(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || _scene is null || _regionList.Items[e.Index] is not int id || id >= _scene.Objects.Length) return;
        bool on = (e.State & DrawItemState.Selected) != 0;
        var g = e.Graphics;
        using (var fill = new SolidBrush(on ? Noir.Paper : Noir.Black)) g.FillRectangle(fill, e.Bounds);
        var o = _scene.Objects[id];
        int group = _scene.GroupOf(id);
        using (var swatch = new SolidBrush(Scene.RegionColour(group >= 0 ? group : id)))
            g.FillRectangle(swatch, e.Bounds.X + 6, e.Bounds.Y + 7, 8, 8);
        Color ink = on ? Noir.Black : Noir.Text;
        var flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
        void Cell(string text, int x, int w, TextFormatFlags align = TextFormatFlags.Left) =>
            TextRenderer.DrawText(g, text, on ? Noir.Bold : Noir.Body, new Rectangle(e.Bounds.X + x, e.Bounds.Y, w, e.Bounds.Height), ink,
                (flags & ~TextFormatFlags.Left) | align);
        Cell($"#{id}", 18, 42);
        Cell(group >= 0 ? $"G{group + 1}" : "-", 58, 36);
        Cell($"{o.Box.Width}×{o.Box.Height}", 94, 72);
        Cell($"{o.Info.Ink:N0}", 160, e.Bounds.Width - 164, TextFormatFlags.Right);
    }

    // ======================= FILMS =======================
    /// <summary>Film 1 (the golden picture) and the films added, with what teaching made of each, one radio a film:
    /// the one checked is the film whose steps are shown.</summary>
    private void ShowFilms()
    {
        var roles = _taught?.Get("films")?.EnumerateArray().ToArray() ?? Array.Empty<JsonElement>();
        string Line(int i, string path) =>
            $"{i + 1} · {Path.GetFileName(path)}" + (i < roles.Length ? $": {roles[i].Str("message")}" : i == 0 ? ": the golden" : "");
        var lines = new List<string> { _scene is null ? "1 · (Browse... a golden picture)" : Line(0, _scene.Info.Path) };
        lines.AddRange(_films.Select((f, k) => Line(k + 1, f)));
        if (_taught is not null) lines.Add("Merged ink · InkProb and the maps, all films");   // once a teach has run
        if (_film > 1 && FilmPath(_film) is null) PickFilm(1, refresh: false);
        if (_film == Merge && _taught is null) PickFilm(1, refresh: false);                 // nothing merged yet
        _fillingFilms = true;
        _filmList.BeginUpdate();
        _filmList.Items.Clear();
        _filmList.Items.AddRange(lines.ToArray<object>());
        _filmList.SelectedIndex = IndexOf(_film);
        _filmList.EndUpdate();
        _filmList.Height = Math.Min(lines.Count, 8) * _filmList.ItemHeight + 2;
        _fillingFilms = false;
    }

    /// <summary>The film of a row (the last row: the merged ink), and the row of a film.</summary>
    private int FilmAt(int row) => row >= _films.Count + 1 ? Merge : row + 1;

    private int IndexOf(int film) => film == Merge ? _films.Count + 1 : film - 1;

    /// <summary>A row of the films list: the one picked white with black text, the merged ink set apart by a line.</summary>
    private void DrawFilm(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0) return;
        bool on = e.Index == _filmList.SelectedIndex;
        using (var fill = new SolidBrush(on ? Noir.Paper : Noir.Black)) e.Graphics.FillRectangle(fill, e.Bounds);
        if (FilmAt(e.Index) == Merge)
            using (var line = new Pen(Noir.LineStrong)) e.Graphics.DrawLine(line, e.Bounds.Left, e.Bounds.Top, e.Bounds.Right, e.Bounds.Top);
        var text = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 12, e.Bounds.Height);
        TextRenderer.DrawText(e.Graphics, _filmList.Items[e.Index].ToString(), on ? Noir.Bold : Noir.Body, text,
            on ? Noir.Black : Noir.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
    }

    /// <summary>Show the pipeline of film n (1 the golden, 2.. a film added, Merge the ink of all the films), on the
    /// same step if it has one: a film's picture and its ink by the golden's threshold, its alignment; the merged
    /// InkProb shows the view after that film. Teaches first if a teach step is shown and nothing is taught.</summary>
    private void PickFilm(int n, bool refresh = true)
    {
        if (n > 1 && FilmPath(n) is null) n = 1;                       // a film gone since its row was drawn
        var keep = Current;
        _film = n;
        _fillingFilms = true;
        if (_filmList.Items.Count > IndexOf(n)) _filmList.SelectedIndex = IndexOf(n);
        _fillingFilms = false;
        _filmList.Invalidate();
        BuildPipeline(keep);
        if (!refresh) return;
        ShowLayer();
        if (!TeachStep)
        {
            _views.SetViews(Array.Empty<(string, string)>());
            return;
        }
        if (_taught is not null) ShowViews();                         // else the teach under way shows them
    }

    /// <summary>Film n's file (2.. the films added), null for the golden, the merged ink or a film gone.</summary>
    private string? FilmPath(int n) => n >= 2 && n - 2 < _films.Count ? _films[n - 2] : null;

    /// <summary>What teaching measured aligning film n (null: not taught, or not aligned).</summary>
    private JsonElement? FilmAlign(int n)
    {
        var films = _taught?.Get("films")?.EnumerateArray().ToArray();
        return films is not null && n - 1 < films.Length ? films[n - 1].Get("align") : null;
    }

    private async Task AddFilmAsync()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "Add a film: another print of the golden, as big",
            InitialDirectory = _scene is not null ? Path.GetDirectoryName(_scene.Info.Path) : null,
            Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff|All files|*.*",
            Multiselect = true,
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        await FilmsChangedAsync(() => _films.AddRange(dlg.FileNames));
    }

    /// <summary>The films changed: what was taught is gone, and is taught (and saved) again by itself.</summary>
    private Task FilmsChangedAsync(Action change)
    {
        change();
        if (_film > 1 && FilmPath(_film) is null) _film = 1;          // its film is gone: the golden's pipeline
        InvalidateTaught();
        ShowFilms();
        Remember();
        return Task.CompletedTask;
    }

    /// <summary>The film picked leaves the films (the golden stays: Browse... another); the next one is picked.</summary>
    private async Task RemoveFilmAsync()
    {
        if (FilmPath(_film) is null)
        {
            _status.Text = "Pick a film added (2, 3...) to remove it; film 1 is the golden: Browse... another.";
            return;
        }
        await FilmsChangedAsync(() =>
        {
            int k = _film;
            _films.RemoveAt(k - 2);
            _film = k - 2 < _films.Count ? k : k - 1;                   // the next film, else the one before
        });
        ShowFilms();
        PickFilm(_film);
    }

    // ======================= TEACH =======================
    /// <summary>What was taught no longer holds (a new picture, new groups, other films): its pictures go.</summary>
    private void InvalidateTaught()
    {
        _teachSeq++;                                                  // a reply under way is dropped
        _taught = null;
        _map.Shot = null;                                             // let go before the bitmaps are disposed
        _shots.Dispose();
        SetDetail(Step.InkProb, "how often a pixel is ink · not taught yet");
        SetDetail(Step.Maps, "certain, InkAlways, InkEver, InkThin · not taught yet");
        BuildPipeline(Current);                                         // a film's Align line
        _views.SetViews(Array.Empty<(string, string)>());
        _teachInfo.Text = TeachText(Current);
        ShowFilms();                                                  // no Merged ink row until the teach has run again
        if (!_restoring) Kick(_reteach);                              // taught (and saved) again by itself, after a change
    }

    private async Task TeachAsync()
    {
        _busy++;
        try { await TeachCoreAsync(); }
        finally { _busy--; }
    }

    /// <summary>The InkProb InkAlways is cut from: 255 less the lack typed.</summary>
    private int AlwaysLevel => 255 - (int)_alwaysLack.Value;

    /// <summary>InkAlways has to lie inside InkEver: the lack may not bring its level under InkEver's.</summary>
    private bool LevelsFit()
    {
        if (AlwaysLevel >= _everLevel.Value) return true;
        _status.Text = $"InkAlways lack ≤ can be at most {255 - (int)_everLevel.Value} (255 - InkEver ≥).";
        return false;
    }

    private async Task TeachCoreAsync()
    {
        if (_backend is null || _scene is null) { _status.Text = "Browse... a golden picture first."; return; }
        if (_scene.Groups is null) await GroupCoreAsync();              // the regions are taught in their groups
        if (_scene?.Groups is null) return;                            // grouping failed: the status says why
        var scene = _scene;
        int seq = ++_teachSeq;
        var films = new[] { scene.Info.Path }.Concat(_films).ToArray();
        _status.Text = $"Teaching from {films.Length} film{(films.Length == 1 ? "" : "s")}: the golden, its regions, "
            + "then every further film aligned and its ink added...";
        try
        {
            if (!LevelsFit()) return;
            var r = await _backend.TeachAsync(films, AlwaysLevel, (int)_everLevel.Value, (double)_thinCore.Value);
            if (seq != _teachSeq || scene != _scene) return;
            _map.Shot = null;
            _shots.Set(r.GetProperty("pictures"));
            _taught = r;
            BuildPipeline(Current);
            int taught = r.Int("taught");
            SetDetail(Step.InkProb, $"{taught} film{(taught == 1 ? "" : "s")} taught");
            var m = r.GetProperty("maps");
            SetDetail(Step.Maps, $"certain {m.Int("certain"):N0} · InkEver {m.Int("ink_ever"):N0} px");
            await SaveCoreAsync();
            if (seq != _teachSeq) return;
            _status.Text = $"Taught in {r.Num("ms"):0} ms: {r.Str("regions")}; saved to {_saved}.";
            ShowFilms();
            Remember();
            if (TeachStep) ShowViews();
            else _teachInfo.Text = TeachText(Current);                // the Teach box shows on every stage
        }
        catch (Exception ex)
        {
            if (seq == _teachSeq) _status.Text = "Teach failed: " + ex.Message;
        }
    }

    /// <summary>What the teach stage shown measured, in lines.</summary>
    private string TeachText(Step stage)
    {
        if (_taught is not { } r) return "";                          // not taught in this run: nothing measured to show
        string nl = Environment.NewLine;
        switch (stage)
        {
            case Step.Align:
                if (_film < 2 || _film - 1 >= r.GetProperty("films").GetArrayLength()) return "Not taught with this film: Teach again.";
                var film = r.GetProperty("films")[_film - 1];
                return $"film {_film} onto the golden: {film.Str("message")}" + nl
                    + (film.Get("align") is { } a ? Reply.Alignment(a) : "");
            case Step.InkProb:
                return $"{r.Int("taught")} film{(r.Int("taught") == 1 ? "" : "s")} taught: InkProb is the share of films "
                    + "in which a pixel is ink, black 0 to bright yellow 1 (Inferno)." + nl + "All the films taught, merged.";
            default:
                var m = r.GetProperty("maps");
                return $"golden ink {m.Int("golden_ink"):N0} px · certain {m.Int("certain"):N0} px" + nl
                    + $"InkAlways {m.Int("ink_always"):N0} · InkEver {m.Int("ink_ever"):N0} · InkThin {m.Int("ink_thin"):N0} px" + nl
                    + $"core {m.Int("core"):N0} · rim {m.Int("rim"):N0} px" + nl
                    + (m.Get("levels") is { } lv ? $"cut at InkProb ≥ {lv.Int("ever")} (InkEver), ≥ {lv.Int("always")} (InkAlways, lack ≤ {255 - lv.Int("always")}), thin ≤ {lv.Num("thin_core"):0.#} px" + nl : "")
                    + $"{r.Str("regions")} · Otsu {r.Int("threshold")}";
        }
    }

    /// <summary>The pictures of a teach stage that the last teach drew.</summary>
    private IEnumerable<(string Name, string Text)> ViewsOf(Step stage)
    {
        var all = stage switch
        {
            // named as the steps; the pictures are film n's, coarse_n... (ShotName)
            Step.Align => new[] { ("coarse", "Coarse"), ("fine", "Fine"), ("second", "Second pass"), ("before_after", "Before / after") },
            Step.InkProb => new[] { ("inkprob", "InkProb") },                // every film taught, merged: one picture
            // in the order Teach 4.2 makes them: InkEver from InkProb, thick / thin and InkThin, the erosion, InkAlways
            // (eroded | thin), the check map of them all
            Step.Maps => new[] { ("ink_ever", "InkEver"), ("thin", "Thick / thin"), ("ink_thin", "InkThin"), ("eroded", "Erosion"),
                                 ("ink_always", "InkAlways"), ("certainty", "Check map") },
            _ => Array.Empty<(string, string)>(),
        };
        return all.Where(v => _shots.PathOf(ShotName(stage, v.Item1)) is not null);
    }

    /// <summary>The picture of a view: on stage 4 the step of the film picked (coarse -> coarse_3).</summary>
    private string ShotName(Step stage, string view) => stage == Step.Align ? $"{view}_{_film}" : view;

    /// <summary>The views of the teach stage shown, the one picked last on it on the map.</summary>
    private void ShowViews()
    {
        Step stage = Current;
        _teachInfo.Text = TeachText(stage);
        var views = ViewsOf(stage).ToArray();
        if (views.Length == 0) _map.Shot = null;
        _views.SetViews(views, _viewOf.GetValueOrDefault(stage));
    }

    private async Task ShowShotAsync(string name)
    {
        Step stage = Current;
        _viewOf[stage] = name;
        _busy++;
        try
        {
            var bmp = await _shots.GetAsync(ShotName(stage, name));
            if (Current == stage && _views.Selected == name && bmp is not null && _shots.Holds(bmp)) _map.Shot = bmp;
        }
        catch (Exception ex)
        {
            _status.Text = $"Cannot show {name}: {ex.Message}";
        }
        finally { _busy--; }
    }

    /// <summary>Where the model of this golden is kept: Lab\models\&lt;golden's name&gt; (Inspect opens it).</summary>
    private string ModelFolder => Path.Combine(LabWorker.LabRoot, "models", Path.GetFileNameWithoutExtension(_scene!.Info.Path));

    /// <summary>The model written as a folder: model.json, golden.png, inkprob.png, regions.png. Every teach does it.</summary>
    private async Task SaveCoreAsync()
    {
        if (_taught is null || _backend is null || _scene is null) return;
        try
        {
            var r = await _backend.SaveModelAsync(ModelFolder);
            _saved = r.Str("folder");
            _workerModel = _saved;
            LabApp.CurrentModel = _saved;                             // Inspect's Load model opens it
            LoadLimits();
            Remember();
        }
        catch (Exception ex)
        {
            _status.Text = "Save failed: " + ex.Message;
        }
    }

    // ======================= GROUP LIMITS =======================
    /// <summary>The groups of the saved model and their limits, read from its model.json; the group picked stays.</summary>
    private void LoadLimits()
    {
        int was = LimitGroup;
        _groupLimits.Clear();
        _groupIds.Clear();
        _limitGroup.BeginUpdate();
        _limitGroup.Items.Clear();
        foreach (var (group, regions, limits) in GroupLimits.OfModel(_saved))
        {
            _groupLimits[group] = limits;
            _groupIds.Add(group);
            _limitGroup.Items.Add((group == 0 ? "ungrouped" : $"G{group}") + $" · {regions} regions");
        }
        _limitGroup.EndUpdate();
        _fillingLimits = true;
        _limitGroup.SelectedIndex = _groupIds.Count == 0 ? -1 : Math.Max(0, _groupIds.IndexOf(was));
        _fillingLimits = false;
        ShowLimits();
    }

    /// <summary>The limits of the group in the box, shown without setting them again.</summary>
    private void ShowLimits()
    {
        var l = _groupLimits.GetValueOrDefault(LimitGroup, GroupLimits.Default);
        _fillingLimits = true;
        _tolerance.Value = (decimal)l.Tolerance;
        _minArea.Value = l.MinArea;
        _minThickness.Value = l.MinThickness;
        _matchMin.Value = (decimal)l.MatchMin;
        _inkMin.Value = (decimal)l.InkMin;
        _inkMax.Value = (decimal)l.InkMax;
        _fillingLimits = false;
    }

    /// <summary>The limits in the boxes.</summary>
    private GroupLimits LimitsShown() => new((double)_tolerance.Value, (int)_minArea.Value, (int)_minThickness.Value,
        (double)_matchMin.Value, (double)_inkMin.Value, (double)_inkMax.Value);

    /// <summary>A group's regions take these limits, written into the saved model at once (a teach after keeps them);
    /// Inspect, shown again, opens the model with them.</summary>
    private async Task SetLimitsAsync(int group, GroupLimits l)
    {
        if (l.InkMin > l.InkMax) { _status.Text = "Ink ratio: the low end is above the high end."; return; }
        if (_backend is null || _saved is null) { _status.Text = "Teach first: the limits are the saved model's."; ShowLimits(); return; }
        _busy++;
        try
        {
            if (_workerModel != _saved)                               // not taught in this run: the worker opens the model
            {
                await _backend.OpenModelAsync(_saved);
                _workerModel = _saved;
            }
            var r = await _backend.LimitsAsync(group, l.Tolerance, l.MinArea, l.MinThickness, l.MatchMin, l.InkMin, l.InkMax);
            if (r.Int("regions") == 0) { _status.Text = $"The model has no group G{group}."; ShowLimits(); return; }
            _groupLimits[group] = l;
            if (LimitGroup != group) _limitGroup.SelectedIndex = _groupIds.IndexOf(group);   // shows them
            else ShowLimits();
            _status.Text = $"G{group}: {r.Int("regions")} regions, {l}; saved in the model.";
        }
        catch (Exception ex)
        {
            _status.Text = "Limits failed: " + ex.Message;
        }
        finally { _busy--; }
    }

    // ======================= AUTOMATION =======================
    // What AutomationServer reaches, always on the UI thread. Commands go through the same handlers as the mouse.

    /// <summary>The merge chosen: "fixed", "graph" or "none".</summary>
    private string MergeMode => _graphMerge.Checked ? "graph" : _dbMerge.Checked ? "dbscan" : _noMerge.Checked ? "none" : "fixed";


    /// <summary>The labels and number boxes in the radio's row: plain when it is chosen, faint when not.</summary>
    private static void ShowChoice(RadioButton radio)
    {
        if (radio.Parent is null) return;
        foreach (Control c in radio.Parent.Controls)
        {
            if (c is NoirNumber n) n.Dim = !radio.Checked;
            else if (c is Label l) l.ForeColor = radio.Checked ? Noir.Text : Noir.Faint;
        }
    }

    /// <summary>How pieces are described: DINOv2 "small" or "base", or "fourier".</summary>
    private string Model => _base.Checked ? "base" : _fourier.Checked ? "fourier" : "small";

    /// <summary>How the regions are grouped: "linkage", "hdbscan" or "affinity".</summary>
    private string Method => _hdbscan.Checked ? "hdbscan" : _affinity.Checked ? "affinity" : "linkage";

    /// <summary>A backend call is under way, or a change is still waiting for its debounce timer.</summary>
    public bool Busy => _busy > 0 || _reload.Enabled || _regroup.Enabled || _reteach.Enabled || _relimit.Enabled;

    public Form Window => this;
    public MapView Map => _map;
    public PipelineView Pipeline => _pipeline;

    public Task RestartBackendAsync() => StartBackendAsync();

    /// <summary>What Browse... does once a file is picked (the dialog itself cannot be driven).</summary>
    public Task OpenAsync(string path) => LoadImageAsync(path);

    /// <summary>Every control, depth first.</summary>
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

    /// <summary>What the window shows, as data.</summary>
    public object State() => new
    {
        picture = _scene?.Info.Path,
        width = _scene?.Width ?? 0,
        height = _scene?.Height ?? 0,
        stage = _pipeline.Selected,
        step = Current.ToString(),
        stages = _pipeline.Stages.Select(s => new { title = s.Title, detail = s.Detail }).ToArray(),
        mode = MergeMode,
        merge = new[] { (int)_merge.Value, (int)_mergeY.Value },
        alpha = new[] { (double)_alpha.Value, (double)_alphaY.Value },
        eps = new[] { (double)_eps.Value, (double)_epsY.Value },
        minSamples = (int)_minSamples.Value,
        similarity = (double)_similarity.Value,
        turns = (int)_turns.Value,
        model = Model,
        method = Method,
        minSize = (int)_minSize.Value,
        preference = (double)_preference.Value,
        regions = _scene?.Objects.Length ?? 0,
        groups = _scene?.Groups?.Groups,
        picked = _map.SelectedObject,
        region = _picked.Text,
        imageInfo = _imageInfo.Text,
        groupInfo = _groupInfo.Text,
        status = _status.Text,
        busy = Busy,
        backend = _backend is not null,
        films = (_scene is null ? Array.Empty<string>() : new[] { _scene.Info.Path }).Concat(_films).ToArray(),
        film = _film,
        filmInfo = string.Join(Environment.NewLine, _filmList.Items.Cast<object>()),
        taught = _taught is not null,
        teach = _taught is { } t ? new
        {
            regions = t.Str("regions"),
            rois = t.Int("rois"),
            align = t.Get("align") is { } a ? new { used = a.Int("used"), tried = a.Int("tried"), residual = a.Num("residual") } : null,
            maps = t.GetProperty("maps"),
        } : null,
        views = _views.Controls.OfType<RadioButton>().Select(r => (string)r.Tag!).ToArray(),
        view = TeachStep ? _views.Selected : null,
        teachInfo = _teachInfo.Text,
        saved = _saved,
        limits = _groupLimits.ToDictionary(p => $"G{p.Key}", p => p.Value),
    };

    /// <summary>This window's own commands (AUTOMATION.md). The slow ones start and return; waitIdle waits for them.</summary>
    public object? Do(string action, string? arg)
    {
        string Arg() => arg ?? throw new ArgumentException($"{action} needs an argument");
        switch (action)
        {
            case "show":                                                 // this part in front
                ShowMe?.Invoke();
                return true;
            case "addFilm":
                if (!File.Exists(Arg())) throw new FileNotFoundException("no such picture", arg);
                _ = FilmsChangedAsync(() => _films.Add(Path.GetFullPath(Arg())));
                return true;
            case "removeFilm":                                           // the film picked, or film n
                if (arg is not null && int.TryParse(arg, out int gone)) PickFilm(gone, refresh: false);
                _ = RemoveFilmAsync();
                return true;
            case "clearFilms":
                _ = FilmsChangedAsync(() => _films.Clear());
                return true;
            case "film":                                                 // a film's pipeline, as clicking film.n
                if (Arg() == "all") { PickFilm(Merge); return true; }
                if (!int.TryParse(Arg(), out int n) || n < 1 || n > _films.Count + 1)
                    throw new ArgumentException($"film is 1 (the golden) to {_films.Count + 1}, or all (the ink merged)");
                PickFilm(n);
                return true;
            case "deleteRegions":                                        // "12,15,40": those regions out, as the list's Delete
                _ = DeleteRegionsAsync(Arg().Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToList());
                return true;
            case "teach":
                _ = TeachAsync();
                return true;
            case "limits":                                               // "1=2,16": group 1, tolerance 2 px, defects from 16 px
                var parts = Arg().Split('=', ',');
                if (parts.Length != 3 || !int.TryParse(parts[0], out int group)
                    || !double.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double tol)
                    || !int.TryParse(parts[2], out int area))
                    throw new ArgumentException("limits is group=tolerance,smallest defect: 1=2,16");
                _ = SetLimitsAsync(group, _groupLimits.GetValueOrDefault(group, GroupLimits.Default) with { Tolerance = tol, MinArea = area });
                return true;
            case "restart":                                              // the worker started again, as the bar's button
                _ = StartBackendAsync();
                return true;
            default:
                throw new ArgumentException($"Teach has no command '{action}': addFilm, removeFilm, clearFilms, film, teach, limits, restart");
        }
    }
}
