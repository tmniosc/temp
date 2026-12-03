using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using FilmVision.Core;
using FilmVision.Inspection;
using FilmVision.Util;
using OpenCvSharp;

namespace FilmVision.Models;

/// <summary>Reads and writes the models and the result log.</summary>
public static class PrintModelStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>The models saved: every folder of Models holding a model.json, and a model saved before 1.3.0 by its old JSON.</summary>
    public static List<string> ListModels()
    {
        List<string> names = new();
        try
        {
            foreach (string folder in Directory.GetDirectories(AppPaths.ModelDirectory))
                if (File.Exists(Path.Combine(folder, "model.json"))) names.Add(Path.GetFileName(folder));
            foreach (string file in Directory.GetFiles(AppPaths.ModelDirectory, "*.filmmodel.json"))
            {
                string name = Path.GetFileName(file);
                name = name.Substring(0, name.Length - ".filmmodel.json".Length);
                if (!names.Contains(name, StringComparer.OrdinalIgnoreCase)) names.Add(name);
            }
        }
        catch (Exception ex)
        {
            AppLog.Error("MODEL", "The model folder could not be read", ex);
        }
        names.Sort(StringComparer.OrdinalIgnoreCase);
        return names;
    }

    /// <summary>A model of that name is saved, in its folder or (before 1.3.0) beside it.</summary>
    public static bool Exists(string name) => File.Exists(AppPaths.ModelFile(name)) || File.Exists(AppPaths.OldModelFile(name));

    /// <summary>The model, all in its own folder: model.json, the golden pictures, the regions, the films.</summary>
    public static void Save(PrintModel model)
    {
        if (string.IsNullOrWhiteSpace(model.Name)) throw new InvalidOperationException("The model has no name");

        model.Saved = DateTime.Now;
        model.GiveRoisTheirOwnSettings();

        if (model.Golden is { Ready: true } golden)
        {
            model.GoldenWidth = golden.Width;
            model.GoldenHeight = golden.Height;
            model.GoldenThreshold = golden.Threshold;
            model.InkIsDark = golden.InkIsDark;
            model.TaughtCount = golden.TaughtCount;
            golden.Save(AppPaths.GoldenImage(model.Name), AppPaths.GoldenInkImage(model.Name));

            // The regions are shapes: the label map is the model's data, the boxes in the JSON only say where to look
            if (model.RegionMap is Mat map && !map.Empty())
                Cv2.ImWrite(AppPaths.RegionMapImage(model.Name), map);

            SaveFilms(model);
        }

        AppPaths.ModelFolder(model.Name);                                    // made when it is not there yet
        File.WriteAllText(AppPaths.ModelFile(model.Name), JsonSerializer.Serialize(model, JsonOptions));
        // a model saved before 1.3.0 had its JSON beside the folder: in the folder now, the old one goes
        string old = AppPaths.OldModelFile(model.Name);
        if (File.Exists(old)) File.Delete(old);
        AppLog.Info("MODEL", $"Model '{model.Name}' saved: {model.Rois.Count} regions, golden {model.GoldenWidth} x {model.GoldenHeight} from {model.TaughtCount} film(s)");
    }

    /// <summary>
    /// The films' pictures not on disk yet are written as they came (films\film_01.png...); a picture in the folder that
    /// no row names any more (a film deleted) is removed.
    /// </summary>
    private static void SaveFilms(PrintModel model)
    {
        model.EnsureFilms();
        foreach (TaughtFilm film in model.Films)
        {
            if (film.Png == null) continue;
            File.WriteAllBytes(AppPaths.FilmImage(model.Name, film.Number), film.Png);
            film.Png = null;                                                // on disk now: read again when it is looked at
        }

        HashSet<string> named = model.Films.Where(f => f.Kept)
                                           .Select(f => Path.GetFileName(AppPaths.FilmImage(model.Name, f.Number)))
                                           .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (string file in Directory.GetFiles(AppPaths.FilmFolder(model.Name), "film_*.png"))
            if (!named.Contains(Path.GetFileName(file))) File.Delete(file);
    }

    /// <summary>
    /// A film's picture as it was added (not aligned): from memory until the model is saved, then from its file; the
    /// golden's film of a model saved before the films were kept is the golden picture. Null when it was not kept or
    /// its file is gone. The caller owns it.
    /// </summary>
    public static Mat? LoadFilm(PrintModel model, TaughtFilm film)
    {
        if (!film.Kept) return null;
        if (film.Png != null) return Cv2.ImDecode(film.Png, ImreadModes.Grayscale);

        if (!string.IsNullOrWhiteSpace(model.Name))
        {
            string path = AppPaths.FilmImage(model.Name, film.Number);
            if (File.Exists(path))
            {
                Mat picture = Cv2.ImRead(path, ImreadModes.Grayscale);
                if (!picture.Empty()) return picture;
                picture.Dispose();
            }
        }
        return film.Id == model.GoldenFilm && model.Golden is { Ready: true } g ? g.Gray.Clone() : null;
    }

    /// <summary>
    /// The bytes of a saved film's picture brought back into memory, before its row is renumbered (its file is named
    /// by its number). Nothing for a film still in memory or not on disk.
    /// </summary>
    public static void HoldFilm(PrintModel model, TaughtFilm film)
    {
        if (film.Png != null || !film.Kept || string.IsNullOrWhiteSpace(model.Name)) return;
        string path = AppPaths.FilmImage(model.Name, film.Number);
        if (File.Exists(path)) film.Png = File.ReadAllBytes(path);
        else if (film.Id == model.GoldenFilm && model.Golden is { Ready: true } g)
        {
            Cv2.ImEncode(".png", g.Gray, out byte[] png, new ImageEncodingParam(ImwriteFlags.PngCompression, 1));
            film.Png = png;
        }
    }

    /// <summary>A model by its name: its folder's model.json, or the JSON beside the folder of a model saved before 1.3.0.</summary>
    public static PrintModel? Load(string name) =>
        LoadFile(File.Exists(AppPaths.ModelFile(name)) ? AppPaths.ModelFile(name) : AppPaths.OldModelFile(name), name);

    public static PrintModel? LoadFile(string path, string? nameOverride = null)
    {
        try
        {
            if (!File.Exists(path)) return null;

            string json = File.ReadAllText(path);
            PrintModel? model = JsonSerializer.Deserialize<PrintModel>(json, JsonOptions);
            if (model == null) return null;
            if (!json.Contains("\"" + nameof(PrintModel.InkAlwaysLack) + "\"", StringComparison.OrdinalIgnoreCase))
                model.InkAlwaysLack = GoldenTemplate.LegacyAlwaysLack;          // saved before the lack: cut where it was, 250

            if (!string.IsNullOrWhiteSpace(nameOverride)) model.Name = nameOverride!;
            if (string.IsNullOrWhiteSpace(model.Name))
            {
                string file = Path.GetFileName(path);
                model.Name = file.Equals("model.json", StringComparison.OrdinalIgnoreCase)
                    ? Path.GetFileName(Path.GetDirectoryName(Path.GetFullPath(path)) ?? "model")       // named by its folder
                    : file.EndsWith(".filmmodel.json", StringComparison.OrdinalIgnoreCase)
                        ? file.Substring(0, file.Length - ".filmmodel.json".Length)
                        : Path.GetFileNameWithoutExtension(path);
            }

            model.GiveRoisTheirOwnSettings();
            model.EnsureFilms();
            model.Golden = GoldenTemplate.Load(AppPaths.GoldenImage(model.Name), AppPaths.GoldenInkImage(model.Name),
                                               model.GoldenThreshold, model.InkIsDark, model.TaughtCount,
                                               model.InkEverLevel, model.InkAlwaysLack, model.ThinCorePx);

            if (model.Golden == null)
                AppLog.Warn("MODEL", $"Model '{model.Name}' has no golden picture beside it ({AppPaths.GoldenImage(model.Name)})");

            // The shapes of the regions. A model saved before they existed, or without the file, falls back to
            // its boxes the first time it is inspected (EnsureRegionMap).
            string mapPath = AppPaths.RegionMapImage(model.Name);
            if (File.Exists(mapPath))
            {
                Mat map = Cv2.ImRead(mapPath, ImreadModes.AnyDepth | ImreadModes.Grayscale);
                if (!map.Empty() && map.Type() == MatType.CV_16UC1 && model.Golden != null && map.Size() == model.Golden.Gray.Size())
                    model.RegionMap = map;
                else
                {
                    map.Dispose();
                    AppLog.Warn("MODEL", $"Model '{model.Name}': regions.png does not fit the golden and is ignored");
                }
            }

            AppLog.Info("MODEL", $"Model '{model.Name}' loaded: {model.Rois.Count} regions, golden {(model.Golden?.Ready == true ? model.GoldenWidth + " x " + model.GoldenHeight : "missing")}");
            return model;
        }
        catch (Exception ex)
        {
            AppLog.Error("MODEL", "The model could not be read: " + path, ex);
            return null;
        }
    }

    // ------------------------------------------------------------------ result log

    /// <summary>One row per inspected film in Results\yyyyMMdd\inspection_log.csv.</summary>
    public static void AppendResultLog(InspectionResult result, string modelName, string serial)
    {
        try
        {
            string path = AppPaths.ResultCsvForToday();
            bool isNew = !File.Exists(path);

            StringBuilder row = new();
            if (isNew)
            {
                row.AppendLine("Time,Model,Serial,Result,Regions,FailedRegions,Defects,Open,Short,Void,Spot," +
                               "WorstDefectPx,AlignScore,AnchorsUsed,RotationDeg,LocateMs,CompareMs,Reason");
            }

            int Count(DefectCode code) => result.Defects.Count(d => d.Code == code);
            int worst = result.Rois.Count == 0 ? 0 : result.Rois.Max(r => r.WorstDefectPx);

            row.Append(result.Time.ToString("yyyy-MM-dd HH:mm:ss")).Append(',')
               .Append(Csv(modelName)).Append(',')
               .Append(Csv(serial)).Append(',')
               .Append(result.Pass ? "PASS" : "FAIL").Append(',')
               .Append(result.Rois.Count).Append(',')
               .Append(result.FailedRois).Append(',')
               .Append(result.DefectCount).Append(',')
               .Append(Count(DefectCode.Open)).Append(',')
               .Append(Count(DefectCode.Short)).Append(',')
               .Append(Count(DefectCode.Void)).Append(',')
               .Append(Count(DefectCode.Spot)).Append(',')
               .Append(worst).Append(',')
               .Append(result.AlignScore.ToString("0.000")).Append(',')
               .Append(result.AnchorsUsed).Append(',')
               .Append(result.AlignRotationDeg.ToString("0.000")).Append(',')
               .Append(result.LocateMs).Append(',')
               .Append(result.CompareMs).Append(',')
               .Append(Csv(result.Reason));

            File.AppendAllText(path, row.ToString() + Environment.NewLine);
        }
        catch (Exception ex)
        {
            AppLog.Error("MODEL", "The result log could not be written", ex);
        }
    }

    private static string Csv(string value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        return value.Contains(',') || value.Contains('"')
            ? "\"" + value.Replace("\"", "\"\"") + "\""
            : value;
    }
}
