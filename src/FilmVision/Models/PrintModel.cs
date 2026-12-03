using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using FilmVision.Inspection;
using OpenCvSharp;

namespace FilmVision.Models;

/// <summary>
/// A preset of limits. Since 1.1.0 it is not read off a region by rules: the teacher picks one for a whole group
/// of regions that look alike (G1, G2...), and every region of the group takes its limits.
/// </summary>
public enum RoiKind
{
    Area,
    Text,
    Icon,
    Symbol,
    Trace,
    Pad
}

/// <summary>
/// What one region of the print is allowed to do. Every region owns its own copy: a hairline trace and a
/// block of text do not fail at the same numbers, and one set of limits for a whole film is either too loose
/// for the fine work or too tight for the coarse.
/// </summary>
public sealed class RoiLimits
{
    /// <summary>
    /// How far the print may sit from the golden before it counts as wrong, in pixels. It is the one number
    /// that decides how many good films are called bad: below the real edge spread of the print every edge
    /// lights up, above it a thin defect hides.
    /// </summary>
    public double TolerancePx { get; set; } = 2;

    /// <summary>Anything smaller than this is dust, not a defect.</summary>
    public int MinDefectAreaPx { get; set; } = 24;

    /// <summary>A defect thinner than this in both directions is a one-pixel edge, not a defect.</summary>
    public int MinDefectThicknessPx { get; set; } = 2;

    /// <summary>Below this the region does not look like the golden at all.</summary>
    public double MatchScoreMin { get; set; } = 0.55;

    /// <summary>Ink of the film divided by ink of the golden. Outside this the print is faded or heavy.</summary>
    public double InkRatioMin { get; set; } = 0.80;
    public double InkRatioMax { get; set; } = 1.20;

    /// <summary>Test for breaks in a trace and for ink bridging two traces.</summary>
    public bool CheckOpenShort { get; set; } = true;

    public RoiLimits Clone() => (RoiLimits)MemberwiseClone();

    /// <summary>Where a kind of region starts from. The operator moves it from there.</summary>
    public static RoiLimits For(RoiKind kind)
    {
        RoiLimits l = new RoiLimits();
        switch (kind)
        {
            case RoiKind.Trace:
                // The tolerance is what closes a break: ink grown by t px from both ends closes a gap of 2t,
                // so a region of fine traces has to run tight or a short break is simply not there to find.
                l.MinDefectAreaPx = 16;      // a speck of dust beside a trace is still dust; a cut of 3 px is still a cut
                l.TolerancePx = 1;
                break;
            case RoiKind.Text:           // small strokes, but printing noise on the edges
                l.MinDefectAreaPx = 16;
                break;
            case RoiKind.Pad:            // large solid areas, pinholes are what matter
                l.MinDefectAreaPx = 40;
                l.TolerancePx = 2.5;
                break;
        }
        return l;
    }
}

/// <summary>How the pieces of ink are joined into regions (step 1, <see cref="Inspection.RegionSplitter"/>).</summary>
public enum RegionMode
{
    None,
    Fixed,
    GraphAlpha,
    Dbscan
}

/// <summary>How the pieces are described to tell which regions look alike (step 2).</summary>
public enum PieceModel
{
    DinoSmall,
    DinoBase,
    Fourier
}

/// <summary>How the regions are grouped by how alike they are (step 3).</summary>
public enum GroupMethod
{
    Linkage,
    Hdbscan,
    Affinity
}

/// <summary>Step 1: which pieces of ink become one region. X across, Y down: a Y below X joins the words of a line without joining the lines.</summary>
public sealed class RegionSettings
{
    public RegionMode Mode { get; set; } = RegionMode.GraphAlpha;

    /// <summary>Fixed: the ink grown by an X x Y px ellipse.</summary>
    public int MergePx { get; set; } = 16;
    public int MergeYPx { get; set; } = 16;

    /// <summary>GraphAlpha: two pieces join when (gx / (aX s))^2 + (gy / (aY s))^2 &lt;= 1, s the smaller piece's longer side.</summary>
    public double AlphaX { get; set; } = 0.7;
    public double AlphaY { get; set; } = 0.6;

    /// <summary>Dbscan: the same rule with eps for alpha, and a core needs MinSamples pieces (itself counted) within it.</summary>
    public double EpsX { get; set; } = 0.7;
    public double EpsY { get; set; } = 0.6;
    public int MinSamples { get; set; } = 3;

    public RegionSettings Clone() => (RegionSettings)MemberwiseClone();
}

/// <summary>Steps 2 and 3: how the regions are compared through their pieces and grouped.</summary>
public sealed class GroupSettings
{
    public PieceModel Model { get; set; } = PieceModel.DinoSmall;
    public GroupMethod Method { get; set; } = GroupMethod.Linkage;

    /// <summary>Linkage: a group's regions are on average at least this alike.</summary>
    public double Similarity { get; set; } = 0.5;

    /// <summary>HDBSCAN: the smallest group.</summary>
    public int MinGroup { get; set; } = 2;

    /// <summary>Affinity Propagation: how readily a region is its own exemplar; higher, more groups.</summary>
    public double Preference { get; set; } = 0.5;

    /// <summary>DINOv2: the crop turned to 0, 360/turns... and averaged (the Fourier descriptor does not see turning).</summary>
    public int Turns { get; set; } = 1;

    public GroupSettings Clone() => (GroupSettings)MemberwiseClone();
}

/// <summary>A group of regions that look alike, and the limits the teacher gave all of them at once.</summary>
public sealed class RoiGroup
{
    /// <summary>1 for G1, the biggest group.</summary>
    public int Number { get; set; }

    public RoiKind Preset { get; set; } = RoiKind.Area;

    public RoiLimits Limits { get; set; } = new();

    private string? _name;

    /// <summary>G1, G2...: the group's own code, never changed.</summary>
    [JsonIgnore]
    public string Id => "G" + Number;

    /// <summary>
    /// The group's preset: an alias the teacher gives it (Labels, Buttons...), one of a kind, typed in the groups table of
    /// step 3; its code (G1...) until then. The limits are the group's TOL / MIN.
    /// </summary>
    public string Name
    {
        get => string.IsNullOrWhiteSpace(_name) ? "G" + Number : _name;
        set => _name = value;
    }
}

/// <summary>Where a film of the films table stands after the last Teach.</summary>
public enum FilmState
{
    /// <summary>Added after the last Teach: not learned from yet.</summary>
    New,
    /// <summary>Film 1 at the last Teach: the golden picture itself.</summary>
    Golden,
    /// <summary>Aligned to the golden and added to its certainty map at the last Teach.</summary>
    Added,
    /// <summary>The last Teach could not use it (not aligned, another size, picture gone): see Note.</summary>
    Failed
}

/// <summary>
/// One film of the model, a row of the films table. Add film only puts it in the table, as the picture the camera or
/// the file gave (films\film_01.png... once saved); Teach learns from all of them: film 1 becomes the golden, every
/// other film is aligned to it (Map, golden pixels to film pixels) and added to its certainty map.
/// </summary>
public sealed class TaughtFilm
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 8);

    /// <summary>1, 2, 3... its row; film 1 is the golden at the next Teach.</summary>
    public int Number { get; set; }

    /// <summary>Where it came from: the file name, or the camera.</summary>
    public string Source { get; set; } = "";

    public DateTime Added { get; set; } = DateTime.Now;

    public int Width { get; set; }
    public int Height { get; set; }

    public FilmState State { get; set; } = FilmState.Added;

    /// <summary>Why the last Teach could not use it.</summary>
    public string Note { get; set; } = "";

    /// <summary>How well it aligned to the golden at the last Teach.</summary>
    public double AlignScore { get; set; }

    /// <summary>
    /// Golden pixels to film pixels as found at the last Teach (A, B, Tx, C, D, Ty), so the film is shown aligned
    /// to the golden. Null for the golden, a film not taught yet, or one kept already aligned (1.2.0).
    /// </summary>
    public double[]? Map { get; set; }

    /// <summary>False for a film taught before 1.2.0: it is in the certainty map, its picture was not kept.</summary>
    public bool Kept { get; set; } = true;

    /// <summary>The picture as a PNG, until the model is saved and it is written beside it.</summary>
    [JsonIgnore]
    public byte[]? Png { get; set; }

    /// <summary>What the table says: film 1 is the golden, taught yet or not; the others by their state.</summary>
    [JsonIgnore]
    public string Role => Number == 1 ? nameof(FilmState.Golden) : State.ToString();

    [JsonIgnore]
    public string AlignText => Map != null && Kept ? AlignScore.ToString("0.00") : "-";

    [JsonIgnore]
    public string SourceText => Kept ? Source : "(picture not kept)";

    [JsonIgnore]
    public string AddedText => Kept ? Added.ToString("MM-dd HH:mm") : "-";

    [JsonIgnore]
    public string Tip => State == FilmState.Failed ? Note : SourceText;

    public Inspection.Transform2D? Transform() => Map is { Length: 6 } m
        ? new Inspection.Transform2D { A = m[0], B = m[1], Tx = m[2], C = m[3], D = m[4], Ty = m[5] }
        : null;
}

/// <summary>One region of the print, as a rectangle on the golden picture.</summary>
public sealed class PrintRoi
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 8);
    public string Name { get; set; } = "";

    /// <summary>The limits preset this region took (from its group since 1.1.0).</summary>
    public RoiKind Kind { get; set; } = RoiKind.Area;

    /// <summary>The group of regions that look alike it belongs to (1 = G1); 0 for a region drawn by hand.</summary>
    public int Group { get; set; }

    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }

    public bool Enabled { get; set; } = true;

    /// <summary>
    /// The region's number in the model's label map: its SHAPE is every pixel of the map that carries this
    /// number. The box above is only where to look for them. 0 = not in the map yet (the box stands in).
    /// </summary>
    public int Label { get; set; }

    /// <summary>Golden ink pixels inside the shape.</summary>
    public int AreaPx { get; set; }

    /// <summary>Never null in a loaded model.</summary>
    public RoiLimits Limits { get; set; } = new();

    [JsonIgnore]
    public Rect Rect => new Rect(X, Y, Width, Height);

    /// <summary>What this region measured on the film that is on the screen. Runtime only.</summary>
    [JsonIgnore]
    public RoiResult? Last { get; set; }

    [JsonIgnore]
    public string LastResultText => Last == null ? "-" : Last.ResultText;

    [JsonIgnore]
    public string LastDefectText => Last == null ? "-" : Last.Defects.Count.ToString();

    [JsonIgnore]
    public string LastMatchText => Last == null ? "-" : Last.MatchScore.ToString("0.000");

    [JsonIgnore]
    public string LastInkText => Last == null ? "-" : Last.InkRatio.ToString("0.000");
}

/// <summary>
/// One film: the golden picture, how sure the model is about each of its pixels, and the regions the print
/// is judged in.
/// </summary>
public sealed class PrintModel
{
    public string Name { get; set; } = "";
    public int Version { get; set; } = 1;
    public DateTime Saved { get; set; } = DateTime.Now;

    /// <summary>Camera pixel size the golden was taught at, so defects can be reported in millimetres.</summary>
    public double PixelSizeMm { get; set; } = 0.035;

    // ---- the golden, as it is written beside the model ----
    public int GoldenWidth { get; set; }
    public int GoldenHeight { get; set; }
    public int GoldenThreshold { get; set; } = 128;
    public bool InkIsDark { get; set; } = true;
    public int TaughtCount { get; set; }

    /// <summary>Where the maps are cut from InkProb: InkEver from this share (of 255) of the taught films up.</summary>
    public int InkEverLevel { get; set; } = GoldenTemplate.DefaultEverLevel;

    /// <summary>InkAlways where 255 - InkProb is at most this (a model saved before it was kept reads 5, the old 250).</summary>
    public int InkAlwaysLack { get; set; } = GoldenTemplate.DefaultAlwaysLack;

    /// <summary>A stroke this thin from its middle to its edge is kept whole in InkAlways and is InkThin (px).</summary>
    public double ThinCorePx { get; set; } = GoldenTemplate.DefaultThinCore;

    /// <summary>Limits a region starts with, and the limits the automatic regions use.</summary>
    public RoiLimits Defaults { get; set; } = new();

    /// <summary>
    /// A region wider or taller than this is cut into cells, each pulled back on its own (px); 0 = every region kept
    /// whole, one window (user 2026-11-04: no cells). A new name, so the 512 models saved before carry is not read.
    /// </summary>
    public int CellPx { get; set; }

    /// <summary>How far a region may be pulled back onto the golden before it is compared.</summary>
    public int LocalSearchPx { get; set; } = 8;

    /// <summary>
    /// Before 1.1.0: strokes closer together than this fused into one region. Read only to carry an old model's
    /// value into <see cref="RegionSplit"/> (Fixed's X and Y).
    /// </summary>
    public int AutoMergePx { get; set; } = 16;

    /// <summary>Step 1 of the regions: how the pieces of ink become regions. Null in a model saved before 1.1.0.</summary>
    public RegionSettings? RegionSplit { get; set; }

    /// <summary>Steps 2 and 3: how the regions are compared and grouped. Null in a model saved before 1.1.0.</summary>
    public GroupSettings? Grouping { get; set; }

    /// <summary>The groups of the last Find regions / Group, biggest first, with the limits the teacher gave each.</summary>
    public List<RoiGroup> Groups { get; set; } = new();

    public RoiGroup? GroupOf(PrintRoi roi) => Groups.FirstOrDefault(g => g.Number == roi.Group);

    /// <summary>The films of the films table, in their order; film 1 is the golden at the next Teach.</summary>
    public List<TaughtFilm> Films { get; set; } = new();

    /// <summary>The Id of the film the golden was taught from at the last Teach; a Teach with another film 1 finds the regions again.</summary>
    public string GoldenFilm { get; set; } = "";

    /// <summary>
    /// Fills in what an older model lacks. A model saved before the films were kept knows only how many there were:
    /// the golden, and a row with no picture for each film added to it. One of 1.2.0 keeps its films aligned already.
    /// </summary>
    public void EnsureFilms()
    {
        Films ??= new List<TaughtFilm>();
        if (Films.Count == 0 && TaughtCount > 0)
        {
            Films.Add(new TaughtFilm { Source = "golden.png", Added = Saved });
            for (int n = 2; n <= TaughtCount; n++) Films.Add(new TaughtFilm { Kept = false });
        }
        for (int i = 0; i < Films.Count; i++) Films[i].Number = i + 1;
        if (GoldenFilm.Length == 0 && Films.Count > 0 && TaughtCount > 0)
        {
            GoldenFilm = Films[0].Id;
            Films[0].State = FilmState.Golden;
        }
    }

    /// <summary>
    /// A preset picked for a group: every region of the group takes its limits. Regions the teacher changed one
    /// by one are overwritten, as the group is the unit that is taught.
    /// </summary>
    public void SetGroupPreset(RoiGroup group, RoiKind preset)
    {
        group.Preset = preset;
        group.Limits = RoiLimits.For(preset);
        foreach (PrintRoi roi in Rois.Where(r => r.Group == group.Number))
        {
            roi.Kind = preset;
            roi.Limits = group.Limits.Clone();
        }
    }

    /// <summary>
    /// Look for ink OUTSIDE every region as well - a splash on the blank film - in one sweep per film. The
    /// regions only cover the print; without this nothing would look at the film between them.
    /// </summary>
    public bool CheckBackground { get; set; } = true;

    /// <summary>What the background sweep lets through. Only its spot size and tolerance are used.</summary>
    public RoiLimits BackgroundLimits { get; set; } = new();

    public List<PrintRoi> Rois { get; set; } = new();

    /// <summary>The golden pictures themselves. Loaded from disk beside the model, never in the JSON.</summary>
    [JsonIgnore]
    public GoldenTemplate? Golden { get; set; }

    [JsonIgnore]
    public bool Ready => Golden is { Ready: true };

    /// <summary>
    /// The regions as shapes: one 16-bit number per golden pixel, the <see cref="PrintRoi.Label"/> of the
    /// region that owns it, 0 where none does. Written beside the model as regions.png. A region is the
    /// print itself - a "ZZZ" is ZZZ-shaped - and a pixel belongs to one region at most, so nothing is judged
    /// twice and the blank film between the regions is left to the background sweep.
    /// </summary>
    [JsonIgnore]
    public Mat? RegionMap { get; set; }

    /// <summary>
    /// Makes sure the map exists and every region is in it. A region that has no label yet (drawn as a box in
    /// an older model, or by a test) is given one and painted in as its box.
    /// </summary>
    public void EnsureRegionMap(Size size)
    {
        bool fresh = RegionMap == null || RegionMap.Empty() || RegionMap.Size() != size;
        if (fresh)
        {
            RegionMap?.Dispose();
            RegionMap = new Mat(size, MatType.CV_16UC1, Scalar.Black);
        }

        foreach (PrintRoi roi in Rois)
        {
            bool paint = fresh || roi.Label <= 0;
            if (roi.Label <= 0) roi.Label = NextLabel();
            if (!paint) continue;

            Rect r = roi.Rect;
            if (!Inspection.PrintAligner.Clamp(ref r, size)) continue;
            using Mat window = new Mat(RegionMap!, r);
            window.SetTo(new Scalar(roi.Label));
        }
    }

    public int NextLabel() => Rois.Count == 0 ? 1 : Rois.Max(r => r.Label) + 1;

    /// <summary>A region with no limits of its own is given a copy of the model's, so nothing is ever null.</summary>
    public void GiveRoisTheirOwnSettings()
    {
        Defaults ??= new RoiLimits();
        BackgroundLimits ??= new RoiLimits();
        Rois ??= new List<PrintRoi>();
        Groups ??= new List<RoiGroup>();
        RegionSplit ??= new RegionSettings { MergePx = AutoMergePx, MergeYPx = AutoMergePx };
        Grouping ??= new GroupSettings();
        foreach (PrintRoi roi in Rois)
        {
            roi.Limits ??= Defaults.Clone();
            if (string.IsNullOrWhiteSpace(roi.Id)) roi.Id = Guid.NewGuid().ToString("N").Substring(0, 8);
            if (string.IsNullOrWhiteSpace(roi.Name)) roi.Name = "R" + (Rois.IndexOf(roi) + 1).ToString("00");
        }
    }

    /// <summary>The next free name of a hand-drawn region.</summary>
    public string NextRoiName()
    {
        int n = 1;
        while (Rois.Exists(r => r.Name == "R" + n.ToString("00"))) n++;
        return "R" + n.ToString("00");
    }
}
