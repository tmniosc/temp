using System;
using System.Collections.Generic;
using System.Linq;
using OpenCvSharp;

namespace FilmVision.Inspection;

/// <summary>Where the golden sits in the frame.</summary>
public sealed class AlignResult
{
    public bool Found { get; set; }
    public Transform2D GoldenToFrame { get; set; } = Transform2D.Identity();
    /// <summary>Median of the anchor scores, 0 .. 1.</summary>
    public double Score { get; set; }
    public int Tried { get; set; }
    public int Used { get; set; }
    /// <summary>True when the fine pass carried the map; false when only the coarse pass found the film.</summary>
    public bool Fine { get; set; }
    public string Message { get; set; } = "";
}

/// <summary>
/// Finds the film in the frame before anything is compared.
///
/// It is done with ANCHORS, the way a commercial aligner does it: a dozen pieces of the golden that carry
/// enough pattern to be recognised are searched for in the frame, and the map is fitted through the ones that
/// were found. That is what makes it survive a defect - a torn or smeared anchor simply drops out of the fit -
/// where a single whole-picture correlation would be dragged off by it.
///
/// Two passes: a coarse one on a small copy, which may find the film anywhere in the frame, and a fine one at
/// full resolution in a small window around the coarse answer, read to a fraction of a pixel. With six anchors
/// or more the fit is a full affine, so the film is allowed to be stretched differently along and across - it
/// is a flexible film on a moving web, and it is.
/// </summary>
public static class PrintAligner
{
    /// <summary>Width the coarse pass works at.</summary>
    public const int CoarseWidth = 1200;

    /// <summary>Anchor grid of the coarse pass.</summary>
    private const int Grid = 4;

    /// <summary>Patch size of the coarse pass, in pixels of the small copy.</summary>
    private const int CoarsePatch = 80;

    /// <summary>Patch size of the fine pass, in full-resolution pixels.</summary>
    private const int FinePatch = 128;

    /// <summary>How far the fine pass may move an anchor from where the coarse pass put it.</summary>
    private const int FineSearch = 24;

    /// <summary>An anchor below this is not believed by the coarse pass.</summary>
    private const double MinAnchorScore = 0.35;

    /// <summary>The fine pass is stricter: it is reading a fraction of a pixel off the match.</summary>
    private const double MinFineScore = 0.50;

    /// <summary>A patch flatter than this carries nothing to recognise.</summary>
    private const double MinAnchorContrast = 6.0;

    /// <summary>Two anchors closer together than this cannot say what the turn is.</summary>
    private const double MinAnchorSpacing = 80;

    /// <summary>Size of the patch that stands in for a big region when it is pulled back.</summary>
    private const int LocalPatch = 256;

    public static AlignResult Align(Mat goldenGray, Mat frameGray)
    {
        AlignResult result = new AlignResult();
        if (goldenGray.Empty() || frameGray.Empty())
        {
            result.Message = "No picture";
            return result;
        }

        double k = Math.Min(1.0, CoarseWidth / (double)goldenGray.Width);
        using Mat goldenSmall = Reduce(goldenGray, k);
        using Mat frameSmall = Reduce(frameGray, k);

        List<Point2d> from = new();
        List<Point2d> to = new();
        List<double> scores = new();

        foreach (Rect patch in ChooseAnchors(goldenSmall))
        {
            result.Tried++;
            using Mat templ = new Mat(goldenSmall, patch);
            if (!Match(frameSmall, templ, out Point2d found, out double score, out bool _)) continue;
            if (score < MinAnchorScore) continue;

            from.Add(new Point2d(patch.X + patch.Width * 0.5, patch.Y + patch.Height * 0.5));
            to.Add(new Point2d(found.X + patch.Width * 0.5, found.Y + patch.Height * 0.5));
            scores.Add(score);
        }

        if (from.Count < 2)
        {
            result.Message = $"The film was not recognised ({from.Count} of {result.Tried} anchors found)";
            return result;
        }

        // The coarse pass has to put the fine windows near the truth, and the film can come in turned, so it
        // has to find the turn too. It is read off the anchors in PAIRS: the line between two anchors on the
        // golden and the line between the same two on the film differ by exactly the turn, whatever the film
        // has been shifted by. The MIDDLE of all those pairs is taken rather than a fit through them, because
        // this print REPEATS - rows of identical pads - and a small patch can honestly match the pad next
        // door; an anchor that jumped a repeat spoils the pairs it is in and leaves the other hundred alone.
        Transform2D coarse = CoarseSimilarity(from, to);
        Transform2D full = new Transform2D
        {
            A = coarse.A, B = coarse.B, Tx = coarse.Tx / k,
            C = coarse.C, D = coarse.D, Ty = coarse.Ty / k
        };

        AlignResult fine = Refine(goldenGray, frameGray, full);
        if (fine.Found)
        {
            // A second pass, on the film already straightened. Template matching reads a turned patch a
            // little off - the patch itself is not turned, so its best place is a compromise - and on a film
            // that came in two degrees over that is about a pixel at the far corner. Once the film has been
            // straightened there is no turn left to bias it, and what the second pass finds is the last
            // fraction of a pixel. Measured: 1.0 px down to under 0.2 px at 2.5 degrees.
            using Mat straight = WarpToGolden(frameGray, fine.GoldenToFrame, goldenGray.Size(), true);
            AlignResult second = Refine(goldenGray, straight, Transform2D.Identity());
            if (second.Found)
            {
                fine.GoldenToFrame = Transform2D.Compose(fine.GoldenToFrame, second.GoldenToFrame);
                fine.Score = second.Score;
                fine.Used = second.Used;
                fine.Message = "Straightened and measured again: " + second.Message;
            }
            return fine;
        }

        result.Found = true;
        result.Fine = false;
        result.GoldenToFrame = full;
        result.Used = from.Count;
        result.Score = Median(scores);
        result.Message = "Coarse alignment only - the fine pass found too few anchors";
        return result;
    }

    /// <summary>Second pass: the same anchors at full resolution, in a small window, read to a fraction of a pixel.</summary>
    private static AlignResult Refine(Mat goldenGray, Mat frameGray, Transform2D coarse)
    {
        AlignResult result = new AlignResult();
        List<Point2d> from = new();
        List<Point2d> to = new();
        List<double> scores = new();

        // The patch has to leave room for its search window inside the picture, or the anchors at the edge
        // are searched for in a window that is cut short - and a match that lands against the cut edge is
        // pinned there, not found there.
        int patchSize = Math.Max(48, Math.Min(FinePatch, Math.Min(goldenGray.Width, goldenGray.Height) / 6));

        foreach (Rect patch in ChooseAnchors(goldenGray, patchSize))
        {
            int halfX = patch.Width / 2;
            int halfY = patch.Height / 2;
            Point2d centre = new Point2d(patch.X + halfX, patch.Y + halfY);
            Point2d expect = coarse.ToPixel(centre.X, centre.Y);

            Rect window = new Rect((int)Math.Round(expect.X) - halfX - FineSearch,
                                   (int)Math.Round(expect.Y) - halfY - FineSearch,
                                   patch.Width + 2 * FineSearch,
                                   patch.Height + 2 * FineSearch);
            if (!Clamp(ref window, frameGray.Size())
                || window.Width < patch.Width + FineSearch || window.Height < patch.Height + FineSearch)
                continue;

            result.Tried++;
            using Mat templ = new Mat(goldenGray, patch);
            using Mat area = new Mat(frameGray, window);
            if (!Match(area, templ, out Point2d found, out double score, out bool pinned)) continue;
            if (score < MinFineScore || pinned) continue;

            from.Add(centre);
            to.Add(new Point2d(window.X + found.X + halfX, window.Y + found.Y + halfY));
            scores.Add(score);
        }

        if (from.Count < 3) return result;

        bool affine = from.Count >= 6;
        result.Found = true;
        result.Fine = true;
        result.GoldenToFrame = FitWithOutliersRemoved(from, to, affine, out int used, out double residual);
        result.Used = used;
        result.Score = Median(scores);
        result.Message = $"{(affine ? "Affine" : "Similarity")} fit through {used} of {from.Count} anchors, {residual:0.00} px apart";
        return result;
    }

    // ------------------------------------------------------------------ the film in golden coordinates

    /// <summary>
    /// The frame redrawn as if the film had been lying exactly where the golden lies, so that every region of
    /// the model can simply be cut out of it. Outside the film the background colour is written, which reads
    /// as missing print rather than as a defect of unknown colour.
    /// </summary>
    public static Mat WarpToGolden(Mat frameGray, Transform2D goldenToFrame, Size goldenSize, bool inkIsDark)
    {
        // Linear, so that the film lands where it really is to a fraction of a pixel; nearest was tried and
        // it DROPS a two-pixel trace outright when it samples between two rows, which reads as a break that
        // is not there. The smoothing linear brings with it is taken out in the comparison, where the golden
        // is softened by exactly the same amount before either ink mask is made.
        Mat dst = new Mat();
        using Mat m = goldenToFrame.ToWarpMatrix();
        Cv2.WarpAffine(frameGray, dst, m, goldenSize,
                       InterpolationFlags.Linear | InterpolationFlags.WarpInverseMap,
                       BorderTypes.Constant, new Scalar(inkIsDark ? 255 : 0));
        return dst;
    }

    /// <summary>
    /// How far one region of the film still sits from the golden after the whole film was aligned. The film
    /// stretches, so a region 200 mm away from the anchors that fitted best can be a pixel or two out; taking
    /// that out here is what lets the comparison stay tight.
    /// </summary>
    public static bool LocalShift(Mat goldenGray, Mat alignedGray, Rect roi, int search,
                                  out Point2d shift, out double score)
    {
        shift = new Point2d(0, 0);
        score = 0;

        Rect inner = roi;
        if (!Clamp(ref inner, goldenGray.Size()) || inner.Width < 16 || inner.Height < 16) return false;

        // A region of a thousand pixels is not matched whole: its best-patterned patch of LocalPatch px stands
        // in for it. The shift is the same and the match is fifty times cheaper.
        if (inner.Width > LocalPatch * 5 / 4 || inner.Height > LocalPatch * 5 / 4)
            inner = BestPatch(goldenGray, inner, LocalPatch);

        Rect window = new Rect(inner.X - search, inner.Y - search,
                               inner.Width + 2 * search, inner.Height + 2 * search);
        if (!Clamp(ref window, alignedGray.Size())) return false;
        if (window.Width <= inner.Width || window.Height <= inner.Height) return false;

        using Mat templ = new Mat(goldenGray, inner);
        using Mat area = new Mat(alignedGray, window);
        if (!Match(area, templ, out Point2d found, out score, out bool _)) return false;

        shift = new Point2d(window.X + found.X - inner.X, window.Y + found.Y - inner.Y);
        return true;
    }

    /// <summary>Of the middle and the four quarters of a region, the patch with the most pattern in it.</summary>
    private static Rect BestPatch(Mat gray, Rect region, int size)
    {
        int w = Math.Min(size, region.Width);
        int h = Math.Min(size, region.Height);
        Rect best = region;
        double bestContrast = -1;

        foreach ((double fx, double fy) in new[] { (0.5, 0.5), (0.25, 0.25), (0.75, 0.25), (0.25, 0.75), (0.75, 0.75) })
        {
            Rect candidate = new Rect((int)(region.X + fx * region.Width - w / 2.0),
                                      (int)(region.Y + fy * region.Height - h / 2.0), w, h);
            if (!Clamp(ref candidate, gray.Size())) continue;
            using Mat area = new Mat(gray, candidate);
            Cv2.MeanStdDev(area, out Scalar _, out Scalar sd);
            if (sd.Val0 > bestContrast)
            {
                bestContrast = sd.Val0;
                best = candidate;
            }
        }
        return best;
    }

    // ------------------------------------------------------------------ pieces

    private static Mat Reduce(Mat src, double k)
    {
        if (k >= 0.999) return src.Clone();
        Mat dst = new Mat();
        Cv2.Resize(src, dst, new Size(0, 0), k, k, InterpolationFlags.Area);
        return dst;
    }

    /// <summary>
    /// A grid of patches over the picture, the ones with the most pattern first. A blank corner of film has
    /// nothing to recognise and would match everywhere, so it is left out.
    /// </summary>
    private static List<Rect> ChooseAnchors(Mat gray, int patchSize = CoarsePatch)
    {
        List<(double Contrast, Rect Patch)> found = new();
        double aspect = Math.Sqrt(gray.Width / (double)Math.Max(1, gray.Height));
        int gridX = Math.Clamp((int)Math.Round(Grid * aspect), 3, 8);
        int gridY = Math.Clamp((int)Math.Round(Grid / aspect), 3, 8);
        int cellW = gray.Width / gridX;
        int cellH = gray.Height / gridY;
        if (cellW <= patchSize || cellH <= patchSize)
        {
            patchSize = Math.Max(24, Math.Min(cellW, cellH) - 4);
        }

        for (int gy = 0; gy < gridY; gy++)
        {
            for (int gx = 0; gx < gridX; gx++)
            {
                Rect patch = new Rect(gx * cellW + (cellW - patchSize) / 2,
                                      gy * cellH + (cellH - patchSize) / 2,
                                      patchSize, patchSize);
                if (!Clamp(ref patch, gray.Size()) || patch.Width < 24 || patch.Height < 24) continue;

                using Mat area = new Mat(gray, patch);
                Cv2.MeanStdDev(area, out Scalar _, out Scalar sd);
                if (sd.Val0 < MinAnchorContrast) continue;
                found.Add((sd.Val0, patch));
            }
        }

        return found.OrderByDescending(f => f.Contrast).Select(f => f.Patch).ToList();
    }

    /// <summary>
    /// Where the template sits in the picture, to a fraction of a pixel. <paramref name="pinned"/> says the
    /// best place found was hard against the edge of the search area, which means the real one may well be
    /// outside it - such a match is a guess and is not used.
    /// </summary>
    private static bool Match(Mat image, Mat templ, out Point2d where, out double score, out bool pinned)
    {
        where = new Point2d(0, 0);
        score = 0;
        pinned = false;
        if (image.Width < templ.Width || image.Height < templ.Height) return false;

        using Mat map = new Mat();
        Cv2.MatchTemplate(image, templ, map, TemplateMatchModes.CCoeffNormed);
        Cv2.MinMaxLoc(map, out double _, out double max, out Point _, out Point maxLoc);

        score = max;
        pinned = map.Cols > 2 && map.Rows > 2
                 && (maxLoc.X == 0 || maxLoc.Y == 0 || maxLoc.X == map.Cols - 1 || maxLoc.Y == map.Rows - 1);
        where = new Point2d(maxLoc.X + SubPixel(map, maxLoc, true),
                            maxLoc.Y + SubPixel(map, maxLoc, false));
        return true;
    }

    /// <summary>A parabola through the peak and its two neighbours: where the real top lies.</summary>
    private static double SubPixel(Mat map, Point peak, bool horizontal)
    {
        int x = peak.X, y = peak.Y;
        int limit = horizontal ? map.Cols : map.Rows;
        int at = horizontal ? x : y;
        if (at <= 0 || at >= limit - 1) return 0;

        float left = horizontal ? map.At<float>(y, x - 1) : map.At<float>(y - 1, x);
        float mid = map.At<float>(y, x);
        float right = horizontal ? map.At<float>(y, x + 1) : map.At<float>(y + 1, x);

        double den = left - 2 * mid + right;
        if (Math.Abs(den) < 1e-9) return 0;
        double d = 0.5 * (left - right) / den;
        return Math.Abs(d) > 1 ? 0 : d;
    }

    /// <summary>
    /// Fit, throw out the anchors that disagree with the fit, fit again - three times over. One anchor that
    /// landed on a defect, or on a piece of pattern that repeats, would otherwise drag the whole map with it,
    /// and on a film that shows as a scale that is a per cent out, which is several pixels at the far edge.
    /// </summary>
    private static Transform2D FitWithOutliersRemoved(List<Point2d> from, List<Point2d> to, bool affine,
                                                      out int used, out double residual)
    {
        List<Point2d> keepFrom = new(from);
        List<Point2d> keepTo = new(to);
        Transform2D t = Fit(keepFrom, keepTo, affine);
        residual = 0;

        for (int pass = 0; pass < 3; pass++)
        {
            List<double> residuals = new();
            for (int i = 0; i < keepFrom.Count; i++)
            {
                Point2d p = t.ToPixel(keepFrom[i].X, keepFrom[i].Y);
                residuals.Add(Math.Sqrt(Sq(p.X - keepTo[i].X) + Sq(p.Y - keepTo[i].Y)));
            }
            residual = Median(residuals);
            if (keepFrom.Count <= 3) break;

            double limit = Math.Max(0.8, residual * 2.0);
            List<Point2d> nextFrom = new();
            List<Point2d> nextTo = new();
            for (int i = 0; i < keepFrom.Count; i++)
            {
                if (residuals[i] > limit) continue;
                nextFrom.Add(keepFrom[i]);
                nextTo.Add(keepTo[i]);
            }

            if (nextFrom.Count < 3 || nextFrom.Count == keepFrom.Count) break;
            keepFrom = nextFrom;
            keepTo = nextTo;
            t = Fit(keepFrom, keepTo, affine);
        }

        used = keepFrom.Count;
        return t;
    }

    private static Transform2D Fit(List<Point2d> from, List<Point2d> to, bool affine) =>
        affine && from.Count >= 6 ? Transform2D.FitAffine(from, to) : Transform2D.FitSimilarity(from, to);

    /// <summary>
    /// Turn, scale and shift taken as the middle of what every PAIR of anchors says, which stands up to a
    /// third of the anchors being wrong. Pairs that sit close together are left out - two points 20 px apart
    /// cannot say what the turn is.
    /// </summary>
    private static Transform2D CoarseSimilarity(List<Point2d> from, List<Point2d> to)
    {
        List<double> angles = new();
        List<double> scales = new();

        for (int i = 0; i < from.Count; i++)
        {
            for (int j = i + 1; j < from.Count; j++)
            {
                double fx = from[j].X - from[i].X, fy = from[j].Y - from[i].Y;
                double tx = to[j].X - to[i].X, ty = to[j].Y - to[i].Y;
                double fl = Math.Sqrt(fx * fx + fy * fy);
                double tl = Math.Sqrt(tx * tx + ty * ty);
                if (fl < MinAnchorSpacing || tl < 1) continue;

                double turn = Math.Atan2(ty, tx) - Math.Atan2(fy, fx);
                while (turn > Math.PI) turn -= 2 * Math.PI;
                while (turn < -Math.PI) turn += 2 * Math.PI;
                angles.Add(turn);
                scales.Add(tl / fl);
            }
        }

        double angle = angles.Count > 0 ? Median(angles) : 0;
        double scale = scales.Count > 0 ? Math.Clamp(Median(scales), 0.9, 1.1) : 1;

        Transform2D t = new Transform2D
        {
            A = scale * Math.Cos(angle),
            B = -scale * Math.Sin(angle),
            C = scale * Math.Sin(angle),
            D = scale * Math.Cos(angle)
        };

        List<double> dx = new();
        List<double> dy = new();
        for (int i = 0; i < from.Count; i++)
        {
            dx.Add(to[i].X - (t.A * from[i].X + t.B * from[i].Y));
            dy.Add(to[i].Y - (t.C * from[i].X + t.D * from[i].Y));
        }
        t.Tx = Median(dx);
        t.Ty = Median(dy);
        return t;
    }

    private static double Sq(double v) => v * v;

    private static double Median(List<double> values)
    {
        if (values.Count == 0) return 0;
        List<double> sorted = values.OrderBy(v => v).ToList();
        return sorted[sorted.Count / 2];
    }

    /// <summary>Pulls a rectangle inside the picture; false when nothing is left of it.</summary>
    public static bool Clamp(ref Rect r, Size size)
    {
        int x1 = Math.Max(0, r.X);
        int y1 = Math.Max(0, r.Y);
        int x2 = Math.Min(size.Width, r.X + r.Width);
        int y2 = Math.Min(size.Height, r.Y + r.Height);
        if (x2 - x1 < 1 || y2 - y1 < 1) return false;
        r = new Rect(x1, y1, x2 - x1, y2 - y1);
        return true;
    }
}
