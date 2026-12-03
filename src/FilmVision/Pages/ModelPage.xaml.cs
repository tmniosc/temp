using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using FilmVision.Core;
using FilmVision.Inspection;
using FilmVision.Models;
using FilmVision.Util;
using Microsoft.Win32;
using OpenCvSharp;
using Window = System.Windows.Window;
using Point = System.Windows.Point;
using Rect = OpenCvSharp.Rect;
using Size = OpenCvSharp.Size;

namespace FilmVision.Pages;

/// <summary>
/// Teaching in three presses: New, Teach, Save. The first good film becomes the golden every other film is
/// compared against and is cut into regions by itself; every further good film teaches the model how much the
/// print moves on its own. The panel on the right says how the regions are found (Region config: which pieces of
/// ink join) and grouped (Group config: how alike regions are told, and the clustering); Find regions or Group
/// does it again. The regions are edited on the picture, not in a list: a click picks one, Delete removes it, a
/// dragged box adds one made of the print inside it, and the Preset of the picked one sets the limits of its whole
/// group. A picture file dropped on the page is taught like a frame.
/// </summary>
public partial class ModelPage : UserControl
{
    private double _scale = 1;
    private PrintRoi? _picked;
    private bool _teaching;

    /// <summary>Something was taught or a region changed since the model was last saved or opened.</summary>
    private bool _dirty;

    /// <summary>The model this page last took over, so a change of model made elsewhere can be told apart.</summary>
    private PrintModel? _shown;

    /// <summary>True while the combos are written by code, so their change events are not taken for the operator's.</summary>
    private bool _syncing;

    /// <summary>True while the level boxes are written by code; a typed level waits for this timer before the maps are cut.</summary>
    private bool _fillingLevels;
    private readonly DispatcherTimer _relevel = new() { Interval = TimeSpan.FromMilliseconds(400) };

    /// <summary>What runs now, as Working last wrote it over the pipeline (the embedding's progress goes after it).</summary>
    private string _working = "";

    /// <summary>The model whose region and group settings the panel shows, so they are written in only once.</summary>
    private PrintModel? _settingsShown;

    /// <summary>Stands in while no model is open, so the panel shows the default settings.</summary>
    private readonly PrintModel _blank = new();

    /// <summary>The row of the films table shown on the picture; null or the golden's shows the golden.</summary>
    private TaughtFilm? _film;

    /// <summary>The picture of <see cref="_film"/> while it is not the golden, read once and kept while it is shown.</summary>
    private Mat? _filmPicture;
    private Mat? _filmAligned;
    private TaughtFilm? _filmPictureOf;

    /// <summary>The largest picture shown at full resolution: a film of 8192 x 3000 is, a raw 13500 x 8192 frame is not.</summary>
    private const double MaxShownPixels = 40e6;

    /// <summary>Each option's values, under the options: shown only while the option is chosen.</summary>
    private readonly Dictionary<RadioButton, FrameworkElement> _optionParams = new();

    public ModelPage()
    {
        InitializeComponent();


        _optionParams[NoneMode] = NoneParams;
        _optionParams[FixedMode] = FixedParams;
        _optionParams[GraphMode] = GraphParams;
        _optionParams[DbscanMode] = DbscanParams;
        _optionParams[LinkageMethod] = LinkageParams;
        _optionParams[HdbscanMethod] = HdbscanParams;
        _optionParams[AffinityMethod] = AffinityParams;

        // DINOv2 is offered only with its model file beside the exe
        foreach (var (radio, model) in new[] { (DinoSmallModel, PieceModel.DinoSmall), (DinoBaseModel, PieceModel.DinoBase) })
        {
            bool there = PieceDescriber.Available(model);
            radio.IsEnabled = there;
            radio.ToolTip = there
                ? $"Each piece through {RegionBuilder.ModelName(model)}: sees holes and inner detail; tens of seconds for a whole film"
                : $"Needs {PieceDescriber.ModelFile(model)}";
        }

        // A left drag on the golden adds a region and a left click picks one; the right button moves the picture.
        Viewer.DrawMode = false;                                             // boxes only after + of the regions table
        _busyTimer.Tick += (_, _) => BusyTime.Text = $"{(DateTime.Now - _busySince).TotalSeconds:0} s";
        _relevel.Tick += async (_, _) => { _relevel.Stop(); await ApplyLevelsAsync(); };
        PieceDescriber.Progress += (done, total) => Dispatcher.BeginInvoke(() =>
        {
            if (BusyPanel.Visibility == Visibility.Visible) BusyText.Text = $"{_working} · embedding {done} / {total} pieces";
        });
        Viewer.BoxDrawn += Viewer_BoxDrawn;
        Viewer.ImageClicked += Viewer_ImageClicked;

        // the pipeline starts on 3 · Groups; its Checked ran before the config boxes existed
        ShowConfigs();
        Viewer.BackgroundClicked += (_, _) => Pick(null);

        // the page laid out while another was shown squeezes its tables' columns: laid out again each time it shows
        IsVisibleChanged += (_, e) =>
        {
            if (e.NewValue is not true) return;
            RelayColumns(FilmGrid);
            RelayColumns(RegionGrid);
            RelayColumns(GroupGrid);
        };

        AppState.Current.ModelChanged += () => Dispatcher.BeginInvoke(() =>
        {
            PrintModel? model = AppState.Current.Model;
            if (!ReferenceEquals(model, _shown))
            {
                _shown = model;
                _picked = null;
                _dirty = false;
                ShowFilm(null);
            }
            FillModelCombo();
            Refresh();
        });

        IsVisibleChanged += (_, _) => { if (IsVisible) { FillModelCombo(); Refresh(); } };
        Loaded += (_, _) => { FillModelCombo(); Refresh(); };
    }

    /// <summary>The open model; a page that has none to work on makes an empty one.</summary>
    private PrintModel Model
    {
        get
        {
            if (AppState.Current.Model == null)
            {
                PrintModel fresh = new PrintModel { PixelSizeMm = AppSettings.Current.Io.PixelSizeMm };
                _shown = fresh;
                AppState.Current.Model = fresh;
            }
            return AppState.Current.Model!;
        }
    }

    // ------------------------------------------------------------------ the model

    private void FillModelCombo()
    {
        _syncing = true;
        try
        {
            List<string> names = PrintModelStore.ListModels();
            string? current = AppState.Current.Model?.Name;
            ModelCombo.Items.Clear();
            foreach (string name in names) ModelCombo.Items.Add(name);
            ModelCombo.SelectedItem = names.FirstOrDefault(n => string.Equals(n, current, StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            _syncing = false;
        }
    }

    private void ModelCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing || ModelCombo.SelectedItem is not string name) return;
        if (string.Equals(name, AppState.Current.Model?.Name, StringComparison.OrdinalIgnoreCase)) return;

        if (_teaching || AppState.Current.Inspecting || !ConfirmDiscard())
        {
            if (AppState.Current.Inspecting) Status("The Test page is inspecting with this model; try again in a moment");
            FillModelCombo();           // the selection goes back to the model that stays open
            return;
        }

        Open(name);
    }

    private void Open(string name)
    {
        PrintModel? model;
        Mouse.OverrideCursor = Cursors.Wait;
        try { model = PrintModelStore.Load(name); }
        finally { Mouse.OverrideCursor = null; }

        if (model == null)
        {
            Status($"Model '{name}' could not be opened");
            FillModelCombo();
            return;
        }

        Take(model);
        AppSettings.Current.Vision.LastModelName = model.Name;
        AppSettings.Save();
        Status($"Model '{model.Name}' opened");
    }

    /// <summary>Makes a model the open one, for every page.</summary>
    private void Take(PrintModel model)
    {
        _shown = model;
        _picked = null;
        _dirty = false;
        ShowFilm(null);
        AppState.Current.Model = model;
        FillModelCombo();
        Refresh();
    }

    private void New_Click(object sender, RoutedEventArgs e)
    {
        if (_teaching) return;
        if (AppState.Current.Inspecting) { Status("The Test page is inspecting with this model; try again in a moment"); return; }
        if (!ConfirmDiscard()) return;

        Take(new PrintModel { PixelSizeMm = AppSettings.Current.Io.PixelSizeMm });
        Status("New model");
    }

    private bool ConfirmDiscard()
    {
        if (!_dirty) return true;
        return MessageBox.Show(Window.GetWindow(this), "The open model has changes that were not saved. Throw them away?",
                               "Film Vision", MessageBoxButton.OKCancel, MessageBoxImage.Warning) == MessageBoxResult.OK;
    }

    /// <summary>The files of a model saved under a name it no longer has: its folder (JSON, golden, regions, films), and its JSON from before 1.3.0.</summary>
    private static void DropModelFiles(string name)
    {
        try
        {
            File.Delete(AppPaths.OldModelFile(name));
            string folder = Path.Combine(AppPaths.ModelDirectory, AppPaths.MakeSafe(name));      // not ModelFolder: that makes it
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
        catch (Exception ex)
        {
            AppLog.Error("MODEL", $"The files of the old name '{name}' could not be removed", ex);
        }
    }

    private void ModelNameBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { Save_Click(sender, e); e.Handled = true; }
        else if (e.Key == Key.Escape) { ModelNameBox.Text = AppState.Current.Model?.Name ?? ""; e.Handled = true; }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_teaching) return;
        PrintModel? model = AppState.Current.Model;
        if (model?.Golden is not { Ready: true }) { Status("Nothing to save: no golden picture yet"); return; }
        if (!ReadSettings(model, out string bad)) { Status(bad); return; }

        // straight into <exe>\Models, no dialog, under the name typed beside the model box. Another name RENAMES the
        // model: the films' pictures saved under the old name are read in first so they go with it, and once it is saved
        // under the new name the old files go. A name another model has is refused rather than written over
        string typed = ModelNameBox.Text.Trim();
        string? renamedFrom = null;
        if (typed.Length > 0 && !string.Equals(typed, model.Name, StringComparison.Ordinal))
        {
            bool sameFile = string.Equals(AppPaths.ModelFile(typed), AppPaths.ModelFile(model.Name ?? ""), StringComparison.OrdinalIgnoreCase);
            if (!sameFile && PrintModelStore.Exists(typed)) { Status($"A model named '{typed}' is there already: type another name"); return; }
            if (!string.IsNullOrWhiteSpace(model.Name))
            {
                foreach (TaughtFilm film in model.Films) PrintModelStore.HoldFilm(model, film);
                if (!sameFile && PrintModelStore.Exists(model.Name)) renamedFrom = model.Name;
            }
            model.Name = typed;
        }
        // nothing typed: a new model is named after the time it is first saved
        if (string.IsNullOrWhiteSpace(model.Name))
        {
            string name = $"Model_{DateTime.Now:yyyyMMdd_HHmm}";
            for (int n = 2; PrintModelStore.Exists(name); n++) name = $"Model_{DateTime.Now:yyyyMMdd_HHmm}_{n}";
            model.Name = name;
        }

        try
        {
            Mouse.OverrideCursor = Cursors.Wait;
            model.PixelSizeMm = AppSettings.Current.Io.PixelSizeMm;
            PrintModelStore.Save(model);
            if (renamedFrom != null) DropModelFiles(renamedFrom);              // the old name's files, once the new ones are written
            AppSettings.Current.Vision.LastModelName = model.Name;
            AppSettings.Save();
            _dirty = false;
            AppState.Current.RaiseModelSaved();
            FillModelCombo();
            Refresh();
            Status((renamedFrom != null ? $"Model '{renamedFrom}' renamed '{model.Name}' and saved" : $"Model '{model.Name}' saved")
                   + $" in {AppPaths.ModelDirectory}");
        }
        catch (Exception ex)
        {
            AppLog.Error("MODEL", "The model could not be saved", ex);
            Status("The model could not be saved: " + ex.Message);
        }
        finally
        {
            Mouse.OverrideCursor = null;
        }
    }

    // ------------------------------------------------------------------ the films and teaching

    /// <summary>The camera frame added last, so pressing Add film twice does not add the same frame twice.</summary>

    /// <summary>
    /// Add film: the camera's last frame when there is one not added yet; otherwise picture files, as many as are
    /// picked. The films only go into the table; Teach learns from them.
    /// </summary>
    /// <summary>The camera's picture as the Manual page shows it: its live window during View Live, else the last frame.</summary>
    private void AddCameraFilm_Click(object sender, RoutedEventArgs e)
    {
        if (_teaching) return;
        Mat? picture = ManualPage.ShownGray(out string source, out string error);
        if (picture == null) { Status(error.Length > 0 ? error : "No picture from the camera yet"); return; }
        AddFilms(new[] { (picture, source) });
    }

    /// <summary>Films from picture files (bench work, or films scanned before).</summary>
    private void AddFileFilm_Click(object sender, RoutedEventArgs e)
    {
        if (_teaching) return;
        OpenFileDialog dialog = new OpenFileDialog
        {
            Title = "Add film pictures",
            Filter = "Image files|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff|All files|*.*",
            InitialDirectory = AppSettings.Current.SaveFolder,
            Multiselect = true
        };
        if (dialog.ShowDialog() == true) AddFiles(dialog.FileNames);
    }

    /// <summary>
    /// Picture files into the films table: what Add film, a drop on the page and the automation's addFilm do. In name
    /// order as Explorer sorts them (film2 before film10), whatever order the dialog or the drop hands them over in, so
    /// film1 of a set lands first and is the golden.
    /// </summary>
    internal void AddFiles(IEnumerable<string> paths)
    {
        if (_teaching) { Status("Busy (see the pipeline): add the films once it is done"); return; }
        var films = new List<(Mat, string)>();
        var unread = new List<string>();
        foreach (string path in paths.OrderBy(p => Path.GetFileName(p), Comparer<string>.Create(StrCmpLogicalW)))
        {
            Mat? picture = AppState.LoadGray(path);
            if (picture == null) unread.Add($"{Path.GetFileName(path)} could not be read");
            else films.Add((picture, Path.GetFileName(path)));
        }
        AddFilms(films, unread);
    }

    /// <summary>
    /// Films into the table as they came, New until the next Teach; the last one added is shown. Every film of a model
    /// comes from one camera setup, so a picture of another size than the films in the table starts the model over
    /// (user: a new golden is a new model): asked first, the table is emptied and it becomes film 1, the golden; with
    /// No it is turned away. An empty table takes any size. The pictures are disposed here.
    /// </summary>
    private void AddFilms(IReadOnlyList<(Mat Picture, string Source)> films, List<string>? notes = null)
    {
        PrintModel model = Model;
        model.EnsureFilms();
        notes ??= new List<string>();
        TaughtFilm? last = null;
        int added = 0;

        // the size of the films in the table (the golden taught before does not hold: a new film 1 is a new golden)
        // (a row saved before films kept their size has none: it is the golden's film, so the golden's size)
        Size? TableSize() => model.Films.FirstOrDefault(f => f.Width > 0) is TaughtFilm first ? new Size(first.Width, first.Height)
                           : model.Films.Count > 0 && model.Golden is { Ready: true } g ? g.Gray.Size() : null;
        if (TableSize() is Size set && films.FirstOrDefault(f => f.Picture.Size() != set) is { Picture: not null } other
            && MessageBox.Show(Window.GetWindow(this),
                   $"{other.Source} is {other.Picture.Width} x {other.Picture.Height}, the films of this model are {set.Width} x {set.Height}.\n\n" +
                   "Start the model over with it? The films in the table are taken out and it becomes film 1, the golden.",
                   "Film Vision", MessageBoxButton.OKCancel, MessageBoxImage.Question) == MessageBoxResult.OK)
        {
            model.Films.Clear();
            _dirty = true;
        }

        Mouse.OverrideCursor = Cursors.Wait;
        try
        {
            foreach (var (picture, source) in films)
            {
                using (picture)
                {
                    if (TableSize() is Size s && s != picture.Size())
                    {
                        notes.Add($"{source} is {picture.Width} x {picture.Height}, the films are {s.Width} x {s.Height} (one camera setup)");
                        continue;
                    }
                    Cv2.ImEncode(".png", picture, out byte[] png, new ImageEncodingParam(ImwriteFlags.PngCompression, 1));
                    last = new TaughtFilm
                    {
                        Number = model.Films.Count + 1, Source = source, Width = picture.Width, Height = picture.Height,
                        State = FilmState.New, Png = png
                    };
                    model.Films.Add(last);
                    added++;
                }
            }
        }
        finally
        {
            Mouse.OverrideCursor = null;
        }

        if (last != null)
        {
            _dirty = true;
            ShowFilm(last);
        }
        Refresh();
        string text = added == 0 ? "No film added"
                    : $"{added} film{(added == 1 ? "" : "s")} added, {model.Films.Count} in the table: Teach learns from them";
        if (notes.Count > 0) text += "; " + string.Join("; ", notes);
        Status(text);
    }

    private void DeleteFilm_Click(object sender, RoutedEventArgs e)
    {
        if (FilmGrid.SelectedItem is TaughtFilm film) DeleteFilm(film);
        else Status("Pick a film in the table first");
    }

    /// <summary>
    /// A film out of the table; the films after it move up a row. What was learned stays as it is until the next
    /// Teach, which learns without it (and, when it was the golden's film, from a new golden with new regions).
    /// </summary>
    internal void DeleteFilm(TaughtFilm film)
    {
        PrintModel? model = AppState.Current.Model;
        if (_teaching || model == null || !model.Films.Contains(film)) return;

        int at = model.Films.IndexOf(film);
        // the files of saved films are named by their row: hold the ones that move before they are renumbered
        foreach (TaughtFilm later in model.Films.Skip(at + 1)) PrintModelStore.HoldFilm(model, later);
        model.Films.RemoveAt(at);
        for (int i = 0; i < model.Films.Count; i++) model.Films[i].Number = i + 1;

        _dirty = true;
        ShowFilm(model.Films.Count == 0 ? null : model.Films[Math.Min(at, model.Films.Count - 1)]);
        Refresh();
        string text = $"Film {film.Number} ({film.SourceText}) deleted, {model.Films.Count} left";
        Status(text + (film.Id == model.GoldenFilm ? ", it was the golden's film: the new film 1 is the golden once its pipeline runs (play, or Teach)"
                                                   : ": Teach learns again without it"));
    }

    private async void Teach_Click(object sender, RoutedEventArgs e) => await TeachAll();

    /// <summary>What one film came to at a Teach, put into its row only when the Teach goes through.</summary>
    private sealed record FilmOutcome(FilmState State, string Note, double[]? Map, double Score);

    /// <summary>
    /// Learns from every film of the table, from nothing: film 1 becomes the golden (it sets the ink threshold and the
    /// polarity), every other film is aligned to it and added to its certainty map. A film that cannot be used is
    /// marked Failed and left out. A film 1 other than the last golden's means new regions, found after it off the UI
    /// thread (<see cref="RebuildAsync"/>); the same film 1 keeps the regions, groups and presets.
    /// The new golden is built apart and put in at the end, between two films of the Test page.
    /// </summary>
    internal async Task TeachAll()
    {
        await _film1Run;                                                    // film 1 still on its way through the pipeline
        if (_teaching) return;
        if (AppState.Current.Inspecting) { Status("The Test page is inspecting with this model; try again in a moment"); return; }
        PrintModel model = Model;
        model.EnsureFilms();
        if (model.Films.Count == 0) { Status("No film to learn from: Add film first, or drop film pictures on the page"); return; }
        if (model.Films.All(f => !f.Kept)) { Status("No film with a picture to learn from: Add film first"); return; }

        _teaching = true;
        SetBusy(true);
        ShowRunning(StageMaskRun);                                           // aligning the films and adding their ink
        string? buildAfter = null;
        GoldenTemplate? golden = null;
        try
        {
            // a model from before the films were kept has rows that are only a count: nothing to learn from again
            List<TaughtFilm> films = model.Films.Where(f => f.Kept).ToList();
            int dropped = model.Films.Count - films.Count;
            int count = films.Count;
            TaughtFilm first = films[0];
            var outcome = new Dictionary<TaughtFilm, FilmOutcome>();

            Working($"Teach · film 1 of {count} becomes the golden");
            await Progress($"Teaching: film 1 of {count} becomes the golden...");
            using (Mat? picture = PrintModelStore.LoadFilm(model, first))
            {
                if (picture == null) { Status($"Film 1 has no picture ({first.SourceText}): delete it or add the film again"); return; }
                golden = GoldenTemplate.FromFrame(picture);
                golden.SetLevels(model.InkEverLevel, model.InkAlwaysLack, model.ThinCorePx);
            }
            GoldenTemplate g = golden;
            outcome[first] = new FilmOutcome(FilmState.Golden, "", null, 0);

            int failed = 0;
            foreach (TaughtFilm f in films.Skip(1))
            {
                string name = $"Film {f.Number} ({f.Source})";
                Working($"Teach · aligning film {f.Number} of {count}, adding its ink");
                await Progress($"Teaching: aligning film {f.Number} of {count} ({f.Source})...");
                using Mat? picture = PrintModelStore.LoadFilm(model, f);
                string? why = picture == null ? "its picture is gone"
                            : picture.Size() != g.Gray.Size() ? $"it is {picture.Width} x {picture.Height}, the golden {g.Width} x {g.Height}"
                            : null;
                if (why != null) { outcome[f] = new FilmOutcome(FilmState.Failed, why, null, 0); failed++; continue; }


                AlignResult align = PrintAligner.Align(g.Gray, picture!);
                if (!align.Found)
                {
                    outcome[f] = new FilmOutcome(FilmState.Failed, "not aligned to the golden: " + align.Message, null, 0);
                    failed++;
                    continue;
                }

                using Mat aligned = PrintAligner.WarpToGolden(picture!, align.GoldenToFrame, g.Gray.Size(), g.InkIsDark);
                Transform2D m = align.GoldenToFrame;

                g.Accumulate(aligned);
                outcome[f] = new FilmOutcome(FilmState.Added, "", new[] { m.A, m.B, m.Tx, m.C, m.D, m.Ty }, align.Score);
            }

            // the Test page's worker reads the golden: swap it only between two films
            while (AppState.Current.Inspecting) await Task.Delay(50);
            if (dropped > 0)
            {
                foreach (TaughtFilm kept in films) PrintModelStore.HoldFilm(model, kept);
                model.Films = films;
                for (int i = 0; i < films.Count; i++) films[i].Number = i + 1;
            }
            foreach (var (f, o) in outcome)
            {
                f.State = o.State;
                f.Note = o.Note;
                f.Map = o.Map;
                f.AlignScore = o.Score;
            }
            first.Width = golden.Width;
            first.Height = golden.Height;

            bool newGolden = model.Golden is not { Ready: true } || first.Id != model.GoldenFilm;
            GoldenTemplate? old = model.Golden;
            model.Golden = golden;
            golden = null;                                                  // the model's now
            old?.Dispose();
            model.GoldenFilm = first.Id;
            model.PixelSizeMm = AppSettings.Current.Io.PixelSizeMm;
            if (newGolden)
            {
                // the regions of another golden do not belong to this one: new ones are found below
                model.Rois = new List<PrintRoi>();
                model.Groups = new List<RoiGroup>();
                model.RegionMap?.Dispose();
                model.RegionMap = null;
                _picked = null;
            }
            ForgetFilmPicture();                                            // the films' maps are new
            ShowFilm(first);                                                // the golden: the whole pipeline open
            _dirty = true;

            int learnedFrom = model.Golden.TaughtCount;
            string learned = $"Learned from {learnedFrom} film{(learnedFrom == 1 ? "" : "s")}"
                             + (failed > 0 ? $", {failed} left out (see the table)" : "")
                             + (dropped > 0 ? $", {dropped} without a picture dropped" : "");
            // Teach runs the whole pipeline: film 1's regions and groups too. They come out the same from the same
            // golden and the same settings, so only then are they kept, with the names and presets given to them
            bool settingsChanged = SettingsChanged(model);
            if (newGolden || model.Rois.Count == 0 || settingsChanged)
                buildAfter = learned + (newGolden ? ", film 1 the golden" : settingsChanged ? ", Region / Group config changed" : "");
            else Status(learned + ": the same golden and settings, so the regions, groups, names and presets are kept");
        }
        catch (Exception ex)
        {
            AppLog.Error("MODEL", "Teaching failed", ex);
            Status("Teaching failed: " + ex.Message);
        }
        finally
        {
            golden?.Dispose();                                              // stopped or failed: the model is as it was
            SetBusy(false);
            _teaching = false;
            Refresh();
        }
        if (buildAfter != null) await RebuildAsync(buildAfter);
    }

    /// <summary>The last <see cref="RunFilm1"/>: Teach waits for it.</summary>
    private Task _film1Run = Task.CompletedTask;

    /// <summary>
    /// Film 1 through the pipeline on its own as soon as it is film 1 (added to an empty table, or moved up by a delete):
    /// it becomes the golden - its ink, its regions, its groups - so every step can be looked at before Teach. What the
    /// other films added was against another golden, so they are New again; Teach adds them and keeps these regions, as
    /// film 1 stays the golden.
    /// </summary>
    private async Task RunFilm1(string before, bool force = false, bool regions = true)
    {
        PrintModel? model = AppState.Current.Model;
        if (_teaching || model == null || model.Films.Count == 0 || GoldenIsFilm1(model) && !force || !model.Films[0].Kept) return;
        if (AppState.Current.Inspecting) { Status(before + "; the Test page is inspecting with this model: Teach makes film 1 the golden"); return; }

        TaughtFilm first = model.Films[0];
        _teaching = true;
        SetBusy(true);
        string? built = null;
        GoldenTemplate? golden = null;
        try
        {
            Working("Pipeline · 0 Original, 1 Ink mask: film 1 becomes the golden");
            await Progress($"{before}; film 1 ({first.Source}) becomes the golden...");
            golden = await Task.Run(() =>
            {
                using Mat? picture = PrintModelStore.LoadFilm(model, first);
                if (picture == null) return null;
                GoldenTemplate made = GoldenTemplate.FromFrame(picture);
                made.SetLevels(model.InkEverLevel, model.InkAlwaysLack, model.ThinCorePx);
                return made;
            });
            if (golden == null) { Status($"{before}; film 1 has no picture ({first.SourceText})"); return; }

            while (AppState.Current.Inspecting) await Task.Delay(50);
            foreach (TaughtFilm f in model.Films.Skip(1).Where(f => f.State != FilmState.New))
            {
                f.State = FilmState.New;
                f.Note = "";
                f.Map = null;
                f.AlignScore = 0;
            }
            first.State = FilmState.Golden;
            first.Note = "";
            first.Map = null;
            first.AlignScore = 0;
            first.Width = golden.Width;
            first.Height = golden.Height;

            GoldenTemplate? old = model.Golden;
            model.Golden = golden;
            golden = null;                                                  // the model's now
            old?.Dispose();
            model.GoldenFilm = first.Id;
            model.PixelSizeMm = AppSettings.Current.Io.PixelSizeMm;
            model.Rois = new List<PrintRoi>();
            model.Groups = new List<RoiGroup>();
            model.RegionMap?.Dispose();
            model.RegionMap = null;
            _picked = null;
            ForgetFilmPicture();
            ShowFilm(first);
            _dirty = true;
            built = $"{before}; film 1 is the golden";
        }
        catch (Exception ex)
        {
            AppLog.Error("MODEL", "Film 1 could not be made the golden", ex);
            Status($"{before}; film 1 could not be made the golden: {ex.Message}");
        }
        finally
        {
            golden?.Dispose();
            SetBusy(false);
            _teaching = false;
            Refresh();
        }
        if (built == null) return;
        if (regions) await RebuildAsync(built);
        else Status(built + ": its regions and groups wait for the play button of 2 or 3, or Teach");
    }

    /// <summary>A status line shown before the work goes on.</summary>
    private async Task Progress(string text)
    {
        Status(text);
        await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Background);
    }


    // ------------------------------------------------------------------ finding the regions and their groups

    private async void FindRegions_Click(object sender, RoutedEventArgs e)
    {
        (ReferenceEquals(sender, GroupButton) ? StageGroups : StageRegions).IsChecked = true;
        PrintModel? model = AppState.Current.Model;
        // film 1 not run yet: its whole pipeline, which ends with these steps
        _chain = true;
        try
        {
            if (model != null && model.Films.Count > 0 && !GoldenIsFilm1(model)) { _film1Run = RunFilm1("Film 1"); await _film1Run; }
            else await RebuildAsync("");
        }
        finally
        {
            _chain = false;
        }
    }

    /// <summary>
    /// Split, compare and group again with the panel's settings, off the UI thread (DINOv2 takes tens of seconds on
    /// a whole film), then put the new regions, groups and map in at once. Replaces every region, drawn ones too, and
    /// starts every group from the default limits.
    /// </summary>
    private async Task RebuildAsync(string before)
    {
        if (_teaching) return;
        if (AppState.Current.Inspecting) { Status("The Test page is inspecting with this model; try again in a moment"); return; }
        PrintModel model = Model;
        if (model.Golden is not { Ready: true } golden || !GoldenIsFilm1(model))
        {
            Status("Film 1 is not the golden yet: run its pipeline (play on 1 · Ink mask) or Teach");
            return;
        }
        if (!ReadSettings(model, out string bad)) { Status(bad); return; }

        _teaching = true;
        SetBusy(true);
        ShowRunning(FindButton, GroupButton);                                // split and group run together
        string lead = before.Length > 0 ? before + "; " : "";
        Working($"Pipeline · 2 Regions ({RegionBuilder.ModeText(model.RegionSplit!)}), 3 Groups ({RegionBuilder.ModelName(model.Grouping!.Model)})");
        Status(lead + $"finding regions and grouping them ({RegionBuilder.ModelName(model.Grouping!.Model)})...");
        try
        {
            PrintModel scratch = new PrintModel
            {
                RegionSplit = model.RegionSplit!.Clone(),
                Grouping = model.Grouping.Clone(),
                Defaults = model.Defaults,
                CellPx = model.CellPx
            };
            var (rois, summary) = await Task.Run(() =>
            {
                List<PrintRoi> found = RegionBuilder.Build(golden, scratch, out string text);
                return (found, text);
            });

            // the Test page's worker reads the regions and the map: swap them only between two films
            while (AppState.Current.Inspecting) await Task.Delay(50);
            model.Rois = rois;
            model.Groups = scratch.Groups;
            model.RegionMap?.Dispose();
            model.RegionMap = scratch.RegionMap;
            _dirty = true;
            _picked = null;
            Refresh();
            Status(lead + summary);
        }
        catch (Exception ex)
        {
            AppLog.Error("MODEL", "Finding the regions failed", ex);
            Status(lead + "finding the regions failed: " + ex.Message);
        }
        finally
        {
            SetBusy(false);
            _teaching = false;
        }
    }

    private void SetBusy(bool busy)
    {
        TeachButton.IsEnabled = !busy;
        StageAlignRun.IsEnabled = !busy;
        DeleteRegionButton.IsEnabled = !busy;
        NewRegionButton.IsEnabled = !busy;
        AddGroupButton.IsEnabled = !busy;
        DeleteGroupButton.IsEnabled = !busy;
        StageMaskRun.IsEnabled = !busy;
        AddCameraFilmButton.IsEnabled = AddFileFilmButton.IsEnabled = !busy;
        DeleteFilmButton.IsEnabled = !busy;
        FindButton.IsEnabled = !busy;
        GroupButton.IsEnabled = !busy;
        Mouse.OverrideCursor = busy ? Cursors.AppStarting : null;
        if (!busy)
        {
            Idle();
            ShowRunning();
        }
    }

    /// <summary>
    /// The play buttons of the steps running now, lit and blinking (the others as they were); none, all back. They stay
    /// enabled so they show in full colour, but take no click while they run.
    /// </summary>
    private void ShowRunning(params Button[] running)
    {
        foreach (Button b in new[] { StageAlignRun, FindButton, GroupButton, StageMaskRun })
        {
            bool now = running.Contains(b);
            b.Tag = now ? "running" : null;
            b.IsHitTestVisible = !now;
            if (now) b.IsEnabled = true;
        }
    }

    private readonly DispatcherTimer _busyTimer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private DateTime _busySince;

    /// <summary>Over the pipeline: what runs now, a moving bar, and the seconds it has taken, until <see cref="Idle"/>.</summary>
    private void Working(string what)
    {
        _working = what;
        BusyText.Text = what;
        if (BusyPanel.Visibility != Visibility.Visible)
        {
            _busySince = DateTime.Now;
            BusyTime.Text = "0 s";
            BusyPanel.Visibility = Visibility.Visible;
            _busyTimer.Start();
        }
    }

    private void Idle()
    {
        _busyTimer.Stop();
        BusyPanel.Visibility = Visibility.Collapsed;
    }

    /// <summary>The model's region and group settings into the panel, once a model.</summary>
    private void ShowSettings(PrintModel model)
    {
        model.GiveRoisTheirOwnSettings();                                  // fills settings a model before 1.1.0 lacks
        RegionSettings r = model.RegionSplit!;
        GroupSettings g = model.Grouping!;
        _syncing = true;
        try
        {
            (r.Mode switch { RegionMode.None => NoneMode, RegionMode.Fixed => FixedMode, RegionMode.Dbscan => DbscanMode, _ => GraphMode }).IsChecked = true;
            MergeBox.Text = r.MergePx.ToString(CultureInfo.InvariantCulture);
            MergeYBox.Text = r.MergeYPx.ToString(CultureInfo.InvariantCulture);
            AlphaBox.Text = r.AlphaX.ToString("0.##", CultureInfo.InvariantCulture);
            AlphaYBox.Text = r.AlphaY.ToString("0.##", CultureInfo.InvariantCulture);
            EpsBox.Text = r.EpsX.ToString("0.##", CultureInfo.InvariantCulture);
            EpsYBox.Text = r.EpsY.ToString("0.##", CultureInfo.InvariantCulture);
            MinSamplesBox.Text = r.MinSamples.ToString(CultureInfo.InvariantCulture);

            PieceModel shown = PieceDescriber.Available(g.Model) ? g.Model : PieceModel.Fourier;
            (shown switch { PieceModel.DinoSmall => DinoSmallModel, PieceModel.DinoBase => DinoBaseModel, _ => FourierModel }).IsChecked = true;
            (g.Method switch { GroupMethod.Hdbscan => HdbscanMethod, GroupMethod.Affinity => AffinityMethod, _ => LinkageMethod }).IsChecked = true;
            SimilarityBox.Text = g.Similarity.ToString("0.00", CultureInfo.InvariantCulture);
            MinGroupBox.Text = g.MinGroup.ToString(CultureInfo.InvariantCulture);
            PreferenceBox.Text = g.Preference.ToString("0.00", CultureInfo.InvariantCulture);
            TurnsBox.Text = g.Turns.ToString(CultureInfo.InvariantCulture);
        }
        finally
        {
            _syncing = false;
        }
        ShowOptions();
    }

    /// <summary>
    /// The panel into the model's settings. False, with what is wrong, when a value does not read or is out of its
    /// range; the model is then left as it was.
    /// </summary>
    /// <summary>The panel's Region / Group config differs from what the model's regions were found with.</summary>
    private bool SettingsChanged(PrintModel model)
    {
        var panel = new PrintModel();
        if (!ReadSettings(panel, out _)) return false;                     // a bad value: Find regions says so
        static string Json(object? o) => System.Text.Json.JsonSerializer.Serialize(o);
        return Json(panel.RegionSplit) != Json(model.RegionSplit) || Json(panel.Grouping) != Json(model.Grouping);
    }

    private bool ReadSettings(PrintModel model, out string bad)
    {
        bad = "";
        var errors = new List<string>();
        double Number(TextBox box, string name, double min, double max)
        {
            string text = box.Text.Trim().Replace(',', '.');
            if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) && v >= min && v <= max) return v;
            errors.Add($"{name} must be {min.ToString(CultureInfo.InvariantCulture)} to {max.ToString(CultureInfo.InvariantCulture)}");
            return min;
        }

        RegionSettings r = new RegionSettings
        {
            Mode = NoneMode.IsChecked == true ? RegionMode.None : FixedMode.IsChecked == true ? RegionMode.Fixed
                 : DbscanMode.IsChecked == true ? RegionMode.Dbscan : RegionMode.GraphAlpha,
            MergePx = (int)Number(MergeBox, "Fixed X", 2, 200),
            MergeYPx = (int)Number(MergeYBox, "Fixed Y", 1, 200),
            AlphaX = Number(AlphaBox, "Graph α X", 0.05, 5),
            AlphaY = Number(AlphaYBox, "Graph α Y", 0.05, 5),
            EpsX = Number(EpsBox, "DBSCAN X", 0.05, 5),
            EpsY = Number(EpsYBox, "DBSCAN Y", 0.05, 5),
            MinSamples = (int)Number(MinSamplesBox, "DBSCAN Min", 1, 50)
        };
        GroupSettings g = new GroupSettings
        {
            Model = DinoSmallModel.IsChecked == true ? PieceModel.DinoSmall : DinoBaseModel.IsChecked == true ? PieceModel.DinoBase : PieceModel.Fourier,
            Method = HdbscanMethod.IsChecked == true ? GroupMethod.Hdbscan : AffinityMethod.IsChecked == true ? GroupMethod.Affinity : GroupMethod.Linkage,
            Similarity = Number(SimilarityBox, "Similarity", 0, 1),
            MinGroup = (int)Number(MinGroupBox, "Min group", 2, 50),
            Preference = Number(PreferenceBox, "Preference", 0, 1),
            Turns = (int)Number(TurnsBox, "Turns", 1, 8)
        };
        if (errors.Count > 0) { bad = string.Join("; ", errors); return false; }

        model.RegionSplit = r;
        model.Grouping = g;
        return true;
    }

    private void Option_Checked(object sender, RoutedEventArgs e) => ShowOptions();

    /// <summary>Only the chosen option's values show, under the options; Turns only for DINOv2.</summary>
    private void ShowOptions()
    {
        foreach (var (radio, values) in _optionParams)
            values.Visibility = radio.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        TurnsParams.Visibility = FourierModel.IsChecked == true ? Visibility.Collapsed : Visibility.Visible;
    }

    // ---- picture files dropped on the page are added to the films, as Add film does

    private void Page_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = DroppedPictures(e).Count > 0 ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void Page_Drop(object sender, DragEventArgs e)
    {
        List<string> paths = DroppedPictures(e);
        if (paths.Count == 0) return;
        e.Handled = true;
        AddFiles(paths);
    }

    // ---- what the automation pipe reads and does (Core/AutomationServer.cs), always on the UI thread

    /// <summary>Teaching, or finding the regions in the background; not while a step waits for Next.</summary>
    internal bool Busy => _teaching || _chain;

    /// <summary>Set while a play button runs the steps above its own first: idle only once all of them are done.</summary>
    private bool _chain;

    internal string StatusLine => StatusText.Text;

    internal PrintRoi? Picked => _picked;

    /// <summary>What a click on a region does; null drops the pick. False when no region has that name.</summary>
    internal bool PickRegion(string? name)
    {
        PrintRoi? roi = name == null ? null : AppState.Current.Model?.Rois.FirstOrDefault(r => r.Name == name);
        if (name != null && roi == null) return false;
        Pick(roi);
        return true;
    }

    /// <summary>Explorer's name order: the digits in a name compared as numbers.</summary>
    [System.Runtime.InteropServices.DllImport("shlwapi.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern int StrCmpLogicalW(string a, string b);

    private static List<string> DroppedPictures(DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetData(DataFormats.FileDrop) is not string[] files) return new();
        return files.Where(f => Path.GetExtension(f).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".tif" or ".tiff").ToList();
    }

    // ------------------------------------------------------------------ the regions, on the picture

    private void Viewer_ImageClicked(object? sender, Point point)
    {
        PrintModel? model = AppState.Current.Model;
        if (model?.Golden is not { Ready: true } || !GoldenIsFilm1(model)) return;      // the regions are on another golden

        int x = (int)Math.Round(point.X / _scale);
        int y = (int)Math.Round(point.Y / _scale);
        Pick(RegionAt(model, x, y));
    }

    /// <summary>
    /// The region under a click, read off the label map. The picture is reduced for the screen, so a click
    /// lands up to a screen pixel's worth of golden pixels beside a thin stroke: the nearest labelled pixel
    /// within that reach is the one meant. The boxes stand in where there is no map.
    /// </summary>
    private PrintRoi? RegionAt(PrintModel model, int x, int y)
    {
        Mat? map = model.RegionMap;
        if (map != null && !map.Empty())
        {
            int reach = Math.Max(2, (int)Math.Ceiling(1.0 / Math.Max(_scale, 1e-6)));
            int best = 0;
            int bestDistance = int.MaxValue;
            for (int dy = -reach; dy <= reach; dy++)
            {
                int yy = y + dy;
                if (yy < 0 || yy >= map.Rows) continue;
                for (int dx = -reach; dx <= reach; dx++)
                {
                    int xx = x + dx;
                    if (xx < 0 || xx >= map.Cols) continue;
                    int label = map.At<ushort>(yy, xx);
                    if (label == 0) continue;
                    int distance = dx * dx + dy * dy;
                    if (distance < bestDistance) { bestDistance = distance; best = label; }
                }
            }
            if (best > 0) return model.Rois.FirstOrDefault(r => r.Label == best);
        }

        return model.Rois
            .Where(r => x >= r.X && x <= r.X + r.Width && y >= r.Y && y <= r.Y + r.Height)
            .OrderBy(r => r.Width * r.Height)
            .FirstOrDefault();
    }

    private async void Viewer_BoxDrawn(object? sender, System.Windows.Rect box)
    {
        Rect inGolden = new Rect((int)Math.Round(box.X / _scale), (int)Math.Round(box.Y / _scale),
                                 (int)Math.Round(box.Width / _scale), (int)Math.Round(box.Height / _scale));
        await DrawBox(inGolden);
    }

    /// <summary>
    /// What a box dragged on the picture does once + gave the regions table a new row (golden pixels), regions run or
    /// not: film 1's golden is built first when it is not yet (its ink only, fast), then the print inside the box becomes
    /// that row's region, with the name and group typed in it.
    /// </summary>
    internal async Task DrawBox(Rect inGolden)
    {
        PrintModel? model = AppState.Current.Model;
        if (model == null || _teaching || _draft == null) return;
        if (!ShowsGolden(model)) { Status("Regions are drawn on film 1, the golden: pick it in the films table"); return; }
        if (!GoldenIsFilm1(model))
        {
            // film 1's golden first: its ink only, fast; its regions wait for the play buttons
            _chain = true;
            try
            {
                _film1Run = RunFilm1("Film 1", regions: false);
                await _film1Run;
            }
            finally
            {
                _chain = false;
            }
            if (!GoldenIsFilm1(model)) return;
            StageRegions.IsChecked = true;
        }
        AddDraft(inGolden);
    }

    /// <summary>The row + gave the regions table: a region with a name and a group, no shape until a box is dragged.</summary>
    private PrintRoi? _draft;

    internal bool HasDraft => _draft != null;

    private void NewRegion_Click(object sender, RoutedEventArgs e) => NewRegion();

    /// <summary>What + over the regions table does: a new row, picked, to name and group; a box dragged on the picture gives it its print.</summary>
    internal bool NewRegion(string? name = null, string? group = null)
    {
        PrintModel? model = AppState.Current.Model;
        if (model == null || _teaching || model.Films.Count == 0) { Status("Add film 1 first"); return false; }
        if (!ShowsGolden(model)) { Status("Regions are drawn on film 1, the golden: pick it in the films table"); return false; }
        _draft = new PrintRoi { Name = name ?? model.NextRoiName() };
        if (model.Groups.FirstOrDefault(g => g.Name == group || g.Id == group) is RoiGroup into)
        {
            _draft.Group = into.Number;
            _draft.Kind = into.Preset;
            _draft.Limits = into.Limits.Clone();
        }
        _picked = null;
        Viewer.DrawMode = true;
        _regionRowsOf = null;                                                // the table made again, the new row with it
        if (_stage != 2)
        {
            _syncing = true;
            StageRegions.IsChecked = true;
            _syncing = false;
        }
        Refresh();
        Status($"New region {_draft.Name}: drag a box on the picture around its print (Esc or the bin forgets it); name and group it in its row");
        return true;
    }

    private void CancelDraft()
    {
        if (_draft == null) return;
        string name = _draft.Name;
        _draft = null;
        Viewer.DrawMode = false;
        _regionRowsOf = null;
        Refresh();
        Status($"New region {name} forgotten");
    }

    /// <summary>
    /// The new row's box drawn: the box only SELECTS, the region is the print inside it (a box on blank film becomes a
    /// watch on that blank film), with the row's name and group; regions the box swallowed whole are gone.
    /// </summary>
    private bool AddDraft(Rect box)
    {
        PrintModel? model = AppState.Current.Model;
        if (_draft is not PrintRoi draft || model?.Golden is not { Ready: true } golden) return false;
        if (RegionNameProblem(model, null, draft.Name) is string bad) { Status($"Not added: {bad}; rename it in its row"); return false; }

        PrintRoi? roi = RegionBuilder.FromBox(golden, model, box, null, draft.Name);
        if (roi == null) { Status("Nothing to make a region of there: drag another box"); return false; }
        int swallowed = RegionBuilder.DropEmptied(model, box);
        if (draft.Group > 0)
        {
            roi.Group = draft.Group;
            roi.Kind = draft.Kind;
            roi.Limits = draft.Limits.Clone();
        }
        model.Rois.Add(roi);
        _draft = null;
        Viewer.DrawMode = false;
        _dirty = true;
        // shown in its own colour, not picked (a picked region is white, which on bright ink looks untouched); its row
        // in the table is brought into sight
        _picked = null;
        _regionRowsOf = null;
        Refresh();
        if (_regionRows.FirstOrDefault(r => ReferenceEquals(r.Roi, roi)) is RegionRow added)
            Dispatcher.BeginInvoke(() => RegionGrid.ScrollIntoView(added), DispatcherPriority.Loaded);
        string group = model.GroupOf(roi)?.Name ?? "";
        Status((roi.AreaPx > 0 ? $"Region {roi.Name} added: {roi.AreaPx} px of print" : $"Region {roi.Name} added on blank film, {roi.Width} x {roi.Height} px")
               + (group.Length > 0 ? $", in {group}" : "")
               + (swallowed > 0 ? $", {swallowed} region{(swallowed == 1 ? "" : "s")} taken into it" : ""));
        return true;
    }

    /// <summary>What + , a name and a group in the new row, and a box dragged do (automation): the box in golden pixels.</summary>
    internal bool AddRegion(int x, int y, int width, int height, string? name, string? group)
    {
        PrintModel? model = AppState.Current.Model;
        if (model?.Golden is not { Ready: true } || !GoldenIsFilm1(model)) throw new ArgumentException("film 1 is not the golden yet");
        return NewRegion(name, group) && AddDraft(new Rect(x, y, width, height));
    }

    private static string? RegionNameProblem(PrintModel model, PrintRoi? roi, string name) =>
        name.Length == 0 ? "a region needs a name"
        : model.Rois.Any(r => !ReferenceEquals(r, roi) && string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase))
            ? $"{name} is taken by another region" : null;

    // ---- groups made and deleted by hand

    private void AddGroup_Click(object sender, RoutedEventArgs e) => AddGroup();

    /// <summary>A new group, empty, with the default limits; regions are moved into it by hand.</summary>
    internal RoiGroup? AddGroup()
    {
        PrintModel? model = AppState.Current.Model;
        if (model == null || _teaching) return null;
        int number = model.Groups.Count == 0 ? 1 : model.Groups.Max(g => g.Number) + 1;
        var group = new RoiGroup { Number = number, Preset = RoiKind.Area, Limits = RoiLimits.For(RoiKind.Area) };
        model.Groups.Add(group);
        _dirty = true;
        _regionRowsOf = null;                                                // the group boxes offer it
        Refresh();
        Status($"Group {group.Name} added: move regions into it from their group box");
        return group;
    }

    /// <summary>The groups picked in the table (several with Ctrl / Shift): the bin and the right click delete them all.</summary>
    private void DeleteGroup_Click(object sender, RoutedEventArgs e)
    {
        List<RoiGroup> groups = GroupGrid.SelectedItems.OfType<GroupRow>().Select(r => r.Group).ToList();
        if (groups.Count == 0) { Status("Pick a group in the table first"); return; }
        DeleteGroups(groups);
    }

    private void GroupGrid_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        List<GroupRow> rows = GroupGrid.SelectedItems.OfType<GroupRow>().ToList();
        if (rows.Count == 0) { e.Handled = true; return; }
        DeleteGroupsItem.Header = rows.Count == 1 ? $"Delete {rows[0].Group.Name}" : $"Delete {rows.Count} groups";
    }

    /// <summary>A group out of the model; its regions stay, in no group (blank), with the limits they had.</summary>
    internal void DeleteGroup(RoiGroup group) => DeleteGroups(new[] { group });

    private void DeleteGroups(IReadOnlyList<RoiGroup> groups)
    {
        PrintModel? model = AppState.Current.Model;
        if (model == null || _teaching) return;
        groups = groups.Where(model.Groups.Contains).ToList();
        if (groups.Count == 0) return;
        int left = 0;
        foreach (RoiGroup group in groups)
        {
            foreach (PrintRoi roi in model.Rois.Where(r => r.Group == group.Number)) { roi.Group = 0; left++; }
            model.Groups.Remove(group);
        }
        _dirty = true;
        _regionRowsOf = null;
        Refresh();
        Status((groups.Count == 1 ? $"Group {groups[0].Name}" : $"{groups.Count} groups") + " deleted"
               + (left > 0 ? $": {left} regions are in no group now" : ""));
    }

    private void Pick(PrintRoi? roi)
    {
        _picked = roi;
        if (roi != null && _stage is not (2 or 3) && StageRegions.IsEnabled && StageRegions.Visibility == Visibility.Visible)
        {
            // the tables live on steps 2 and 3: a region picked elsewhere opens 2, where its row is
            _syncing = true;
            StageRegions.IsChecked = true;
            _syncing = false;
        }
        Refresh();
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (_draft != null && (_picked == null || RegionGrid.SelectedItem is RegionRow { Roi: var r } && ReferenceEquals(r, _draft))) CancelDraft();
        else DeletePicked();
    }

    /// <summary>The regions picked in the table (several with Ctrl / Shift), else the one picked on the picture.</summary>
    private void DeletePicked()
    {
        PrintModel? model = AppState.Current.Model;
        if (model == null) return;
        List<PrintRoi> gone = PickedRegions();
        if (gone.Count == 0 && _picked != null && !ReferenceEquals(_picked, _draft)) gone.Add(_picked);
        if (gone.Count == 0) return;

        foreach (PrintRoi roi in gone)
        {
            RegionBuilder.Remove(model, roi);
            model.Rois.Remove(roi);
        }
        _dirty = true;
        Pick(null);
        Status((gone.Count == 1 ? $"Region {gone[0].Name}" : $"{gone.Count} regions") + $" deleted, {model.Rois.Count} left");
    }

    private void Page_KeyDown(object sender, KeyEventArgs e)
    {
        if (_draft != null && e.Key == Key.Escape && e.OriginalSource is not TextBox) { CancelDraft(); e.Handled = true; return; }
        if (e.OriginalSource is TextBox) return;                            // Delete in a name box deletes letters
        if (_picked == null && RegionGrid.SelectedItems.Count < 2) return;
        if (e.Key == Key.Delete) { DeletePicked(); e.Handled = true; }
        else if (e.Key == Key.Escape) { Pick(null); e.Handled = true; }
    }

    // ------------------------------------------------------------------ the screen

    private void Refresh()
    {
        ShowModel();
        Redraw();
    }

    private void ShowModel()
    {
        PrintModel? model = AppState.Current.Model;
        if (_picked != null && (model == null || !model.Rois.Contains(_picked))) _picked = null;
        // The panel shows the model's settings, the defaults while there is no model, and a model made just now (by
        // Teach, with no settings of its own yet) takes what the panel shows instead of resetting it.
        if (!ReferenceEquals(model ?? _blank, _settingsShown))
        {
            bool panelFilled = _settingsShown != null;
            _settingsShown = model ?? _blank;
            if (!(model is { RegionSplit: null } && panelFilled && ReadSettings(model, out _))) ShowSettings(model ?? _blank);
        }

        string text = model?.Golden is { Ready: true } g
            ? $"{g.Width} x {g.Height} px     {g.TaughtCount} film{(g.TaughtCount == 1 ? "" : "s")} taught     {model.Rois.Count} regions"
              + (model.Groups.Count > 0 ? $" in {model.Groups.Count} groups" : "")
            : model == null ? "No model" : "No golden picture yet";
        GoldenText.Text = _dirty ? text + "     not saved" : text;
        if (!ModelNameBox.IsKeyboardFocused) ModelNameBox.Text = model?.Name ?? "";
        ShowLevels(model);
        ShowFilms(model);
        ShowStages(model);
        ShowRegions(model);

    }

    private void Redraw()
    {
        if (!IsLoaded) return;

        PrintModel? model = AppState.Current.Model;
        GoldenTemplate? golden = model?.Golden is { Ready: true } g ? g : null;
        bool goldenShown = golden != null && GoldenOnScreen(model!);
        // another film: 0 · Original as it was added, the other steps aligned to the golden
        Mat? source = goldenShown ? golden!.Gray : model == null ? null : FilmPicture(model, aligned: _stage != 0);
        if (model == null || source == null || source.Empty())
        {
            Viewer.Source = null;
            return;
        }

        // the film's own pixels, so a zoom stays sharp; only a picture past MaxShownPixels (a whole raw frame) is
        // reduced. Every step at the same size, so the viewer keeps its zoom from one step to the next
        _scale = Math.Min(1.0, Math.Sqrt(MaxShownPixels / Math.Max(1.0, (double)source.Width * source.Height)));
        Mat picture;
        switch (_stage)
        {
            case 1:
                // the golden's own threshold, the one every film's ink is read with; film 1 not taught yet, its own Otsu
                bool ownOtsu = golden == null || !goldenShown && ShowsGolden(model);
                using (Mat ink = ownOtsu ? OtsuInk(source) : golden!.Mask(source)) picture = DefectOverlay.RenderPlain(ink, _scale);
                break;
            case 2 or 3 when goldenShown:
                // on 3 a click picks the region's whole group; on 2 the region alone
                picture = DefectOverlay.RenderGolden(source, model.Rois, _scale, _picked?.Id, model.RegionMap, byGroup: _stage == 3,
                                                     pickedGroup: _stage == 3 ? _picked?.Group ?? 0 : 0);
                break;
            case 5 when golden != null:
                // a film after film 1 over the golden: cyan the golden, red the film, white where both have ink
                picture = DefectOverlay.RenderPair(golden.Gray, source, _scale);
                break;
            case 4 when golden != null:
                picture = DefectOverlay.RenderLearned(golden, _scale);
                break;
            default:
                picture = DefectOverlay.RenderPlain(source, _scale);
                break;
        }
        using (picture)
        {
            Viewer.Source = ImageTools.ToBitmapSource(picture);
            Viewer.SourceScale = _scale > 0 ? 1.0 / _scale : 1.0;
        }
        ShowLegend(model, golden, goldenShown);
    }

    /// <summary>What the colours of the step shown mean, over the picture; nothing for the plain original.</summary>
    private void ShowLegend(PrintModel model, GoldenTemplate? golden, bool goldenShown)
    {
        int filmNumber = ShownRow(model)?.Number ?? 1;
        List<LegendEntry>? entries = _stage switch
        {
            1 => new()
            {
                LegendEntry.Of(255, 255, 255, "ink"),
                LegendEntry.Of(0, 0, 0, "film (no ink)"),
                new(null, golden != null && !(ShowsGolden(model) && !goldenShown) ? $"threshold of the golden, Otsu {golden.Threshold}" : "Otsu, read off this film")
            },
            5 when golden != null => new()
            {
                LegendEntry.Of(0, 255, 255, "golden (film 1)"),
                LegendEntry.Of(255, 0, 0, $"film {filmNumber}"),
                LegendEntry.Of(255, 255, 255, "both: lined up"),
                new(null, ShownRow(model)?.Map != null ? "a coloured rim is where they differ" : "not aligned yet: play or TEACH")
            },
            4 when golden != null => new()
            {
                LegendEntry.Of(255, 255, 255, "must be printed: core of thick ink"),
                LegendEntry.Of(154, 154, 154, "must be printed: thick ink round the core"),
                LegendEntry.Of(63, 191, 111, "fine trace: checked more strictly"),
                LegendEntry.Of(230, 200, 74, "rim of thick ink, eroded: ink or none, both fine"),
                LegendEntry.Of(232, 137, 58, "in some films: ink or none, both fine"),
                LegendEntry.Of(0, 0, 0, "in none: extra ink is a defect")
            },
            2 when goldenShown && model.Rois.Count > 0 => new()
            {
                new(null, "a colour a region"),
                LegendEntry.Of(255, 255, 255, "picked")
            },
            3 when goldenShown && model.Rois.Count > 0 => new()
            {
                new(null, "a colour a group (its square in the Groups table)"),
                LegendEntry.Of(255, 255, 255, "picked group")
            },
            _ => null
        };
        LegendItems.ItemsSource = entries;
        LegendBox.Visibility = entries == null ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>The ink of a film no golden has been taught from yet: Otsu, the darker side when it is the smaller.</summary>
    private static Mat OtsuInk(Mat gray)
    {
        Mat dark = new Mat();
        Cv2.Threshold(gray, dark, 0, 255, ThresholdTypes.BinaryInv | ThresholdTypes.Otsu);
        if (Cv2.CountNonZero(dark) * 2 >= gray.Rows * gray.Cols) Cv2.BitwiseNot(dark, dark);
        return dark;
    }

    // ------------------------------------------------------------------ the films

    /// <summary>The films table: one row per film, the shown one selected (film 1 when none is).</summary>
    private void ShowFilms(PrintModel? model)
    {
        List<TaughtFilm>? films = model?.Films;
        if (_film != null && (films == null || !films.Contains(_film))) ShowFilm(null);

        _syncing = true;
        try
        {
            if (!ReferenceEquals(FilmGrid.ItemsSource, films)) FilmGrid.ItemsSource = films;
            else FilmGrid.Items.Refresh();
            FilmGrid.SelectedItem = _film ?? films?.FirstOrDefault();
            bool none = films == null || films.Count == 0;
            FilmGrid.Visibility = none ? Visibility.Collapsed : Visibility.Visible;
            FilmEmptyText.Visibility = none ? Visibility.Visible : Visibility.Collapsed;
        }
        finally
        {
            _syncing = false;
        }
    }

    private void FilmGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing || FilmGrid.SelectedItem is not TaughtFilm film || ReferenceEquals(film, _film)) return;
        PickFilm(film);
    }

    /// <summary>
    /// What a click on a row does: the picture shows that film. The golden's film opens every step of the pipeline;
    /// any other film only its original and its ink mask, as the regions and groups are the golden's.
    /// </summary>
    private void PickFilm(TaughtFilm film)
    {
        ShowFilm(film);
        PrintModel? model = AppState.Current.Model;
        ShowStages(model);
        Redraw();
        if (model == null) return;

        bool golden = film.Number == 1 && GoldenIsFilm1(model);
        string name = $"Film {film.Number} ({film.SourceText})";
        Status(golden ? $"{name}, the golden: every step of the pipeline is read off it"
             : !film.Kept ? $"Film {film.Number} was taught before its picture was kept: it is in what was learned, there is nothing to show"
             : _filmPicture == null ? $"{name}: its picture could not be read"
             : film.Number == 1 ? $"{name}, the golden once its pipeline runs: its original and its ink now; a play button (or Teach) finds its regions and groups"
             : film.State == FilmState.New ? $"{name} as added, not taught yet: " +
                   (model.Golden is { Ready: true } ? "Teach aligns it to the golden and adds its ink" : "Teach aligns it to film 1, the golden")
             : film.State == FilmState.Failed ? $"{name} was left out at the last Teach: {film.Note}"
             : $"{name}, aligned to the golden at {film.AlignScore:0.00}: its original and its ink (the golden's threshold); the regions and groups are the golden's");
    }

    /// <summary>The row shown: the one picked, film 1 while none is.</summary>
    private TaughtFilm? ShownRow(PrintModel model) => _film ?? model.Films.FirstOrDefault();

    /// <summary>Film 1 is the one shown (or nothing is picked): the golden, taught yet or not, so the whole pipeline is open.</summary>
    private bool ShowsGolden(PrintModel model) => ShownRow(model) is not TaughtFilm row || row.Number == 1;

    /// <summary>The golden in the model is film 1's: taught, and film 1 not added or deleted since.</summary>
    private static bool GoldenIsFilm1(PrintModel model) =>
        model.Golden is { Ready: true } && (model.Films.Count == 0 || model.Films[0].Id == model.GoldenFilm);

    /// <summary>The golden itself is on the picture, its regions and groups with it.</summary>
    private bool GoldenOnScreen(PrintModel model) => ShowsGolden(model) && GoldenIsFilm1(model);

    /// <summary>The film to show from now on (null: film 1); the picture of the one shown before is let go.</summary>
    private void ShowFilm(TaughtFilm? film)
    {
        _film = film;
        if (ReferenceEquals(film, _filmPictureOf)) return;
        ForgetFilmPicture();
    }

    private void ForgetFilmPicture()
    {
        _filmPicture?.Dispose();
        _filmPicture = null;
        _filmAligned?.Dispose();
        _filmAligned = null;
        _filmPictureOf = null;
    }

    /// <summary>
    /// The picture of the film shown when it is not the golden, read once: as it was added (<paramref name="aligned"/>
    /// false, what 0 · Original shows), or aligned to the golden with the map the last Teach found for it (the same
    /// picture when it has none: not taught yet, or kept aligned already). Null when there is no picture.
    /// </summary>
    private Mat? FilmPicture(PrintModel model, bool aligned = false)
    {
        TaughtFilm? row = ShownRow(model);
        if (row == null) return null;
        if (!ReferenceEquals(_filmPictureOf, row))
        {
            ForgetFilmPicture();
            try
            {
                _filmPicture = PrintModelStore.LoadFilm(model, row);
            }
            catch (Exception ex)
            {
                AppLog.Error("MODEL", $"Film {row.Number} could not be read", ex);
                _filmPicture = null;
            }
            _filmPictureOf = row;
        }
        if (!aligned || _filmPicture == null) return _filmPicture;
        if (_filmAligned == null && row.Transform() is Transform2D map && model.Golden is { Ready: true } g && _filmPicture.Size() == g.Gray.Size())
            _filmAligned = PrintAligner.WarpToGolden(_filmPicture, map, g.Gray.Size(), g.InkIsDark);
        return _filmAligned ?? _filmPicture;
    }

    /// <summary>What was learned no longer matches the table: a film added or deleted, or another film 1, since the last Teach.</summary>
    private static bool LearnedIsStale(PrintModel model, GoldenTemplate g) =>
        model.Films.Any(f => f.State == FilmState.New)
        || model.Films.Count(f => f.State is FilmState.Golden or FilmState.Added) != g.TaughtCount
        || model.Films.Count > 0 && model.Films[0].Id != model.GoldenFilm;

    /// <summary>The number of the film shown, 1 the golden.</summary>
    internal int ShownFilm => _film?.Number ?? 1;

    /// <summary>What a click on the row of film <paramref name="number"/> does. False when there is no such film.</summary>
    internal bool PickFilm(int number)
    {
        TaughtFilm? film = AppState.Current.Model?.Films.FirstOrDefault(f => f.Number == number);
        if (film == null) return false;
        PickFilm(film);
        ShowFilms(AppState.Current.Model);
        return true;
    }

    /// <summary>What Delete film does on the row of film <paramref name="number"/>. False when there is no such film.</summary>
    internal bool DeleteFilm(int number)
    {
        TaughtFilm? film = AppState.Current.Model?.Films.FirstOrDefault(f => f.Number == number);
        if (film == null) return false;
        DeleteFilm(film);
        return true;
    }

    // ------------------------------------------------------------------ the pipeline

    /// <summary>The step shown: 0 original, 1 ink mask, 2 regions, 3 groups; 4 the learned mask (outside the pipeline).</summary>
    private int _stage = 3;

    internal int Stage => _stage;

    /// <summary>What a click on a step of the pipeline (or on Learned mask, 4) does.</summary>
    internal void ShowStage(int stage)
    {
        if (stage is < 0 or > 5) throw new ArgumentException($"stage {stage}: 0 to 3 are the pipeline, 4 the learned mask, 5 align");
        RadioButton step = stage switch { 0 => StageGolden, 1 => StageInk, 2 => StageRegions, 3 => StageGroups, 4 => StageMask, _ => StageAlign };
        if (!step.IsEnabled || step.Visibility != Visibility.Visible)
            throw new ArgumentException($"stage {stage} is not open: " + stage switch
            {
                4 => "nothing is learned yet",
                5 => "only a film after film 1 is aligned",
                _ => "only film 1, the golden, has regions and groups"
            });
        step.IsChecked = true;
    }

    private void Stage_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is not RadioButton { Tag: string tag } || !int.TryParse(tag, out int stage)) return;
        _stage = stage;
        ShowConfigs();
        if (IsLoaded && !_syncing) Refresh();                            // the picked bar says region or group by step
    }

    /// <summary>
    /// Only the config of the step shown: the merge with the regions, the grouping with the groups. The other one is
    /// hidden, not collapsed, in the same cell, so both are as tall and the table under them does not move.
    /// </summary>
    private void ShowConfigs()
    {
        // the configs open from the gear toggle of their step; another step shown closes them
        if (RegionConfigPopup == null || GroupConfigPopup == null) return;
        if (_stage != 2) RegionConfigPopup.IsOpen = false;
        if (_stage != 3) GroupConfigPopup.IsOpen = false;
    }

    /// <summary>The settings toggle of step 2 or 3 turned on (its popup shown): that step shown too.</summary>
    private void ConfigToggle_Checked(object sender, RoutedEventArgs e)
    {
        RadioButton step = ReferenceEquals(sender, RegionConfigButton) ? StageRegions : StageGroups;
        if (step.IsEnabled) step.IsChecked = true;
        else (ReferenceEquals(sender, RegionConfigButton) ? RegionConfigPopup : GroupConfigPopup).IsOpen = false;
    }

    /// <summary>What turning the settings toggle of step 2 or 3 on does (automation too): the step shown and its config opened.</summary>
    internal void ShowConfig(int stage)
    {
        RadioButton step = stage == 2 ? StageRegions : stage == 3 ? StageGroups : throw new ArgumentException("the configs are of steps 2 and 3");
        if (!step.IsEnabled || step.Visibility != Visibility.Visible) throw new ArgumentException($"step {stage} is not open: only film 1, the golden, has regions and groups");
        step.IsChecked = true;
        (stage == 2 ? RegionConfigPopup : GroupConfigPopup).IsOpen = true;
    }

    /// <summary>The run button on Learned mask: every film aligned and its ink added, as Teach does; the mask shown.</summary>
    private async void MaskRun_Click(object sender, RoutedEventArgs e)
    {
        StageMask.IsChecked = true;
        await TeachAll();
    }

    /// <summary>The run button on 1 · Align: the film shown aligned to the golden now.</summary>
    private async void AlignRun_Click(object sender, RoutedEventArgs e)
    {
        StageAlign.IsChecked = true;
        if (AppState.Current.Model is not PrintModel model || ShownRow(model) is not TaughtFilm film) return;
        _chain = true;
        try
        {
            if (!GoldenIsFilm1(model))
            {
                _film1Run = RunFilm1("Film 1", regions: false);              // the step above it first
                await _film1Run;
                ShowFilm(film);                                              // back to the film it was pressed on
                StageAlign.IsChecked = true;
            }
            await AlignFilm(film);
        }
        finally
        {
            _chain = false;
        }
    }

    /// <summary>
    /// One film after film 1 aligned to the golden, off the UI thread: its map and score into its row, so it is shown
    /// aligned. Nothing is learned from it: Teach adds its ink.
    /// </summary>
    internal async Task AlignFilm(TaughtFilm film)
    {
        PrintModel? model = AppState.Current.Model;
        if (_teaching || model == null || film.Number == 1 || !film.Kept) return;
        if (model.Golden is not { Ready: true } golden || !GoldenIsFilm1(model)) { Status("Film 1 is not the golden yet: run its pipeline (play on 1 · Ink mask on film 1) or Teach"); return; }

        _teaching = true;
        SetBusy(true);
        ShowRunning(StageAlignRun);
        Working($"Pipeline · 1 Align: film {film.Number} to the golden");
        try
        {
            var (map, score, why) = await Task.Run(() =>
            {
                using Mat? picture = PrintModelStore.LoadFilm(model, film);
                if (picture == null) return ((Transform2D?)null, 0.0, "its picture is gone");
                if (picture.Size() != golden.Gray.Size()) return (null, 0.0, $"it is {picture.Width} x {picture.Height}, the golden {golden.Width} x {golden.Height}");
                AlignResult a = PrintAligner.Align(golden.Gray, picture);
                return a.Found ? (a.GoldenToFrame, a.Score, "") : (null, 0.0, "not aligned to the golden: " + a.Message);
            });
            if (map is Transform2D m)
            {
                film.Map = new[] { m.A, m.B, m.Tx, m.C, m.D, m.Ty };
                film.AlignScore = score;
                if (film.State == FilmState.Failed) film.State = FilmState.New;
                film.Note = "";
                Status($"Film {film.Number} aligned: moved {m.Tx:0.0}, {m.Ty:0.0} px, turned {m.RotationDeg:0.00}°, score {score:0.00}"
                       + (film.State == FilmState.New ? "; Teach adds its ink" : ""));
            }
            else
            {
                film.Map = null;
                film.State = FilmState.Failed;
                film.Note = why;
                Status($"Film {film.Number} could not be aligned: {why}");
            }
            ForgetFilmPicture();                                            // shown with the new map
            _dirty = true;
        }
        catch (Exception ex)
        {
            AppLog.Error("MODEL", $"Aligning film {film.Number} failed", ex);
            Status($"Aligning film {film.Number} failed: {ex.Message}");
        }
        finally
        {
            SetBusy(false);
            _teaching = false;
            Refresh();
        }
    }


    /// <summary>
    /// The line under each step - what it shows of the film shown - and which steps are open: all four for film 1, the
    /// golden (before Teach too, with the settings Teach will find its regions by); Original and Ink mask for another;
    /// the learned mask once something is learned. A step that closes falls back to Original.
    /// </summary>
    private void ShowStages(PrintModel? model)
    {
        GoldenTemplate? g = model?.Golden is { Ready: true } gg ? gg : null;
        TaughtFilm? row = model == null ? null : ShownRow(model);
        bool film1 = model != null && ShowsGolden(model) && (g != null || row != null);
        bool goldenShown = g != null && GoldenOnScreen(model!);

        // film 1: Original, Ink mask, Regions, Groups. A film after it: Original, Align, Ink mask
        bool other = row != null && !film1;
        StageRegions.Visibility = other ? Visibility.Collapsed : Visibility.Visible;
        StageGroups.Visibility = StageRegions.Visibility;
        StageAlign.Visibility = other ? Visibility.Visible : Visibility.Collapsed;
        StageAlign.IsEnabled = other;                                      // its play button builds the golden first
        StageInkTitle.Text = other ? "2 · Ink mask" : "1 · Ink mask";
        StageRegions.IsEnabled = film1;
        StageGroups.IsEnabled = film1;
        StageMask.IsEnabled = g != null;
        if (_stage is 2 or 3 && !film1 || _stage == 4 && g == null || _stage == 5 && !other)
        {
            _syncing = true;
            StageGolden.IsChecked = true;
            _syncing = false;
        }

        PipelineBox.Header = row == null ? "Pipeline" : $"Pipeline · film {row.Number}{(film1 ? ", the golden" : "")}";
        StageGoldenText.Text = row == null ? "no film yet: + adds film 1, the golden"
            : goldenShown ? $"film 1, the golden · {g!.Width} × {g.Height} px"
            : !row.Kept ? $"film {row.Number} · its picture was not kept"
            : film1 ? $"film 1, the golden at the next Teach · {row.Width} × {row.Height} px"
            : $"film {row.Number} · as added" + row.State switch
            {
                FilmState.New => ", not taught yet",
                FilmState.Failed => ", left out at the last Teach",
                _ => ""
            };
        StageInkText.Text = g != null && (goldenShown || !film1)
            ? $"Otsu {g.Threshold} · {(g.InkIsDark ? "dark" : "bright")} ink{(goldenShown ? "" : ", the golden's threshold" + (row?.Map != null ? ", aligned" : ""))}"
            : "Otsu, read off this film";
        if (film1 && !goldenShown)
        {
            StageRegionsText.Text = "pieces joined by their gap · not run yet";
            StageGroupsText.Text = "regions alike by their pieces · not run yet";
        }
        else if (g == null || !goldenShown)
        {
            string onlyGolden = g == null ? "" : " · the golden's only: pick film 1";
            StageRegionsText.Text = "pieces joined by their gap" + onlyGolden;
            StageGroupsText.Text = "regions alike by their pieces" + onlyGolden;
        }
        else
        {
            StageRegionsText.Text = model!.Rois.Count == 0 ? "pieces joined by their gap · not run yet"
                : model.RegionSplit is RegionSettings r ? $"{RegionBuilder.ModeText(r)} · {model.Rois.Count} windows"
                : $"{model.Rois.Count} windows";
            StageGroupsText.Text = model.Groups.Count == 0 || model.Grouping is not GroupSettings gs
                ? "regions alike by their pieces · not run yet"
                : $"{model.Groups.Count} groups · {RegionBuilder.ModelName(gs.Model)}, {RegionBuilder.MethodText(gs)}";
        }
        StageAlignText.Text = row == null ? ""
            : row.Transform() is Transform2D map
                ? $"moved {map.Tx:0.0}, {map.Ty:0.0} px · turned {map.RotationDeg:0.00}° · score {row.AlignScore:0.00}"
                : row.State == FilmState.Failed ? "left out: " + row.Note : "not aligned yet: Teach aligns it to the golden";
        StageMaskText.Text = g == null ? "Teach to learn it from the films"
            : $"{g.TaughtCount} film{(g.TaughtCount == 1 ? "" : "s")} · white always, orange some, black never"
              + (LearnedIsStale(model!, g) ? " · out of date: Teach" : "");
    }

    // ------------------------------------------------------------------ where the maps are cut

    /// <summary>The model's levels in their boxes (the defaults with no model), unless one is being typed in.</summary>
    private void ShowLevels(PrintModel? model)
    {
        if (_relevel.IsEnabled) return;                                    // a typed value waits to be applied
        _fillingLevels = true;
        void Fill(TextBox box, string text) { if (!box.IsKeyboardFocused && box.Text != text) box.Text = text; }
        Fill(InkEverBox, (model?.InkEverLevel ?? GoldenTemplate.DefaultEverLevel).ToString(CultureInfo.InvariantCulture));
        Fill(AlwaysLackBox, (model?.InkAlwaysLack ?? GoldenTemplate.DefaultAlwaysLack).ToString(CultureInfo.InvariantCulture));
        Fill(ThinCoreBox, (model?.ThinCorePx ?? GoldenTemplate.DefaultThinCore).ToString("0.#", CultureInfo.InvariantCulture));
        _fillingLevels = false;
    }

    private void Level_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_fillingLevels) return;
        _relevel.Stop();
        _relevel.Start();
    }

    /// <summary>
    /// The levels typed, kept in the model (Save writes them) and the maps cut again from the learned mask. Nothing is
    /// taught again: InkProb stays, only InkEver, InkAlways and InkThin move. Between two films of the Test page.
    /// </summary>
    private async Task ApplyLevelsAsync()
    {
        PrintModel? model = AppState.Current.Model;
        if (model == null) { Status("No model: the levels are a model's"); ShowLevels(null); return; }
        static bool Read(TextBox box, double min, double max, out double value) =>
            double.TryParse(box.Text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && value >= min && value <= max;
        if (!Read(InkEverBox, 1, 255, out double ever)) { Status("InkEver ≥ is 1 to 255"); return; }
        if (!Read(AlwaysLackBox, 0, 254, out double lack)) { Status("InkAlways lack ≤ is 0 to 254"); return; }
        if (!Read(ThinCoreBox, 0, 10, out double thin)) { Status("Thin stroke ≤ is 0 to 10 px"); return; }
        if (lack > 255 - ever) { Status($"InkAlways lack ≤ can be at most {255 - (int)ever} (255 - InkEver ≥)"); return; }
        if ((int)ever == model.InkEverLevel && (int)lack == model.InkAlwaysLack && Math.Abs(thin - model.ThinCorePx) < 1e-9) return;

        while (AppState.Current.Inspecting) await Task.Delay(50);           // the Test page's worker reads the maps
        model.InkEverLevel = (int)ever;
        model.InkAlwaysLack = (int)lack;
        model.ThinCorePx = thin;
        model.Golden?.SetLevels(model.InkEverLevel, model.InkAlwaysLack, model.ThinCorePx);
        _dirty = true;
        Status($"Maps cut at InkEver ≥ {model.InkEverLevel}, InkAlways lack ≤ {model.InkAlwaysLack} (InkProb ≥ {255 - model.InkAlwaysLack}), "
               + $"thin ≤ {model.ThinCorePx:0.#} px; Save keeps them");
        Refresh();
    }

    // ------------------------------------------------------------------ the regions table

    /// <summary>The rows shown, and the region list they were made from (a new list or another count: new rows).</summary>
    private List<RegionRow> _regionRows = new();
    private List<PrintRoi>? _regionRowsOf;
    private int _regionRowsCount;

    /// <summary>The golden's regions with their groups, on steps 2 and 3; the picked one selected.</summary>
    private void ShowRegions(PrintModel? model)
    {
        // on film 1 the tables are there before its regions run: + needs its table
        bool open = model != null && _stage is 2 or 3 && model.Films.Count > 0 && ShowsGolden(model);
        bool opening = open && RegionsBox.Visibility != Visibility.Visible;
        RegionsBox.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        if (!open) return;
        bool regionsNow = _stage == 2, groupsNow = _stage == 3;
        // the two tables share one cell; the one not shown is hidden, not collapsed, so it keeps its laid out columns
        if (opening || regionsNow && RegionPane.Visibility != Visibility.Visible) RelayColumns(RegionGrid);
        if (opening || groupsNow && GroupPane.Visibility != Visibility.Visible) RelayColumns(GroupGrid);
        RegionPane.Visibility = regionsNow ? Visibility.Visible : Visibility.Hidden;
        GroupPane.Visibility = groupsNow ? Visibility.Visible : Visibility.Hidden;
        if (_stage == 3) { ShowGroups(model!); return; }

        _syncing = true;
        try
        {
            if (!ReferenceEquals(_regionRowsOf, model!.Rois) || _regionRowsCount != model.Rois.Count)
            {
                // by group (drawn by hand last), then by name as Explorer orders it
                _regionRows = model.Rois.OrderBy(r => r.Group > 0 ? r.Group : int.MaxValue)
                                        .ThenBy(r => r.Name, Comparer<string>.Create(StrCmpLogicalW))
                                        .Select(r => new RegionRow(r, model.GroupOf(r)?.Name)).ToList();
                if (_draft != null) _regionRows.Add(new RegionRow(_draft, model.GroupOf(_draft)?.Name) { Size = "drag a box" });
                _regionRowsOf = model.Rois;
                _regionRowsCount = model.Rois.Count;
                RegionGroupColumn.ItemsSource = model.Groups.Select(g => g.Name).Append(HandGroup).ToList();
                RegionGrid.ItemsSource = _regionRows;
            }
            RegionsBox.Header = $"Regions · {_regionRows.Count}";
            RegionRow? row = _regionRows.FirstOrDefault(r => ReferenceEquals(r.Roi, _picked ?? _draft));
            RegionGrid.SelectedItem = row;
            if (row != null)
                Dispatcher.BeginInvoke(() => { if (ReferenceEquals(RegionGrid.SelectedItem, row)) RegionGrid.ScrollIntoView(row); },
                                       DispatcherPriority.Loaded);
        }
        finally
        {
            _syncing = false;
        }
    }

    /// <summary>Step 3: the groups, the picked region's selected; their names made again each time (they are few).</summary>
    private void ShowGroups(PrintModel model)
    {
        _syncing = true;
        try
        {
            var rows = model.Groups.Select(gr => new GroupRow(gr, model.Rois.Count(r => r.Group == gr.Number))).ToList();
            if (GroupGrid.ItemsSource is not List<GroupRow> shown || shown.Count != rows.Count
                || !shown.Zip(rows).All(p => ReferenceEquals(p.First.Group, p.Second.Group) && p.First.Name == p.Second.Name
                                             && p.First.Windows == p.Second.Windows && p.First.Preset == p.Second.Preset
                                             && p.First.Tolerance == p.Second.Tolerance && p.First.MinDefect == p.Second.MinDefect))
                GroupGrid.ItemsSource = rows;
            else rows = shown;
            RegionsBox.Header = $"Groups · {rows.Count}";
            GroupRow? row = rows.FirstOrDefault(r => _picked != null && r.Group.Number == _picked.Group);
            GroupGrid.SelectedItem = row;
            if (row != null)
                Dispatcher.BeginInvoke(() => { if (ReferenceEquals(GroupGrid.SelectedItem, row)) GroupGrid.ScrollIntoView(row); },
                                       DispatcherPriority.Loaded);
        }
        finally
        {
            _syncing = false;
        }
    }

    private void GroupGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing) return;
        // several picked (Ctrl / Shift): they stay picked in the table, for the bin or a right click
        if (GroupGrid.SelectedItems.Count > 1) { Status($"{GroupGrid.SelectedItems.Count} groups picked: the bin or a right click deletes them"); return; }
        if (GroupGrid.SelectedItem is not GroupRow row) return;
        PrintModel? model = AppState.Current.Model;
        if (_picked != null && _picked.Group == row.Group.Number) return;
        // on step 3 a pick is the whole group: its first region stands for it
        PrintRoi? first = model?.Rois.FirstOrDefault(r => r.Group == row.Group.Number);
        if (first != null) Pick(first);
    }

    /// <summary>A group name typed into the table: kept when it is not empty and no other group has it.</summary>
    private void GroupGrid_CellEditEnding(object? sender, DataGridCellEditEndingEventArgs e)
    {
        if (e.EditAction != DataGridEditAction.Commit || e.Row.Item is not GroupRow row) return;
        if (e.EditingElement is ComboBox { SelectedItem: RoiKind kind })
        {
            // a preset picked in the table: what the Preset box of the top bar does, for this group
            if (kind == row.Group.Preset || AppState.Current.Model is not PrintModel model) return;
            model.SetGroupPreset(row.Group, kind);
            _dirty = true;
            Status($"{row.Group.Name} is now {kind}: {row.Windows} region windows take its limits");
            Dispatcher.BeginInvoke(ShowModel, DispatcherPriority.Background);
            return;
        }
        if (e.EditingElement is not TextBox box) return;
        if (GroupLimitOf(e.Column) is GroupLimit limit)
        {
            SetGroupLimit(row, box, limit);
            return;
        }
        string? bad = GroupNameProblem(AppState.Current.Model, row.Group, box.Text.Trim());
        if (bad != null)
        {
            box.Text = row.Group.Name;
            Status($"Not renamed: {bad}");
            return;
        }
        string name = box.Text.Trim();
        if (name == row.Group.Name) return;
        string was = row.Group.Name;
        row.Group.Name = name;
        _dirty = true;
        _regionRowsOf = null;                                                // the regions table shows the new name too
        Status($"Group {row.Group.Id}: preset {was} is now {name}");
        Dispatcher.BeginInvoke(ShowModel, DispatcherPriority.Background);
    }

    /// <summary>One limit the groups table edits: how it reads and writes a RoiLimits, what it accepts and how it is
    /// told. `Problem` says what is wrong with a value for these limits, null when it is fine.</summary>
    private sealed record GroupLimit(string What, string Format, string Unit, Func<RoiLimits, double> Get,
        Action<RoiLimits, double> Set, Func<double, RoiLimits, string?> Problem);

    private static readonly GroupLimit ToleranceLimit = new("tolerance", "0.#", " px", l => l.TolerancePx, (l, v) => l.TolerancePx = v,
        (v, _) => v is >= 0.5 and <= 10 ? null : "the tolerance is 0.5 to 10 px");
    private static readonly GroupLimit MinDefectLimit = new("smallest defect", "0", " px", l => l.MinDefectAreaPx, (l, v) => l.MinDefectAreaPx = (int)v,
        (v, _) => v is >= 1 and <= 100000 && v == Math.Floor(v) ? null : "the smallest defect is a whole number of px, 1 or more");
    private static readonly GroupLimit MinThicknessLimit = new("thinnest defect", "0", " px", l => l.MinDefectThicknessPx,
        (l, v) => l.MinDefectThicknessPx = (int)v,
        (v, _) => v is >= 0 and <= 50 && v == Math.Floor(v) ? null : "the thinnest defect is a whole number of px, 0 to 50");
    private static readonly GroupLimit MatchMinLimit = new("match min", "0.00", "", l => l.MatchScoreMin, (l, v) => l.MatchScoreMin = v,
        (v, _) => v is >= -1 and <= 1 ? null : "the match score is -1 to 1");
    private static readonly GroupLimit InkMinLimit = new("ink min", "0.00", "", l => l.InkRatioMin, (l, v) => l.InkRatioMin = v,
        (v, l) => v < 0 || v > 10 ? "the ink ratio is 0 to 10" : v > l.InkRatioMax ? "ink min is above ink max" : null);
    private static readonly GroupLimit InkMaxLimit = new("ink max", "0.00", "", l => l.InkRatioMax, (l, v) => l.InkRatioMax = v,
        (v, l) => v < 0 || v > 10 ? "the ink ratio is 0 to 10" : v < l.InkRatioMin ? "ink max is below ink min" : null);

    private GroupLimit? GroupLimitOf(DataGridColumn column) =>
        ReferenceEquals(column, ToleranceColumn) ? ToleranceLimit
        : ReferenceEquals(column, MinDefectColumn) ? MinDefectLimit
        : ReferenceEquals(column, MinThicknessColumn) ? MinThicknessLimit
        : ReferenceEquals(column, MatchMinColumn) ? MatchMinLimit
        : ReferenceEquals(column, InkMinColumn) ? InkMinLimit
        : ReferenceEquals(column, InkMaxColumn) ? InkMaxLimit
        : null;

    /// <summary>
    /// A limit typed into the groups table (tolerance, smallest or thinnest defect, match min, ink ratio range):
    /// given to the group and every region of it. The preset stays as it was; picking a preset again starts from its
    /// numbers.
    /// </summary>
    private void SetGroupLimit(GroupRow row, TextBox box, GroupLimit limit)
    {
        RoiLimits limits = row.Group.Limits;
        string text = box.Text.Trim().Replace(',', '.');
        string? bad = double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)
            ? limit.Problem(v, limits) : $"the {limit.What} is a number";
        if (bad != null)
        {
            box.Text = limit.Get(limits).ToString(limit.Format, CultureInfo.InvariantCulture);
            Status($"Not changed: {bad}");
            return;
        }
        limit.Set(limits, v);
        if (AppState.Current.Model is PrintModel model)
            foreach (PrintRoi roi in model.Rois.Where(r => r.Group == row.Group.Number))
                limit.Set(roi.Limits, v);
        _dirty = true;
        Status($"{row.Group.Name}: {limit.What} {v.ToString(limit.Format, CultureInfo.InvariantCulture)}{limit.Unit}"
               + $" for its {row.Windows} region windows");
        Dispatcher.BeginInvoke(ShowModel, DispatcherPriority.Background);
    }

    private static string? GroupNameProblem(PrintModel? model, RoiGroup group, string name) =>
        name.Length == 0 ? "a group's preset needs a name"
        : model != null && model.Groups.Any(g => !ReferenceEquals(g, group) && string.Equals(g.Name, name, StringComparison.OrdinalIgnoreCase))
            ? $"preset {name} is taken by another group" : null;

    /// <summary>What a rename in the groups table does (automation). False when there is no such group.</summary>
    internal bool RenameGroup(string name, string newName)
    {
        PrintModel? model = AppState.Current.Model;
        RoiGroup? group = model?.Groups.FirstOrDefault(g => string.Equals(g.Name, name, StringComparison.OrdinalIgnoreCase)
                                                           || string.Equals(g.Id, name, StringComparison.OrdinalIgnoreCase));
        if (model == null || group == null) return false;
        newName = newName.Trim();
        if (GroupNameProblem(model, group, newName) is string bad) throw new ArgumentException(bad);
        group.Name = newName;
        _dirty = true;
        _regionRowsOf = null;
        Refresh();
        Status($"Group {group.Id}: preset {newName}");
        return true;
    }

    /// <summary>The columns of a table laid out again once it shows: widths measured while it was hidden are squeezed.</summary>
    private void RelayColumns(DataGrid grid) => Dispatcher.BeginInvoke(() =>
    {
        grid.UpdateLayout();                                                 // its width known first
        foreach (DataGridColumn column in grid.Columns)
        {
            DataGridLength width = column.Width;
            column.Width = 0;
            column.Width = width;
        }
    }, DispatcherPriority.ContextIdle);

    private void RegionGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing) return;
        // several picked (Ctrl / Shift): they stay picked in the table, for a right click's Delete
        if (RegionGrid.SelectedItems.Count > 1) { Status($"{RegionGrid.SelectedItems.Count} regions picked: right click or Delete deletes them"); return; }
        if (RegionGrid.SelectedItem is not RegionRow row || ReferenceEquals(row.Roi, _picked) || ReferenceEquals(row.Roi, _draft)) return;
        Pick(row.Roi);
    }

    /// <summary>The regions picked in the table (the draft row not one of them).</summary>
    private List<PrintRoi> PickedRegions() =>
        RegionGrid.SelectedItems.OfType<RegionRow>().Select(r => r.Roi).Where(r => !ReferenceEquals(r, _draft)).ToList();

    private void RegionGrid_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        int n = PickedRegions().Count;
        if (n == 0) { e.Handled = true; return; }                         // nothing under it to delete
        DeleteRegionsItem.Header = n == 1 ? $"Delete {PickedRegions()[0].Name}" : $"Delete {n} regions";
    }

    private void DeleteRegionsItem_Click(object sender, RoutedEventArgs e) => DeletePicked();

    /// <summary>The group of a region drawn by hand and given to none.</summary>
    /// <summary>No group: the blank entry of the group boxes.</summary>
    private const string HandGroup = "";

    /// <summary>A name typed into the table: kept when it is not empty and no other region has it. A group picked: the region moves to it.</summary>
    private void RegionGrid_CellEditEnding(object? sender, DataGridCellEditEndingEventArgs e)
    {
        if (e.EditAction != DataGridEditAction.Commit || e.Row.Item is not RegionRow row) return;
        if (e.EditingElement is ComboBox { SelectedItem: string groupName })
        {
            MoveToGroup(row.Roi, groupName);
            return;
        }
        if (e.EditingElement is not TextBox box) return;
        PrintModel? model = AppState.Current.Model;
        string name = box.Text.Trim();
        string? bad = name.Length == 0 ? "a region needs a name"
                    : model != null && model.Rois.Any(r => !ReferenceEquals(r, row.Roi) && string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase))
                        ? $"{name} is taken by another region" : null;
        if (bad != null)
        {
            box.Text = row.Roi.Name;                                         // back to what it was
            Status($"Not renamed: {bad}");
            return;
        }
        if (name == row.Roi.Name) return;

        string was = row.Roi.Name;
        row.Roi.Name = name;
        box.Text = name;
        _dirty = true;
        Status($"Region {was} is now {name}");
        Dispatcher.BeginInvoke(ShowModel, DispatcherPriority.Background);     // the picked bar and the header, after the edit ends
    }

    /// <summary>
    /// A region into another group, picked in the regions table: it takes the group's colour, preset and limits. The blank
    /// takes it out of every group, keeping the limits it has.
    /// </summary>
    internal bool MoveToGroup(PrintRoi roi, string groupName)
    {
        PrintModel? model = AppState.Current.Model;
        if (model == null) return false;
        RoiGroup? group = model.Groups.FirstOrDefault(g => g.Name == groupName);
        if (group == null && groupName != HandGroup) return false;
        int to = group?.Number ?? 0;
        if (roi.Group == to) return true;
        string was = model.GroupOf(roi)?.Name ?? HandGroup;
        roi.Group = to;
        if (group != null)
        {
            roi.Kind = group.Preset;
            roi.Limits = group.Limits.Clone();
        }
        _dirty = true;
        _regionRowsOf = null;                                                // rows made again: the colour too
        Status($"Region {roi.Name}: {(was.Length > 0 ? was : "no group")} -> {(groupName.Length > 0 ? groupName : "no group")}" + (group != null ? $", {group.Preset} limits" : ""));
        Dispatcher.BeginInvoke(Refresh, DispatcherPriority.Background);     // the picture in its new colour, after the edit ends
        return true;
    }

    /// <summary>What a rename in the regions table does (automation). False when there is no such region.</summary>
    internal bool RenameRegion(string name, string newName)
    {
        PrintModel? model = AppState.Current.Model;
        PrintRoi? roi = model?.Rois.FirstOrDefault(r => string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase));
        if (model == null || roi == null) return false;
        newName = newName.Trim();
        if (newName.Length == 0 || model.Rois.Any(r => !ReferenceEquals(r, roi) && string.Equals(r.Name, newName, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException($"{newName} is empty or taken by another region");
        roi.Name = newName;
        _dirty = true;
        _regionRowsOf = null;                                                // rows made again with the new name
        Refresh();
        Status($"Region {name} is now {newName}");
        return true;
    }

    private void Status(string text) => StatusText.Text = text;
}
