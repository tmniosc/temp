using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using FilmVision.Models;
using OpenCvSharp;

namespace FilmVision.Inspection;

/// <summary>
/// Regions are SHAPES, not boxes: the region of a printed "ZZZ" is the ZZZ itself, and the model keeps that as a
/// label map over the golden picture - one number per pixel, 0 where no region looks. A box around a region is only
/// the window it is drawn and cut out in. Because every pixel belongs to one region at most, nothing is judged
/// twice and the blank film between the regions is left to the background sweep.
///
/// Cutting the golden into regions by itself (since 1.1.0), in three steps:
///   1. the pieces of ink are joined into regions by where they sit (<see cref="RegionSplitter"/>: None, Fixed,
///      Graph alpha, DBSCAN)
///   2. every pair of regions is compared through their pieces (<see cref="PieceDescriber"/>: DINOv2 or the
///      Fourier descriptor; <see cref="RegionGrouper.PieceSetSimilarity"/>)
///   3. the regions that look alike are grouped (<see cref="RegionGrouper"/>: average linkage, HDBSCAN, Affinity
///      Propagation). No kind is named: G1, G2... biggest first, and the teacher gives each group a limits preset
/// A region wider than a cell is then cut into cells for the inspection (one pull-back per region is only right over
/// a few hundred pixels of a film that stretches); every cell keeps its region's group.
/// </summary>
public static class RegionBuilder
{
    /// <summary>A box drawn by hand with less ink than this is a watch on blank film.</summary>
    private const int MinInkPx = 10;

    /// <summary>A cell of a big region with less ink than this is left to the background sweep.</summary>
    private const int MinCellInkPx = 10;

    // ------------------------------------------------------------------ all regions from the golden

    /// <summary>
    /// Replaces the model's regions, groups and label map with ones read off the golden, by the model's
    /// <see cref="PrintModel.RegionSplit"/> and <see cref="PrintModel.Grouping"/>. Every group starts from the
    /// model's default limits. Slow with DINOv2 (tens of seconds on a whole film): run it off the UI thread.
    /// </summary>
    public static List<PrintRoi> Build(GoldenTemplate golden, PrintModel model, out string summary)
    {
        List<PrintRoi> rois = new();
        summary = "";
        if (!golden.Ready) { summary = "No golden picture"; return rois; }

        RegionSettings split = model.RegionSplit ??= new RegionSettings { MergePx = model.AutoMergePx, MergeYPx = model.AutoMergePx };
        GroupSettings grouping = model.Grouping ??= new GroupSettings();

        // The pixels found as print in the taught picture itself - not the union over every taught film
        // (InkEver), which on a film that was resampled fills the holes of a hatch with half-dark pixels.
        Stopwatch watch = Stopwatch.StartNew();
        using Mat ink = golden.Mask(golden.Gray);
        List<SplitRegion> regions = RegionSplitter.Split(ink, split, out int pieceCount);
        long splitMs = watch.ElapsedMilliseconds;
        try
        {
            // ---- 2 and 3: alike through the pieces, grouped; DINOv2 falls back to Fourier without its file
            GroupSettings run = grouping.Clone();
            if (!PieceDescriber.Available(run.Model)) run.Model = PieceModel.Fourier;
            watch.Restart();
            RegionGrouper.Result grouped = regions.Count > 0 ? RegionGrouper.Group(regions, run) : new RegionGrouper.Result();
            long groupMs = watch.ElapsedMilliseconds;

            model.Groups = grouped.Groups
                .Select((_, i) => new RoiGroup { Number = i + 1, Preset = RoiKind.Area, Limits = model.Defaults.Clone() })
                .ToList();

            // ---- the regions into the map, group by group (cut into cells where they are big, when CellPx is set)
            Size size = ink.Size();
            int cell = model.CellPx > 0 ? Math.Max(64, model.CellPx) : 0;
            Mat map = new Mat(size, MatType.CV_16UC1, Scalar.Black);
            int next = 1;
            for (int g = 0; g < grouped.Groups.Count; g++)
            {
                int number = 1;
                foreach (int r in grouped.Groups[g].OrderBy(r => regions[r].Box.Y).ThenBy(r => regions[r].Box.X))
                {
                    foreach (var (box, cellInk) in Cells(regions[r], cell))
                    {
                        using (cellInk)
                        {
                            Paint(map, cellInk, box, next);
                            rois.Add(new PrintRoi
                            {
                                Name = $"G{g + 1}-{number++:00}",
                                Kind = RoiKind.Area,
                                Group = g + 1,
                                Label = next,
                                X = AtLeast(box, size).X,
                                Y = AtLeast(box, size).Y,
                                Width = AtLeast(box, size).Width,
                                Height = AtLeast(box, size).Height,
                                AreaPx = Cv2.CountNonZero(cellInk),
                                Limits = model.Defaults.Clone()
                            });
                        }
                        next++;
                    }
                }
            }

            model.RegionMap?.Dispose();
            model.RegionMap = map;
            string fellBack = run.Model != grouping.Model ? $" (no {ModelName(grouping.Model)} file, Fourier used)" : "";
            summary = $"{regions.Count} regions in {grouped.Groups.Count} groups ({rois.Count} windows): "
                      + $"{ModeText(split)}, {pieceCount} pieces, {splitMs} ms; {ModelName(run.Model)}{fellBack}, "
                      + $"{MethodText(run)}, {grouped.Pieces} pieces compared, {groupMs} ms";
            return rois;
        }
        finally
        {
            foreach (SplitRegion region in regions) region.Dispose();
        }
    }

    /// <summary>
    /// A region as the windows it is inspected in: itself, or, wider than a cell, cut by a grid into cells closed in
    /// on their own ink. Each cell is (its box in golden pixels, its ink cut to the box).
    /// </summary>
    private static IEnumerable<(Rect Box, Mat Ink)> Cells(SplitRegion region, int cell)
    {
        Rect box = region.Box;
        if (cell <= 0 || (box.Width <= cell && box.Height <= cell))
        {
            yield return (box, region.Ink.Clone());
            yield break;
        }

        int across = (int)Math.Ceiling(box.Width / (double)cell);
        int down = (int)Math.Ceiling(box.Height / (double)cell);
        int cw = (int)Math.Ceiling(box.Width / (double)across);
        int ch = (int)Math.Ceiling(box.Height / (double)down);
        for (int gy = 0; gy < down; gy++)
        {
            for (int gx = 0; gx < across; gx++)
            {
                Rect c = new Rect(gx * cw, gy * ch, Math.Min(cw, box.Width - gx * cw), Math.Min(ch, box.Height - gy * ch));
                if (c.Width < 1 || c.Height < 1) continue;
                using Mat inkCell = new Mat(region.Ink, c);
                if (Cv2.CountNonZero(inkCell) < MinCellInkPx) continue;
                Rect tight = Cv2.BoundingRect(inkCell);
                if (tight.Width < 1 || tight.Height < 1) continue;
                yield return (new Rect(box.X + c.X + tight.X, box.Y + c.Y + tight.Y, tight.Width, tight.Height),
                              new Mat(inkCell, tight).Clone());
            }
        }
    }

    public static string ModelName(PieceModel model) => model switch
    {
        PieceModel.DinoSmall => "DINOv2-small",
        PieceModel.DinoBase => "DINOv2-base",
        _ => "Fourier"
    };

    public static string ModeText(RegionSettings s) => s.Mode switch
    {
        RegionMode.None => "no merge",
        RegionMode.Fixed => $"fixed {s.MergePx} x {s.MergeYPx} px",
        RegionMode.Dbscan => $"DBSCAN {s.EpsX:0.##} x {s.EpsY:0.##}, min {s.MinSamples}",
        _ => $"graph α {s.AlphaX:0.##} x {s.AlphaY:0.##}"
    };

    public static string MethodText(GroupSettings s) => s.Method switch
    {
        GroupMethod.Hdbscan => $"HDBSCAN min {s.MinGroup}",
        GroupMethod.Affinity => $"affinity {s.Preference:0.00}",
        _ => $"linkage ≥ {s.Similarity:0.00}"
    };

    // ------------------------------------------------------------------ one region by hand

    /// <summary>
    /// The operator drew a box: the region is the PRINT inside it - the ink grown by the merge distance, kept
    /// inside the box - not the box. A box with no ink in it becomes a watch on blank film, which is the box.
    /// Pixels already owned by another region are taken over (<see cref="DropEmptied"/> then drops the regions
    /// left with nothing). <paramref name="kind"/> null gives the Area preset; a region drawn by hand is in no group.
    /// </summary>
    public static PrintRoi? FromBox(GoldenTemplate golden, PrintModel model, Rect box, RoiKind? kind, string name)
    {
        if (!golden.Ready) return null;
        Size size = golden.Gray.Size();
        if (!PrintAligner.Clamp(ref box, size) || box.Width < 4 || box.Height < 4) return null;

        model.EnsureRegionMap(size);
        Mat map = model.RegionMap!;
        int label = model.NextLabel();

        using Mat grayHere = new Mat(golden.Gray, box);
        using Mat inkHere = golden.Mask(grayHere);
        int inkPx = Cv2.CountNonZero(inkHere);

        // The region is the ink inside the box, pixel for pixel; a box with no ink is a watch on blank film.
        using Mat zone = new Mat();
        if (inkPx >= MinInkPx)
        {
            inkHere.CopyTo(zone);
        }
        else
        {
            zone.Create(box.Size, MatType.CV_8UC1);
            zone.SetTo(Scalar.White);
        }

        Rect tight = Cv2.BoundingRect(zone);
        if (tight.Width < 1 || tight.Height < 1) return null;
        Rect inPicture = new Rect(box.X + tight.X, box.Y + tight.Y, tight.Width, tight.Height);

        using Mat part = new Mat(zone, tight);
        Paint(map, part, inPicture, label);
        Rect window = AtLeast(inPicture, size);

        RoiKind used = inkPx >= MinInkPx ? kind ?? RoiKind.Area : RoiKind.Area;
        return new PrintRoi
        {
            Name = name,
            Kind = used,
            Label = label,
            X = window.X,
            Y = window.Y,
            Width = window.Width,
            Height = window.Height,
            AreaPx = inkPx,
            Limits = RoiLimits.For(used)
        };
    }

    /// <summary>
    /// After a box was drawn across existing regions: the ones it swallowed whole own no pixel of the map any
    /// more and are taken out of the list; the ones it only clipped keep what is left of them. Returns how
    /// many were dropped. Call it before the new region is added, so it is not counted.
    /// </summary>
    public static int DropEmptied(PrintModel model, Rect box)
    {
        if (model.RegionMap is not Mat map || map.Empty()) return 0;

        int dropped = 0;
        foreach (PrintRoi roi in model.Rois.ToList())
        {
            if (roi.Label <= 0 || !roi.Rect.IntersectsWith(box)) continue;
            Rect own = roi.Rect;
            if (!PrintAligner.Clamp(ref own, map.Size())) continue;

            using Mat window = new Mat(map, own);
            using Mat mine = new Mat();
            Cv2.InRange(window, new Scalar(roi.Label), new Scalar(roi.Label), mine);
            if (Cv2.CountNonZero(mine) > 0) continue;

            model.Rois.Remove(roi);
            dropped++;
        }
        return dropped;
    }

    /// <summary>Takes a region out of the map.</summary>
    public static void Remove(PrintModel model, PrintRoi roi)
    {
        if (model.RegionMap == null || roi.Label <= 0) return;
        Rect box = roi.Rect;
        if (!PrintAligner.Clamp(ref box, model.RegionMap.Size())) return;

        using Mat window = new Mat(model.RegionMap, box);
        using Mat own = new Mat();
        Cv2.InRange(window, new Scalar(roi.Label), new Scalar(roi.Label), own);
        window.SetTo(Scalar.Black, own);
    }

    /// <summary>The region's shape as an 8-bit mask over its box.</summary>
    public static Mat Zone(PrintModel model, PrintRoi roi, Rect box)
    {
        Mat zone = new Mat();
        if (model.RegionMap == null || roi.Label <= 0)
        {
            zone.Create(box.Size, MatType.CV_8UC1);
            zone.SetTo(Scalar.White);
            return zone;
        }
        using Mat window = new Mat(model.RegionMap, box);
        Cv2.InRange(window, new Scalar(roi.Label), new Scalar(roi.Label), zone);
        return zone;
    }

    /// <summary>A region is never narrower than this; a 6 px dot gets a window it can be matched in.</summary>
    private const int MinWindowPx = 24;

    /// <summary>
    /// The window a region is cut out in, never smaller than <see cref="MinWindowPx"/>. The shape in the map
    /// stays what it is; only the box around it grows, and the shape mask picks the shape out of it.
    /// </summary>
    private static Rect AtLeast(Rect box, Size size)
    {
        int w = Math.Max(MinWindowPx, box.Width);
        int h = Math.Max(MinWindowPx, box.Height);
        Rect r = new Rect(box.X + box.Width / 2 - w / 2, box.Y + box.Height / 2 - h / 2, w, h);
        PrintAligner.Clamp(ref r, size);
        return r;
    }

    private static void Paint(Mat map, Mat zone, Rect box, int label)
    {
        using Mat window = new Mat(map, box);
        window.SetTo(new Scalar(label), zone);
    }
}
