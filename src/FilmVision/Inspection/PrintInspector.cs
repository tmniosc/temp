using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using FilmVision.Models;
using OpenCvSharp;

namespace FilmVision.Inspection;

/// <summary>
/// Judges a printed film against its golden.
///
/// The method is the one print inspection has settled on, in four steps:
///
///   1  ALIGN. The film is found in the frame with anchors and the frame is redrawn as if the film had been
///      lying exactly where the golden lies (<see cref="PrintAligner"/>). Everything after this works in
///      golden coordinates, so a region of the model is simply a rectangle.
///
///   2  PULL EACH REGION BACK. A film stretches, so one map for the whole film is never right everywhere.
///      Every region is matched to the golden once more on its own and moved by what it finds, typically a
///      pixel or two. Without this the comparison has to be opened up so far that real defects fit through it.
///
///   3  COMPARE WITH A TOLERANCE, NOT PIXEL BY PIXEL. The plain difference of two pictures lights up every
///      edge, because no two prints put an edge on the same pixel. Instead the ink of the film is grown by
///      the tolerance and the ink of the golden is grown by the tolerance, and only ink that is missing from
///      the GROWN film, or present where the GROWN golden has none, is reported. An edge that moved by less
///      than the tolerance cancels; a hole in a trace does not. Where several good films were taught, the
///      pixels they disagreed about are left out as well - that band is the print's own spread, measured.
///
///   4  LOOK AT WHAT IS LEFT, NOT AT HOW MUCH. The leftover pixels are grouped into blobs, blobs smaller than
///      the limit are dust, and the rest are named: ink missing in a way that CUTS a trace is an Open, ink
///      added in a way that JOINS two traces is a Short, and the others are a Void or a Spot. Naming them is
///      what makes the limit easy to set - a 30 pixel spot on a blank area is nothing, a 30 pixel break in a
///      trace is a scrapped part.
///
/// Two whole-region checks run beside the blobs and catch what blobs cannot: how much the region looks like
/// the golden at all (a region printed with the wrong artwork matches everywhere badly but may break nothing),
/// and how much ink it carries (a faded print is thinner everywhere rather than missing in one place).
/// </summary>
public static class PrintInspector
{
    /// <summary>A golden region flatter than this has no pattern for the match score to read.</summary>
    private const double MinMatchContrast = 6.0;

    /// <summary>The match score reads the region's shape grown by its tolerance and this many pixels: its outline,
    /// its holes and the strokes in it too, not the ink alone.</summary>
    private const int MatchGrowPx = 2;

    /// <summary>
    /// How many regions are judged at once: 0 = every core but one, 1 = one by one, N = N. Set from
    /// <c>AppSettings.Vision.InspectionThreads</c> at start.
    /// </summary>
    public static int Threads { get; set; }

    private static int ThreadsNow => Threads > 0 ? Threads : Math.Max(1, Environment.ProcessorCount - 1);

    private static int Tolerance(RoiLimits limits) => Math.Max(0, (int)Math.Ceiling(limits.TolerancePx - 1e-9));

    public static InspectionResult Inspect(Mat frameGray, PrintModel model)
    {
        InspectionResult result = new InspectionResult();

        if (model.Golden is not { Ready: true } golden)
        {
            result.Reason = "This model has no golden picture yet";
            return result;
        }
        if (frameGray.Empty())
        {
            result.Reason = "No picture to inspect";
            return result;
        }

        Stopwatch watch = Stopwatch.StartNew();
        AlignResult align = PrintAligner.Align(golden.Gray, frameGray);
        result.LocateMs = watch.ElapsedMilliseconds;

        result.AlignScore = align.Score;
        result.AnchorsTried = align.Tried;
        result.AnchorsUsed = align.Used;

        if (!align.Found)
        {
            result.Reason = align.Message;
            RoiResult missing = new RoiResult { RoiName = "Film", Pass = false, Code = DefectCode.NotFound, Reason = align.Message };
            missing.Defects.Add(new Defect { Code = DefectCode.NotFound, RoiName = "Film" });
            result.Rois.Add(missing);
            return result;
        }

        result.Located = true;
        result.FineAlignment = align.Fine;
        result.GoldenToFrame = align.GoldenToFrame;
        result.AlignRotationDeg = align.GoldenToFrame.RotationDeg;
        result.AlignScale = align.GoldenToFrame.Scale;

        watch.Restart();
        Mat aligned = PrintAligner.WarpToGolden(frameGray, align.GoldenToFrame, golden.Gray.Size(), golden.InkIsDark);
        result.Aligned = aligned;

        // The regions are judged several at once (Threads): each one only reads the golden and the aligned film and
        // writes its own result, so the order they run in does not matter; the results are kept in the regions'
        // order. Measured on the 13500 x 8192 LG frame, 1611 regions, 12 logical cores: 0.78 s one by one, 0.22 s
        // in parallel, the same results.
        List<PrintRoi> regions = Regions(model, golden);
        RoiResult[] judged = new RoiResult[regions.Count];
        System.Threading.Tasks.Parallel.For(0, regions.Count,
            new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = ThreadsNow },
            i => judged[i] = InspectRegion(golden, aligned, regions[i], model));
        for (int i = 0; i < regions.Count; i++)
        {
            regions[i].Last = judged[i];
            result.Rois.Add(judged[i]);
        }

        if (model.CheckBackground)
            result.Rois.Add(SweepBackground(golden, aligned, regions, model));

        DropDuplicates(result);

        result.CompareMs = watch.ElapsedMilliseconds;
        result.Pass = result.Rois.All(r => r.Pass);
        result.Reason = result.Pass
            ? (align.Fine ? "" : "coarse alignment only")
            : string.Join(", ", result.Rois.Where(r => !r.Pass).Take(4).Select(r => r.RoiName + ": " + r.Reason));
        return result;
    }

    /// <summary>
    /// The regions to judge, as shapes in the model's label map. A model with no regions at all is judged as
    /// ONE region that is the whole film, so it works the moment it is taught; Auto Regions on the Model page
    /// is the normal way to get real ones.
    /// </summary>
    public static List<PrintRoi> Regions(PrintModel model, GoldenTemplate golden)
    {
        List<PrintRoi> drawn = model.Rois.Where(r => r.Enabled && r.Width > 4 && r.Height > 4).ToList();
        if (drawn.Count == 0)
        {
            return new List<PrintRoi>
            {
                new PrintRoi
                {
                    Id = "film",
                    Name = "Film",
                    Kind = RoiKind.Area,
                    Label = 0,
                    X = 0,
                    Y = 0,
                    Width = golden.Width,
                    Height = golden.Height,
                    Limits = model.Defaults
                }
            };
        }

        model.EnsureRegionMap(golden.Gray.Size());
        return drawn;
    }

    // ------------------------------------------------------------------ one region

    private static RoiResult InspectRegion(GoldenTemplate golden, Mat aligned, PrintRoi roi, PrintModel model)
    {
        RoiLimits limits = roi.Limits ?? model.Defaults;
        RoiResult result = new RoiResult
        {
            RoiId = roi.Id,
            RoiName = roi.Name,
            X = roi.X,
            Y = roi.Y,
            Width = roi.Width,
            Height = roi.Height
        };

        Rect gRect = roi.Rect;
        if (!PrintAligner.Clamp(ref gRect, golden.Gray.Size()) || gRect.Width < 8 || gRect.Height < 8)
        {
            result.Pass = false;
            result.Code = DefectCode.NotFound;
            result.Reason = "The region lies outside the golden picture or is too small to judge";
            return result;
        }

        // ---- 2. pull the region back onto the golden
        Point2d shift = new Point2d(0, 0);
        PrintAligner.LocalShift(golden.Gray, aligned, gRect, model.LocalSearchPx, out shift, out double _);
        result.ShiftXPx = shift.X;
        result.ShiftYPx = shift.Y;

        Rect tRect = new Rect(gRect.X + (int)Math.Round(shift.X), gRect.Y + (int)Math.Round(shift.Y),
                              gRect.Width, gRect.Height);
        if (!Pair(ref gRect, ref tRect, aligned.Size()))
        {
            result.Pass = false;
            result.Code = DefectCode.NotFound;
            result.Reason = "The region fell off the edge of the film";
            return result;
        }

        using Mat gGray = new Mat(golden.Gray, gRect);
        using Mat tRaw = new Mat(aligned, tRect);

        // The region's SHAPE over its box: the pixels of the label map that carry its number. Everything from
        // here on is read inside the shape only; the box is just the window it was cut out in.
        using Mat zone = RegionBuilder.Zone(model, roi, gRect);

        // ---- light drift: the film is made to carry the same brightness and contrast as the golden
        using Mat tGray = Normalise(tRaw, gGray);

        // A region with nothing in it correlates with nothing - OpenCV returns 0 for a flat template - and
        // would fail the match rule while being perfectly blank. Where the golden carries no pattern there
        // is nothing to disagree with, and the ink rules below are the ones that judge it.
        // It is read on the shape grown past its edges: inside solid ink there is only grain, alike or not by chance
        // (a solid logo printed right came out NoMatch at 0.40); the outline, the holes and the strokes are what
        // makes a region the golden's or not.
        int grow = Tolerance(limits) + MatchGrowPx;
        using Mat growKernel = Cv2.GetStructuringElement(MorphShapes.Ellipse, new Size(2 * grow + 1, 2 * grow + 1));
        using Mat matchZone = new Mat();
        Cv2.Dilate(zone, matchZone, growKernel);
        result.MatchScore = MaskedCorrelation(gGray, tGray, matchZone);

        // ---- 3. ink masks and the tolerance band
        // The tolerance rounds UP: 1.5 px of play is granted as 2, never cut to 1 (and 2.5 is 3, where
        // Math.Round would have made it 2).
        int tol = Tolerance(limits);
        using Mat gAlways = new Mat(golden.InkAlways, gRect);
        using Mat gEver = new Mat(golden.InkEver, gRect);
        using Mat tInk = golden.Mask(tGray);

        using Mat kernel = tol > 0
            ? Cv2.GetStructuringElement(MorphShapes.Ellipse, new Size(2 * tol + 1, 2 * tol + 1))
            : Cv2.GetStructuringElement(MorphShapes.Rect, new Size(1, 1));

        using Mat tInkGrown = new Mat();
        using Mat gEverGrown = new Mat();
        Cv2.Dilate(tInk, tInkGrown, kernel);
        Cv2.Dilate(gEver, gEverGrown, kernel);

        using Mat missing = new Mat();
        using Mat extra = new Mat();
        Cv2.Subtract(gAlways, tInkGrown, missing);     // ink that should be there and is not
        Cv2.Subtract(tInk, gEverGrown, extra);         // ink that is there and should not be

        // The FINE traces are held to a tolerance of one pixel whatever region they fall in. The region's
        // tolerance closes a gap of twice itself, and a fine trace that happens to run through a text box
        // (tolerance 2) would have its 5 px break closed and never seen. The thick print keeps the region's
        // tolerance; only the ink one to three pixels wide is read tight.
        if (tol > 1)
        {
            using Mat gThin = new Mat(golden.InkThin, gRect);
            using Mat tight = Cv2.GetStructuringElement(MorphShapes.Cross, new Size(3, 3));
            using Mat tInkTight = new Mat();
            using Mat missingThin = new Mat();
            Cv2.Dilate(tInk, tInkTight, tight);
            Cv2.Subtract(gThin, tInkTight, missingThin);
            Cv2.BitwiseOr(missing, missingThin, missing);
        }

        // Only inside the shape. What lies in the box but outside the shape belongs to another region or to
        // the blank film, and is judged there.
        Cv2.BitwiseAnd(missing, zone, missing);
        Cv2.BitwiseAnd(extra, zone, extra);

        result.MissingPx = Cv2.CountNonZero(missing);
        result.ExtraPx = Cv2.CountNonZero(extra);

        // Against every ink pixel of the golden, not against the core: the core is eroded on purpose and
        // weighing a whole print against it would read as half again as much ink on a perfect film.
        using Mat gInkZone = new Mat();
        using Mat tInkZone = new Mat();
        Cv2.BitwiseAnd(gEver, zone, gInkZone);
        Cv2.BitwiseAnd(tInk, zone, tInkZone);
        int goldenInk = Cv2.CountNonZero(gInkZone);
        int filmInk = Cv2.CountNonZero(tInkZone);
        result.InkRatio = goldenInk > 32 ? filmInk / (double)goldenInk : 1.0;

        // ---- 4. group what is left and name it
        Collect(result, missing, gEver, gRect, limits, model.PixelSizeMm, true);
        Collect(result, extra, gEver, gRect, limits, model.PixelSizeMm, false);

        Judge(result, limits, goldenInk);
        return result;
    }

    /// <summary>
    /// Blobs of one mask, filtered by size and named by what they do to the print around them.
    ///
    /// A CUT or a BRIDGE is let through a far smaller filter than a spot is, and that is on purpose: the size
    /// limit is there to throw dust away, and dust does not cut a trace in two. A break that leaves only a
    /// handful of pixels after the tolerance is still an open circuit.
    /// </summary>
    private static void Collect(RoiResult result, Mat mask, Mat goldenInk, Rect origin,
                                RoiLimits limits, double pixelMm, bool isMissing)
    {
        using Mat labels = new Mat();
        using Mat stats = new Mat();
        using Mat centroids = new Mat();
        int count = Cv2.ConnectedComponentsWithStats(mask, labels, stats, centroids,
                                                     PixelConnectivity.Connectivity8, MatType.CV_32S);
        if (count <= 1) return;

        int severeFloor = limits.CheckOpenShort ? Math.Max(3, limits.MinDefectAreaPx / 6) : limits.MinDefectAreaPx;

        for (int i = 1; i < count; i++)
        {
            // stats columns: 0 left, 1 top, 2 width, 3 height, 4 area
            int left = stats.At<int>(i, 0);
            int top = stats.At<int>(i, 1);
            int w = stats.At<int>(i, 2);
            int h = stats.At<int>(i, 3);
            int area = stats.At<int>(i, 4);

            if (area < Math.Min(severeFloor, limits.MinDefectAreaPx)) continue;

            // How thick the blob really is, rather than how big the box around it is: a hair lying diagonally
            // fills a large box and is still one pixel thick. Measured on the blob alone, so a sweep over the
            // whole film does not pay for a distance map of the whole film.
            double thick;
            byte[] pixels = new byte[w * h];
            using (Mat own = new Mat())
            using (Mat labelBox = new Mat(labels, new Rect(left, top, w, h)))
            using (Mat dist = new Mat())
            {
                Cv2.InRange(labelBox, new Scalar(i), new Scalar(i), own);
                // own is used again just below: copy from it, or from a continuous copy of it, never dispose it here
                if (own.IsContinuous())
                    System.Runtime.InteropServices.Marshal.Copy(own.Data, pixels, 0, pixels.Length);
                else
                    using (Mat flat = own.Clone())
                        System.Runtime.InteropServices.Marshal.Copy(flat.Data, pixels, 0, pixels.Length);
                Cv2.DistanceTransform(own, dist, DistanceTypes.L2, DistanceTransformMasks.Mask3);
                Cv2.MinMaxLoc(dist, out double _, out double farthest);
                thick = farthest * 2;
            }

            DefectCode code = isMissing ? DefectCode.Void : DefectCode.Spot;
            if (limits.CheckOpenShort)
            {
                int margin = Math.Max(6, Tolerance(limits) + 4);
                Rect window = new Rect(left - margin, top - margin, w + 2 * margin, h + 2 * margin);
                if (PrintAligner.Clamp(ref window, mask.Size()))
                {
                    using Mat blob = new Mat();
                    using Mat labelWindow = new Mat(labels, window);
                    Cv2.InRange(labelWindow, new Scalar(i), new Scalar(i), blob);
                    using Mat inkWindow = new Mat(goldenInk, window);

                    if (isMissing)
                    {
                        code = Cuts(inkWindow, blob) switch
                        {
                            CutKind.Cut => DefectCode.Open,
                            CutKind.Gone => DefectCode.Missing,
                            _ => DefectCode.Void
                        };
                    }
                    else if (Joins(inkWindow, blob, Tolerance(limits))) code = DefectCode.Short;
                }
            }

            bool severe = code == DefectCode.Open || code == DefectCode.Short;
            if (!severe && (area < limits.MinDefectAreaPx || thick < limits.MinDefectThicknessPx)) continue;
            if (severe && area < severeFloor) continue;

            result.Defects.Add(new Defect
            {
                Code = code,
                RoiName = result.RoiName,
                X = origin.X + left,
                Y = origin.Y + top,
                Width = w,
                Height = h,
                AreaPx = area,
                ThicknessPx = (int)Math.Round(thick),
                AreaMm2 = area * pixelMm * pixelMm,
                SizeMm = Math.Max(w, h) * pixelMm,
                Pixels = pixels
            });

            if (area > result.WorstDefectPx) result.WorstDefectPx = area;
        }
    }

    private enum CutKind { Dent, Cut, Gone }

    /// <summary>
    /// Does this missing piece BREAK the print, take a whole piece of it AWAY, or only dent it? The golden ink
    /// around it is counted in pieces, then counted again with the missing part taken out: more pieces than
    /// before means the ink was cut in two (an open on a printed circuit), fewer means a piece is gone
    /// entirely (a dot, a letter), the same number means a dent.
    /// </summary>
    private static CutKind Cuts(Mat goldenInk, Mat blob)
    {
        using Mat labels = new Mat();
        int before = Cv2.ConnectedComponents(goldenInk, labels, PixelConnectivity.Connectivity8);

        using Mat rest = new Mat();
        Cv2.Subtract(goldenInk, blob, rest);
        int after = Cv2.ConnectedComponents(rest, labels, PixelConnectivity.Connectivity8);

        if (after > before) return CutKind.Cut;
        if (after < before) return CutKind.Gone;
        return CutKind.Dent;
    }

    /// <summary>
    /// Does this extra ink JOIN two things the golden keeps apart? The golden ink around it is labelled and
    /// the labels under the blob are counted: two different ones means a bridge.
    /// </summary>
    private static bool Joins(Mat goldenInk, Mat blob, int tolerancePx)
    {
        using Mat labels = new Mat();
        int count = Cv2.ConnectedComponents(goldenInk, labels, PixelConnectivity.Connectivity8);
        if (count <= 2) return false;                       // background plus at most one piece of ink

        // The blob was cut back by the tolerance when it was found - the golden's own ink was grown by that
        // much - so it has to be grown by a shade more than the tolerance to touch the ink it bridges again.
        int reachPx = tolerancePx + 1;
        using Mat reach = new Mat();
        using Mat kernel = Cv2.GetStructuringElement(MorphShapes.Ellipse, new Size(2 * reachPx + 1, 2 * reachPx + 1));
        Cv2.Dilate(blob, reach, kernel);

        HashSet<int> touched = new();
        for (int y = 0; y < reach.Rows; y++)
        {
            for (int x = 0; x < reach.Cols; x++)
            {
                if (reach.At<byte>(y, x) == 0) continue;
                int label = labels.At<int>(y, x);
                if (label <= 0) continue;
                touched.Add(label);
                if (touched.Count >= 2) return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Ink anywhere on the film that no region looks at. The regions cover the print; the film between them
    /// is where a splash, a hair or a fingerprint of ink lands, and nothing else would see it. Only EXTRA ink
    /// can exist there - the golden has none to go missing - so it is one subtraction over the whole film
    /// with the regions blanked out, and every blob left is a spot.
    /// </summary>
    private static RoiResult SweepBackground(GoldenTemplate golden, Mat aligned, List<PrintRoi> regions, PrintModel model)
    {
        RoiLimits limits = model.BackgroundLimits ?? model.Defaults;
        RoiResult result = new RoiResult
        {
            RoiId = "background",
            RoiName = "Background",
            X = 0,
            Y = 0,
            Width = golden.Width,
            Height = golden.Height,
            MatchScore = 1,
            InkRatio = 1
        };

        using Mat film = Normalise(aligned, golden.Gray);
        using Mat tInk = golden.Mask(film);

        int tol = Tolerance(limits);
        using Mat kernel = Cv2.GetStructuringElement(MorphShapes.Ellipse, new Size(2 * tol + 1, 2 * tol + 1));
        using Mat grown = new Mat();
        Cv2.Dilate(golden.InkEver, grown, kernel);

        using Mat extra = new Mat();
        Cv2.Subtract(tInk, grown, extra);

        // Everything a region owns is that region's business; the sweep looks only where the map is 0.
        if (model.RegionMap is Mat map && !map.Empty() && map.Size() == extra.Size())
        {
            using Mat owned = new Mat();
            Cv2.InRange(map, new Scalar(1), new Scalar(65535), owned);
            extra.SetTo(Scalar.Black, owned);
        }
        else
        {
            foreach (PrintRoi roi in regions) Cv2.Rectangle(extra, roi.Rect, Scalar.Black, -1);
        }

        result.ExtraPx = Cv2.CountNonZero(extra);
        Collect(result, extra, golden.InkEver, new Rect(0, 0, golden.Width, golden.Height), limits, model.PixelSizeMm, false);

        if (result.Defects.Count == 0)
        {
            result.Pass = true;
            return result;
        }

        Defect worst = result.Defects.OrderByDescending(d => Weight(d.Code)).ThenByDescending(d => d.AreaPx).First();
        result.Pass = false;
        result.Code = worst.Code;
        result.Reason = result.Defects.Count == 1
            ? $"{worst.Text.ToLowerInvariant()} on the blank film, {worst.AreaPx} px ({worst.SizeMm:0.00} mm)"
            : $"{result.Defects.Count} spots on the blank film, worst {worst.AreaPx} px ({worst.SizeMm:0.00} mm)";
        return result;
    }

    /// <summary>
    /// Regions overlap where a trace runs into a pad, and a defect on the overlap is found by both. It is one
    /// defect: the later region's copy is dropped, and a region left with nothing goes back to PASS.
    /// </summary>
    private static void DropDuplicates(InspectionResult result)
    {
        List<Defect> seen = new();
        foreach (RoiResult roi in result.Rois)
        {
            roi.Defects.RemoveAll(d =>
            {
                bool twin = seen.Any(s => s.Code == d.Code
                                          && Math.Abs(s.CentreX - d.CentreX) <= 4
                                          && Math.Abs(s.CentreY - d.CentreY) <= 4);
                if (!twin) seen.Add(d);
                return twin;
            });

            if (roi.Defects.Count == 0 && !roi.Pass
                && roi.Code != DefectCode.NoMatch && roi.Code != DefectCode.InkLow && roi.Code != DefectCode.InkHigh
                && roi.Code != DefectCode.NotFound)
            {
                roi.Pass = true;
                roi.Code = DefectCode.None;
                roi.Reason = "";
                roi.WorstDefectPx = 0;
            }
        }
    }

    /// <summary>PASS or FAIL, and the one sentence that says why.</summary>
    private static void Judge(RoiResult result, RoiLimits limits, int goldenInk)
    {
        if (result.MatchScore < limits.MatchScoreMin)
        {
            result.Pass = false;
            result.Code = DefectCode.NoMatch;
            result.Reason = $"does not look like the golden ({result.MatchScore:0.00} against {limits.MatchScoreMin:0.00})";
            return;
        }

        if (goldenInk > 32)
        {
            if (result.InkRatio < limits.InkRatioMin)
            {
                result.Pass = false;
                result.Code = DefectCode.InkLow;
                result.Reason = $"faded print, {result.InkRatio:0.00} of the golden ink";
                return;
            }
            if (result.InkRatio > limits.InkRatioMax)
            {
                result.Pass = false;
                result.Code = DefectCode.InkHigh;
                result.Reason = $"heavy print, {result.InkRatio:0.00} of the golden ink";
                return;
            }
        }

        if (result.Defects.Count == 0)
        {
            result.Pass = true;
            result.Code = DefectCode.None;
            result.Reason = "";
            return;
        }

        Defect worst = result.Defects
            .OrderByDescending(d => Weight(d.Code))
            .ThenByDescending(d => d.AreaPx)
            .First();

        result.Pass = false;
        result.Code = worst.Code;
        result.Reason = result.Defects.Count == 1
            ? $"{worst.Text.ToLowerInvariant()}, {worst.AreaPx} px ({worst.SizeMm:0.00} mm)"
            : $"{result.Defects.Count} defects, worst {worst.Text.ToLowerInvariant()} {worst.AreaPx} px ({worst.SizeMm:0.00} mm)";
    }

    private static int Weight(DefectCode code) => code switch
    {
        DefectCode.Open => 4,
        DefectCode.Short => 4,
        DefectCode.Missing => 3,
        DefectCode.Void => 2,
        DefectCode.Spot => 1,
        _ => 0
    };

    // ------------------------------------------------------------------ small helpers

    /// <summary>
    /// The film carried into the golden's own brightness and contrast, so a lamp that has aged or a film that
    /// is a shade darker does not move every ink edge at once.
    /// </summary>
    private static Mat Normalise(Mat film, Mat golden)
    {
        Cv2.MeanStdDev(film, out Scalar fm, out Scalar fs);
        Cv2.MeanStdDev(golden, out Scalar gm, out Scalar gs);

        Mat dst = new Mat();
        if (fs.Val0 < 1.0 || gs.Val0 < 1.0)
        {
            film.CopyTo(dst);
            return dst;
        }

        double alpha = gs.Val0 / fs.Val0;
        alpha = Math.Clamp(alpha, 0.5, 2.0);
        double beta = gm.Val0 - alpha * fm.Val0;
        film.ConvertTo(dst, MatType.CV_8UC1, alpha, beta);
        return dst;
    }

    /// <summary>
    /// How much two pictures look alike INSIDE a shape, -1 .. 1. A shape with no pattern in the golden reads
    /// 1 (nothing to disagree with); a golden with pattern against a flat film reads 0 (nothing printed).
    /// </summary>
    private static double MaskedCorrelation(Mat a, Mat b, Mat mask)
    {
        if (a.Size() != b.Size() || a.Empty()) return 0;

        Cv2.MeanStdDev(a, out Scalar ma, out Scalar sa, mask);
        Cv2.MeanStdDev(b, out Scalar mb, out Scalar sb, mask);
        if (sa.Val0 < MinMatchContrast) return 1.0;
        if (sb.Val0 < 1.0) return 0.0;

        using Mat af = new Mat();
        using Mat bf = new Mat();
        a.ConvertTo(af, MatType.CV_32FC1, 1, -ma.Val0);
        b.ConvertTo(bf, MatType.CV_32FC1, 1, -mb.Val0);
        using Mat product = af.Mul(bf);
        double covariance = Cv2.Mean(product, mask).Val0;
        return Math.Clamp(covariance / (sa.Val0 * sb.Val0), -1, 1);
    }

    /// <summary>How much two pictures of the same size look alike, -1 .. 1.</summary>
    private static double Correlation(Mat a, Mat b)
    {
        if (a.Size() != b.Size() || a.Empty()) return 0;
        using Mat map = new Mat();
        Cv2.MatchTemplate(b, a, map, TemplateMatchModes.CCoeffNormed);
        Cv2.MinMaxLoc(map, out double _, out double max);
        return max;
    }

    /// <summary>
    /// Keeps the golden rectangle and the shifted film rectangle the same size while pulling both inside the
    /// picture, so the two can be compared pixel against pixel.
    /// </summary>
    private static bool Pair(ref Rect golden, ref Rect film, Size size)
    {
        int cutLeft = Math.Max(0, -film.X);
        int cutTop = Math.Max(0, -film.Y);
        int cutRight = Math.Max(0, film.X + film.Width - size.Width);
        int cutBottom = Math.Max(0, film.Y + film.Height - size.Height);

        int w = film.Width - cutLeft - cutRight;
        int h = film.Height - cutTop - cutBottom;
        if (w < 16 || h < 16) return false;

        golden = new Rect(golden.X + cutLeft, golden.Y + cutTop, w, h);
        film = new Rect(film.X + cutLeft, film.Y + cutTop, w, h);
        return true;
    }
}
