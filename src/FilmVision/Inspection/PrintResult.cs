using System;
using System.Collections.Generic;
using System.Linq;
using OpenCvSharp;

namespace FilmVision.Inspection;

/// <summary>What is wrong with one piece of the print.</summary>
public enum DefectCode
{
    None = 0,
    /// <summary>Ink is missing where the golden has it, and the gap cuts a trace in two.</summary>
    Open,
    /// <summary>Ink joins two parts of the print that the golden keeps apart.</summary>
    Short,
    /// <summary>Ink is missing but the print still carries on around it: a pinhole, a thin spot, a scratch.</summary>
    Void,
    /// <summary>A whole piece of the print is gone: a dot, a letter, a small pad.</summary>
    Missing,
    /// <summary>Ink where the golden has none: a smear, a splash, a hair, dirt.</summary>
    Spot,
    /// <summary>The region does not look like the golden at all - not printed, badly smeared, wrong part.</summary>
    NoMatch,
    /// <summary>Too little ink over the whole region: faded or starved print.</summary>
    InkLow,
    /// <summary>Too much ink over the whole region: heavy, bleeding print.</summary>
    InkHigh,
    /// <summary>The film could not be found in the frame.</summary>
    NotFound
}

/// <summary>One thing found on the film, in golden-picture pixels.</summary>
public sealed class Defect
{
    public DefectCode Code { get; set; }
    public string RoiName { get; set; } = "";

    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }

    /// <summary>Pixels of ink missing or added.</summary>
    public int AreaPx { get; set; }

    /// <summary>The smaller side of the box around it - how wide the break or the spot is.</summary>
    public int ThicknessPx { get; set; }

    public double AreaMm2 { get; set; }
    public double SizeMm { get; set; }

    /// <summary>
    /// The blob's own pixels, Width x Height row by row, non-zero where it is: what the Test page paints (the
    /// defect's mask, not a box). Null for a defect with no blob (film not found).
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public byte[]? Pixels { get; set; }

    public int CentreX => X + Width / 2;
    public int CentreY => Y + Height / 2;

    public string Text => TextOf(Code);

    /// <summary>The word for a code; also for a region that failed as a whole and has no blob to carry it.</summary>
    public static string TextOf(DefectCode code) => code switch
    {
        DefectCode.Open => "Open",
        DefectCode.Short => "Short",
        DefectCode.Void => "Void",
        DefectCode.Missing => "Missing",
        DefectCode.Spot => "Spot",
        DefectCode.NoMatch => "No match",
        DefectCode.InkLow => "Ink low",
        DefectCode.InkHigh => "Ink high",
        DefectCode.NotFound => "Film not found",
        _ => "-"
    };

    public override string ToString() =>
        $"{Text} {AreaPx} px ({SizeMm:0.00} mm) at {CentreX},{CentreY}";
}

/// <summary>What one region of the print measured.</summary>
public sealed class RoiResult
{
    public string RoiId { get; set; } = "";
    public string RoiName { get; set; } = "";
    public bool Pass { get; set; } = true;

    /// <summary>Rectangle of the region in golden-picture pixels.</summary>
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }

    /// <summary>How much the region looks like the golden, -1 .. 1.</summary>
    public double MatchScore { get; set; }

    /// <summary>Ink on the film divided by ink on the golden, 1.00 = the same amount.</summary>
    public double InkRatio { get; set; }

    /// <summary>Shift of this region against the golden after the whole film was aligned, in pixels.</summary>
    public double ShiftXPx { get; set; }
    public double ShiftYPx { get; set; }

    public int MissingPx { get; set; }
    public int ExtraPx { get; set; }

    /// <summary>The biggest single defect in the region.</summary>
    public int WorstDefectPx { get; set; }

    public DefectCode Code { get; set; } = DefectCode.None;
    public string Reason { get; set; } = "";

    public List<Defect> Defects { get; } = new();

    public string ResultText => Pass ? "PASS" : "FAIL";
}

/// <summary>What one film measured. It owns the aligned picture, so the caller disposes it.</summary>
public sealed class InspectionResult : IDisposable
{
    public bool Pass { get; set; }
    public bool Located { get; set; }
    public string Serial { get; set; } = "";
    public DateTime Time { get; set; } = DateTime.Now;

    /// <summary>Golden picture pixel -> camera frame pixel. Null when the film was not found.</summary>
    public Transform2D? GoldenToFrame { get; set; }

    public double AlignScore { get; set; }
    public int AnchorsUsed { get; set; }
    public int AnchorsTried { get; set; }
    public double AlignRotationDeg { get; set; }
    public double AlignScale { get; set; } = 1;

    /// <summary>False when only the coarse pass found the film: the map may be a pixel or two out.</summary>
    public bool FineAlignment { get; set; } = true;

    public List<RoiResult> Rois { get; } = new();

    public IEnumerable<Defect> Defects => Rois.SelectMany(r => r.Defects);

    public int DefectCount => Rois.Sum(r => r.Defects.Count);
    public int FailedRois => Rois.Count(r => !r.Pass);

    public long LocateMs { get; set; }
    public long CompareMs { get; set; }

    /// <summary>
    /// The frame redrawn as if the film had been lying exactly where the golden lies - what the operator is
    /// shown, so that a defect at golden pixel (x, y) is at (x, y) on the screen as well. Owned by this result.
    /// </summary>
    public Mat? Aligned { get; set; }

    public void Dispose()
    {
        Aligned?.Dispose();
        Aligned = null;
    }

    public string Reason { get; set; } = "";

    /// <summary>One line for the log and the CSV.</summary>
    public string Summary =>
        $"{(Pass ? "PASS" : "FAIL")}  {FailedRois}/{Rois.Count} regions, {DefectCount} defects, " +
        $"align {AlignScore:0.00} ({AnchorsUsed}/{AnchorsTried} anchors{(FineAlignment ? "" : ", COARSE ONLY")}), locate {LocateMs} ms + compare {CompareMs} ms";
}
