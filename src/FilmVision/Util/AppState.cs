using System;
using System.Threading.Tasks;
using FilmVision.Core;
using FilmVision.Devices;
using FilmVision.Inspection;
using FilmVision.Models;
using OpenCvSharp;

namespace FilmVision.Util;

/// <summary>
/// What the pages share: the model that is open, and the film the Test page last judged, which the Model page
/// picks up so a reject can be looked at region by region without going back to the camera.
/// </summary>
public sealed class AppState
{
    public static AppState Current { get; } = new();

    private PrintModel? _model;

    /// <summary>The model every page works on. Setting it hands over the old one's pictures.</summary>
    public PrintModel? Model
    {
        get => _model;
        set
        {
            if (ReferenceEquals(_model, value)) return;
            PrintModel? old = _model;
            _model = value;
            old?.Golden?.Dispose();
            ModelChanged?.Invoke();
        }
    }

    public event Action? ModelChanged;

    /// <summary>True while a worker thread is inspecting with the open model; the model must not be replaced then.</summary>
    public volatile bool Inspecting;

    /// <summary>Raised by the Model page after Save, so the Test page can judge the kept film again.</summary>
    public event Action? ModelSaved;

    public void RaiseModelSaved() => ModelSaved?.Invoke();

    // ------------------------------------------------------------------ the film the Test page judged

    private Mat? _inspectedFrame;

    /// <summary>What the Test page found on it. Owned here.</summary>
    public InspectionResult? InspectedResult { get; private set; }

    /// <summary>Goes up every time a new film is handed over, so a page can tell it has not seen this one.</summary>
    public int InspectedStamp { get; private set; }

    /// <summary>
    /// Takes ownership of the film the Test page judged - no copy is made, so only one full frame is ever
    /// alive - together with what was found on it.
    /// </summary>
    public void KeepInspected(Mat? frameGray, InspectionResult? result)
    {
        _inspectedFrame?.Dispose();
        InspectedResult?.Dispose();
        _inspectedFrame = frameGray;
        InspectedResult = result;
        InspectedStamp++;
    }

    /// <summary>A copy of that film for a page that wants to keep it; null when nothing has been judged.</summary>
    public Mat? InspectedFrameCopy() => _inspectedFrame == null || _inspectedFrame.Empty() ? null : _inspectedFrame.Clone();

    public bool HasInspectedFrame => _inspectedFrame is { IsDisposed: false } && !_inspectedFrame.Empty();

    // ------------------------------------------------------------------ startup

    /// <summary>Opens the model that was open when the program was last closed, off the UI thread.</summary>
    public void LoadLastModelAsync()
    {
        string name = AppSettings.Current.Vision.LastModelName;
        if (string.IsNullOrWhiteSpace(name)) return;

        Task.Run(() =>
        {
            try
            {
                PrintModel? model = PrintModelStore.Load(name);
                if (model != null) Model = model;
            }
            catch (Exception ex)
            {
                AppLog.Error("MODEL", "The last model could not be opened: " + name, ex);
            }
        });
    }

    // ------------------------------------------------------------------ frames

    /// <summary>
    /// The last frame of the camera as grey, which is what the print inspection works on. The caller owns it.
    /// </summary>
    public static Mat? CaptureGray(out string error) => CaptureGray(out error, out _);

    /// <summary>The last frame as grey with the camera's number for it, so the same frame is not taken twice.</summary>
    public static Mat? CaptureGray(out string error, out ulong frameNumber)
    {
        Mat? bgr = LineScanCamera.Instance.GetLastFrameBgr(out frameNumber, out error);
        if (bgr == null) return null;

        if (bgr.Channels() == 1) return bgr;

        Mat gray = new Mat();
        Cv2.CvtColor(bgr, gray, ColorConversionCodes.BGR2GRAY);
        bgr.Dispose();
        return gray;
    }

    /// <summary>A picture from disk as grey, for teaching from a file.</summary>
    public static Mat? LoadGray(string path)
    {
        try
        {
            Mat m = Cv2.ImRead(path, ImreadModes.Grayscale);
            return m.Empty() ? null : m;
        }
        catch
        {
            return null;
        }
    }
}
