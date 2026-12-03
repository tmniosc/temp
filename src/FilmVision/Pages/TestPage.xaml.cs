using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using FilmVision.Core;
using FilmVision.Devices;
using FilmVision.Inspection;
using FilmVision.Models;
using FilmVision.Util;
using OpenCvSharp;

namespace FilmVision.Pages;

/// <summary>
/// Production screen: every film the camera takes is judged against the model's golden and the verdict stays
/// on the screen until the next film starts. The picture is the film ALIGNED to the golden, so a region sits
/// in the same place on every film and the operator can learn where to look.
/// </summary>
public partial class TestPage : UserControl
{
    private readonly LineScanCamera _cam = LineScanCamera.Instance;
    private readonly DispatcherTimer _poll = new() { Interval = TimeSpan.FromMilliseconds(400) };

    /// <summary>The result on the screen. Owned by <see cref="AppState"/>, never disposed here.</summary>
    private InspectionResult? _result;

    private double _scale = 1;
    private bool _busy;
    private bool _showingResult;
    private bool _showRegions = true;      // the Regions toggle over the picture (inside the viewer, so it has no x:Name)
    private bool _syncing;
    private string? _pickedRoiId;
    private int _total, _passed, _failed;

    public TestPage()
    {
        InitializeComponent();

        _cam.FrameReady += OnFrameReady;
        AppState.Current.ModelChanged += () => Dispatcher.BeginInvoke(ShowModel);
        AppState.Current.ModelSaved += () => Dispatcher.BeginInvoke(() => { ShowModel(); _ = JudgeAgainAsync(); });

        _poll.Tick += (_, _) => ShowPhase();
        _poll.Start();

        Loaded += (_, _) => ShowModel();
        IsVisibleChanged += (_, _) => { if (IsVisible) ShowModel(); };      // the Model page may have saved a new one
    }

    // ------------------------------------------------------------------ the model

    private void ShowModel()
    {
        PrintModel? model = AppState.Current.Model;
        ModelText.Text = model == null
            ? "No model"
            : model.Golden is { Ready: true } g
                ? $"{g.Width} x {g.Height} px     {g.TaughtCount} film{(g.TaughtCount == 1 ? "" : "s")}     {model.Rois.Count} regions"
                : "No golden picture yet";
        FillModelCombo();
    }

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

        if (_busy)
        {
            Status("A film is being inspected; try again in a moment");
            FillModelCombo();           // the selection goes back to the model that stays open
            return;
        }

        PrintModel? model = PrintModelStore.Load(name);
        if (model == null)
        {
            Status($"Model '{name}' could not be opened");
            FillModelCombo();
            return;
        }

        AppState.Current.Model = model;
        AppSettings.Current.Vision.LastModelName = model.Name;
        AppSettings.Save();
        ShowModel();
        Status($"Model '{model.Name}' opened");
    }

    // ------------------------------------------------------------------ frames

    private void OnFrameReady(FrameInfo frame)
    {
        // Live view and Free Run throw frames at the PC one after another and none of them is a product; judging
        // those would keep the inspection busy (and the counters counting) for nothing while the operator is
        // setting the camera up. Only a frame the camera made for a product (sensor or Capture) is judged; the
        // Inspect button still judges the last frame by hand.
        if (ConveyorIo.LiveViewActive || !_cam.ProductMode) return;
        Dispatcher.BeginInvoke(() => _ = InspectAsync());
    }

    private void Inspect_Click(object sender, RoutedEventArgs e) => _ = InspectAsync();

    private async Task InspectAsync()
    {
        if (_busy) return;

        PrintModel? model = AppState.Current.Model;
        if (model is not { Ready: true })
        {
            Status("Open a model with a golden picture before inspecting");
            return;
        }

        Mat? film = AppState.CaptureGray(out string error);
        if (film == null)
        {
            Status(error.Length > 0 ? error : "No frame to inspect");
            return;
        }

        _busy = true;
        AppState.Current.Inspecting = true;
        SetVerdict("TESTING", (Brush)FindResource("AmberBrush"));

        InspectionResult result;
        try
        {
            result = await Task.Run(() => PrintInspector.Inspect(film, model));
        }
        catch (Exception ex)
        {
            AppLog.Error("VISION", "The inspection failed", ex);
            film.Dispose();
            _busy = false;
            AppState.Current.Inspecting = false;
            Status("The inspection failed: " + ex.Message);
            return;
        }
        finally
        {
            AppState.Current.Inspecting = false;
        }

        // The state takes both over, and disposes whatever was kept before.
        AppState.Current.KeepInspected(film, result);
        _result = result;
        _pickedRoiId = null;

        Record(result, model);
        Show(result);
        _busy = false;
    }

    /// <summary>The model changed: the film on the screen is judged again, but not counted again.</summary>
    private async Task JudgeAgainAsync()
    {
        PrintModel? model = AppState.Current.Model;
        if (_busy || model is not { Ready: true } || !AppState.Current.HasInspectedFrame) return;

        Mat? film = AppState.Current.InspectedFrameCopy();
        if (film == null) return;

        _busy = true;
        AppState.Current.Inspecting = true;
        InspectionResult result;
        try { result = await Task.Run(() => PrintInspector.Inspect(film, model)); }
        finally { AppState.Current.Inspecting = false; }
        AppState.Current.KeepInspected(film, result);
        _result = result;
        _pickedRoiId = null;
        Show(result);
        _busy = false;
    }

    private void Record(InspectionResult result, PrintModel model)
    {
        _total++;
        if (result.Pass) _passed++; else _failed++;

        TotalText.Text = _total.ToString();
        PassText.Text = _passed.ToString();
        FailText.Text = _failed.ToString();
        YieldText.Text = _total == 0 ? "-" : (100.0 * _passed / _total).ToString("0.0");

        if (AppSettings.Current.Vision.AppendCsvLog)
            PrintModelStore.AppendResultLog(result, model.Name, _cam.SerialNumber);

        AppLog.Info("VISION", result.Summary + (result.Reason.Length > 0 ? " | " + result.Reason : ""));
    }

    // ------------------------------------------------------------------ the picture

    private void Show(InspectionResult result)
    {
        _showingResult = true;

        PrintModel? model = AppState.Current.Model;
        _scale = model?.Golden is { Ready: true } g ? Math.Min(1.0, 2200.0 / Math.Max(1, g.Width)) : 1.0;

        if (result.Aligned != null && !result.Aligned.Empty())
        {
            using Mat picture = DefectOverlay.Render(result.Aligned, result, _scale,
                                                     _showRegions, _pickedRoiId,
                                                     model?.RegionMap, model?.Rois);
            Viewer.Source = ImageTools.ToBitmapSource(picture);
            Viewer.SourceScale = _scale > 0 ? 1.0 / _scale : 1.0;
        }

        SetVerdict(result.Located ? (result.Pass ? "PASS" : "FAIL") : "FILM NOT FOUND",
                   (Brush)FindResource(result.Pass && result.Located ? "GreenBrush" : "RedBrush"));

        VerdictBack.ToolTip = string.IsNullOrEmpty(result.Reason)
            ? null
            : new TextBlock { Text = result.Reason, TextWrapping = TextWrapping.Wrap, MaxWidth = 460 };

        // One list for everything that failed: a region that failed as a whole (no match, faded print) has
        // no blob to point at and gets a row of its own, ahead of the blobs, which come biggest first.
        List<DefectItem> rows = result.Rois
            .Where(r => !r.Pass && r.Defects.Count == 0)
            .Select(r => new DefectItem(r))
            .ToList();
        rows.AddRange(result.Rois
            .SelectMany(r => r.Defects.Select(d => new DefectItem(d, r)))
            .OrderByDescending(d => d.AreaPx));
        DefectGrid.ItemsSource = rows;
        DefectCard.Header = rows.Count == 0 ? "Defects" : $"Defects  ({rows.Count})";

        Status(result.Summary);
    }

    private void ShowRegions_Click(object sender, RoutedEventArgs e)
    {
        _showRegions = (sender as System.Windows.Controls.Primitives.ToggleButton)?.IsChecked == true;
        if (_result != null) Show(_result);
    }

    private void SetVerdict(string text, Brush back)
    {
        VerdictText.Text = text;
        VerdictBack.Background = back;
    }

    /// <summary>While no film is being judged, the big word follows the capture sequence.</summary>
    private void ShowPhase()
    {
        if (_busy || _showingResult) return;

        CaptureSnapshot snapshot = CaptureMonitor.Instance.Snapshot();
        string word = snapshot.Phase switch
        {
            CapturePhase.Delay => "FILM COMING",
            CapturePhase.Capturing => "SCANNING",
            CapturePhase.Transfer => "SCANNING",
            CapturePhase.Aborted => "STOPPED",
            CapturePhase.FreeRun => "FREE RUN",
            _ => "WAITING FOR FILM"
        };
        SetVerdict(word, (Brush)FindResource("MutedBrush"));
        VerdictBack.ToolTip = null;
    }

    private void Status(string text) => StatusText.Text = text;

    // ------------------------------------------------------------------ operator buttons

    private void Start_Click(object sender, RoutedEventArgs e)
    {
        _showingResult = false;
        string message = CaptureMonitor.Instance.ProductDetected("Start button");
        if (message.Length > 0) Status(message);
    }

    private void Stop_Click(object sender, RoutedEventArgs e)
    {
        CaptureMonitor.Instance.AbortCapture("Stop button");
        _showingResult = false;
    }

    private void ResetCounters_Click(object sender, RoutedEventArgs e)
    {
        _total = _passed = _failed = 0;
        TotalText.Text = PassText.Text = FailText.Text = "0";
        YieldText.Text = "-";
    }

    // ------------------------------------------------------------------ picking

    private void DefectGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DefectGrid.SelectedItem is not DefectItem item || _result == null) return;

        // The row's region is lit up on the picture and the view goes to the spot.
        _pickedRoiId = item.RoiId;
        Show(_result);
        CentreOn(item.CentreX, item.CentreY, item.Zoom);
        Status(item.Detail);
    }

    private void CentreOn(double goldenX, double goldenY, double zoom)
    {
        Viewer.CenterOn(goldenX * _scale, goldenY * _scale, zoom);
    }
}
