using System;
using System.Collections.Generic;
using System.Linq;
using FilmVision.Models;
using OpenCvSharp;

namespace FilmVision.Inspection;

/// <summary>
/// Draws the result on the picture the operator looks at. Everything is in golden-picture pixels, which is
/// also what the aligned film is drawn in, so nothing has to be mapped. Regions are drawn as their OUTLINE -
/// the edge of the shape in the label map - so a region on a "ZZZ" is a ZZZ-shaped line, not a box.
/// </summary>
public static class DefectOverlay
{
    private static readonly Scalar Pass = new Scalar(0, 170, 0);
    private static readonly Scalar Fail = new Scalar(0, 0, 230);
    private static readonly Scalar Off = new Scalar(130, 130, 130);
    private static readonly Scalar OpenColour = new Scalar(0, 0, 255);
    private static readonly Scalar ShortColour = new Scalar(190, 0, 190);
    private static readonly Scalar VoidColour = new Scalar(0, 200, 255);
    private static readonly Scalar SpotColour = new Scalar(0, 140, 255);
    private static readonly Scalar Picked = new Scalar(255, 255, 255);

    public static Scalar ColourFor(DefectCode code) => code switch
    {
        DefectCode.Open => OpenColour,
        DefectCode.Short => ShortColour,
        DefectCode.Void => VoidColour,
        DefectCode.Missing => OpenColour,
        DefectCode.Spot => SpotColour,
        _ => Fail
    };

    /// <summary>
    /// The aligned film at display size with the regions and everything found on it drawn over it.
    /// <paramref name="scale"/> is how much the picture was reduced for the screen.
    /// </summary>
    public static Mat Render(Mat alignedGray, InspectionResult result, double scale, bool showRegions,
                             string? pickedRoiId, Mat? regionMap, IEnumerable<PrintRoi>? rois)
    {
        Mat bgr = Reduced(alignedGray, scale);

        if (showRegions)
        {
            Dictionary<string, bool> verdicts = result.Rois.ToDictionary(r => r.RoiId, r => r.Pass);
            List<PrintRoi> list = rois?.ToList() ?? new List<PrintRoi>();
            DrawShapes(bgr, regionMap, list, scale, roi => roi.Id == pickedRoiId,
                       roi => verdicts.TryGetValue(roi.Id, out bool pass) ? (pass ? Pass : Fail) : Pass);
        }

        PaintDefects(bgr, result, scale);
        return bgr;
    }

    /// <summary>
    /// The golden with its regions, for the Model page: every region in its group's colour (G1, G2... alike
    /// regions in one colour), a region that failed on the last film in red, one drawn by hand in green; or, with
    /// <paramref name="byGroup"/> false, every region in a colour of its own. The picked region is white, and with
    /// <paramref name="pickedGroup"/> every region of that group.
    /// </summary>
    public static Mat RenderGolden(Mat goldenGray, IEnumerable<PrintRoi> rois, double scale, string? pickedRoiId, Mat? regionMap,
                                   bool byGroup = true, int pickedGroup = 0)
    {
        Mat bgr = Reduced(goldenGray, scale);
        DrawShapes(bgr, regionMap, rois.ToList(), scale, roi => roi.Id == pickedRoiId || (pickedGroup > 0 && roi.Group == pickedGroup),
                   roi => !roi.Enabled ? Off : roi.Last is { Pass: false } ? Fail : byGroup ? GroupColour(roi.Group) : RegionColour(roi.Label));
        return bgr;
    }

    /// <summary>A grey picture (the golden, or its ink mask) at display size, nothing drawn on it.</summary>
    public static Mat RenderPlain(Mat gray, double scale) => Reduced(gray, scale);

    /// <summary>The Learned mask's colours (BGR), the lab notes' check map (docs/vision_lab, Teach 4.2).</summary>
    public static readonly Scalar LearnedMust = new Scalar(255, 255, 255);      // the core of thick ink: must be printed
    public static readonly Scalar LearnedThick = new Scalar(154, 154, 154);     // thick ink kept round the core (#9a9a9a): must be printed
    public static readonly Scalar LearnedThin = new Scalar(111, 191, 63);       // InkThin (#3fbf6f): checked more strictly
    public static readonly Scalar LearnedRim = new Scalar(74, 200, 230);        // the thick ink's rim eroded off (#e6c84a)
    public static readonly Scalar LearnedSome = new Scalar(58, 137, 232);       // InkEver only (#e8893a): in some films
    public static readonly Scalar LearnedNone = new Scalar(0, 0, 0);

    /// <summary>
    /// What Teach learned, at display size, as the inspection uses it (the check map): InkAlways must be printed - its
    /// core white, the thick ink kept round the core grey, the fine traces (InkThin) green, checked more strictly; yellow
    /// the rim of thick ink eroded off and orange ink only some films had (both not judged); black where none had ink
    /// (extra ink there is a defect). The maps nest - core and InkThin in InkAlways in the certain ink in InkEver - so
    /// each screen pixel is the mix of the six by the share of its golden pixels in each: the picture a full-size colour
    /// image reduced would give, without making one. The core is cut as GoldenTemplate.RebuildMasks cuts it.
    /// </summary>
    public static Mat RenderLearned(GoldenTemplate golden, double scale)
    {
        Size full = golden.InkProb.Size();
        Size size = scale < 0.999 ? new Size(Math.Max(1, (int)Math.Round(full.Width * scale)), Math.Max(1, (int)Math.Round(full.Height * scale))) : full;

        Mat Share(Mat mask)
        {
            if (mask.Empty()) return new Mat(size, MatType.CV_32FC1, Scalar.All(0));
            // reduced while still 8 bit (the area average, a 255th's step), then made a share: a full-size float
            // picture of a 110 MP golden would be 440 MB a map
            using Mat m = new Mat();
            if (size == full) mask.CopyTo(m); else Cv2.Resize(mask, m, size, 0, 0, InterpolationFlags.Area);
            Mat f = new Mat();
            m.ConvertTo(f, MatType.CV_32FC1, 1.0 / 255);
            return f;
        }

        using Mat certainMask = new Mat();
        Cv2.Threshold(golden.InkProb, certainMask, golden.AlwaysLevel - 1, 255, ThresholdTypes.Binary);
        using Mat ever = Share(golden.InkEver);
        using Mat certain = Share(certainMask);
        using Mat always = Share(golden.InkAlways);
        using Mat thin = Share(golden.InkThin);
        using Mat coreMask = CoreOf(certainMask, golden.ThinCore);
        using Mat core = Share(coreMask);

        // nested shares into the six disjoint ones (the core lies in InkAlways and apart from InkThin)
        using Mat round = new Mat(); Cv2.Subtract(always, thin, round); Cv2.Subtract(round, core, round);
        using Mat rim = new Mat(); Cv2.Subtract(certain, always, rim);
        using Mat some = new Mat(); Cv2.Subtract(ever, certain, some);
        using Mat none = new Mat(); Cv2.Subtract(Scalar.All(1), ever, none);

        Mat[] channels = new Mat[3];
        for (int c = 0; c < 3; c++)
        {
            Mat ch = new Mat(size, MatType.CV_32FC1, Scalar.All(0));
            foreach ((Mat share, Scalar colour) in new[] { (core, LearnedMust), (round, LearnedThick), (thin, LearnedThin),
                                                            (rim, LearnedRim), (some, LearnedSome), (none, LearnedNone) })
                Cv2.ScaleAdd(share, colour[c], ch, ch);
            channels[c] = ch;
        }
        using Mat merged = new Mat();
        Cv2.Merge(channels, merged);
        foreach (Mat ch in channels) ch.Dispose();
        Mat coloured = new Mat();
        merged.ConvertTo(coloured, MatType.CV_8UC3);
        return coloured;
    }

    /// <summary>The core of the certain ink: deeper than thinCore from its edge (+ half a pixel, the distance counting to
    /// the centre of the nearest film pixel), as GoldenTemplate.RebuildMasks cuts it.</summary>
    private static Mat CoreOf(Mat certain, double thinCore)
    {
        using Mat distance = new Mat();
        Cv2.DistanceTransform(certain, distance, DistanceTypes.L2, DistanceTransformMasks.Mask3);
        Mat core = new Mat();
        Cv2.Threshold(distance, core, thinCore + 0.5, 255, ThresholdTypes.Binary);
        core.ConvertTo(core, MatType.CV_8UC1);
        return core;
    }

    /// <summary>
    /// Two films of one size over each other, at display size: the golden in cyan, the other in red. Where both are
    /// alike the picture is grey (white where both have bright ink); where they do not line up, a cyan or red rim.
    /// </summary>
    public static Mat RenderPair(Mat goldenGray, Mat otherGray, double scale)
    {
        using Mat a = Reduced1(goldenGray, scale);
        using Mat b = Reduced1(otherGray, scale);
        if (b.Size() != a.Size()) Cv2.Resize(b, b, a.Size());
        Mat bgr = new Mat();
        Cv2.Merge(new[] { a, a, b }, bgr);
        return bgr;
    }

    private static Mat Reduced1(Mat gray, double scale)
    {
        Mat small = new Mat();
        if (scale < 0.999) Cv2.Resize(gray, small, new Size(0, 0), scale, scale, InterpolationFlags.Area);
        else gray.CopyTo(small);
        return small;
    }

    /// <summary>A colour of its own for every region (the hue turned by the golden angle), so neighbours differ.</summary>
    public static Scalar RegionColour(int label)
    {
        double hue = (label * 0.618033988749895) % 1.0 * 180;              // OpenCV hue runs 0..180
        using Mat hsv = new Mat(1, 1, MatType.CV_8UC3, new Scalar(hue, 200, 255));
        using Mat bgr = new Mat();
        Cv2.CvtColor(hsv, bgr, ColorConversionCodes.HSV2BGR);
        Vec3b c = bgr.At<Vec3b>(0, 0);
        return new Scalar(c.Item0, c.Item1, c.Item2);
    }

    /// <summary>Colours that stay apart from each other and from the pass / fail ones, in BGR, for G1, G2...</summary>
    private static readonly Scalar[] GroupColours =
    {
        new(230, 140, 40), new(40, 190, 230), new(200, 80, 200), new(80, 200, 120), new(60, 120, 240),
        new(200, 200, 60), new(160, 100, 255), new(120, 220, 220), new(240, 90, 120), new(90, 160, 90),
    };

    /// <summary>The colour of a group on the golden; a region in no group (drawn by hand) is drawn as before.</summary>
    public static Scalar GroupColour(int group) => group <= 0 ? Pass : GroupColours[(group - 1) % GroupColours.Length];

    private static Mat Reduced(Mat gray, double scale)
    {
        Mat small = new Mat();
        if (scale < 0.999) Cv2.Resize(gray, small, new Size(0, 0), scale, scale, InterpolationFlags.Area);
        else small = gray.Clone();

        Mat bgr = new Mat();
        Cv2.CvtColor(small, bgr, ColorConversionCodes.GRAY2BGR);
        small.Dispose();
        return bgr;
    }

    /// <summary>
    /// The outline of every region: a pixel of the label map whose right or lower neighbour carries another
    /// number is on an edge. Done on the map reduced to the screen, so it costs the same whatever the number
    /// of regions. Without a map the boxes are drawn instead.
    /// </summary>
    private static void DrawShapes(Mat bgr, Mat? regionMap, List<PrintRoi> rois, double scale, Func<PrintRoi, bool> isPicked,
                                   Func<PrintRoi, Scalar> colourOf)
    {
        if (regionMap == null || regionMap.Empty() || rois.Count == 0)
        {
            foreach (PrintRoi roi in rois)
            {
                Rect r = Scaled(roi.Rect, scale);
                if (r.Width < 2 || r.Height < 2) continue;
                bool picked = isPicked(roi);
                Cv2.Rectangle(bgr, r, picked ? Picked : colourOf(roi), picked ? 3 : 1);
            }
            return;
        }

        var byLabel = new Dictionary<int, (Vec3b Colour, bool Picked)>();
        foreach (PrintRoi roi in rois)
        {
            if (roi.Label <= 0) continue;
            bool picked = isPicked(roi);
            Scalar c = picked ? Picked : colourOf(roi);
            byLabel[roi.Label] = (new Vec3b((byte)c.Val0, (byte)c.Val1, (byte)c.Val2), picked);
        }

        // The region's pixels are the print itself, so they are TINTED in the region's colour rather than
        // outlined, pixel for pixel. When the picture is reduced for the screen a one-pixel stroke would fall
        // between the samples, so the map is first grown by exactly the reduction factor - a screen pixel is
        // painted if ANY golden pixel inside it carries a label - and nothing more: at full size nothing is
        // grown, and the holes of a hatched pad stay holes.
        using Mat grown = new Mat();
        int block = (int)Math.Ceiling(1.0 / Math.Max(scale, 1e-6));
        if (block > 1)
        {
            using Mat kernel = Cv2.GetStructuringElement(MorphShapes.Rect, new Size(block, block));
            Cv2.Dilate(regionMap, grown, kernel);
        }
        else regionMap.CopyTo(grown);

        using Mat small = new Mat();
        Cv2.Resize(grown, small, bgr.Size(), 0, 0, InterpolationFlags.Nearest);
        int w = small.Cols, h = small.Rows;
        if (w < 2 || h < 2) return;

        using Mat owned = new Mat();
        Cv2.InRange(small, new Scalar(1), new Scalar(65535), owned);
        using Mat points = new Mat();
        Cv2.FindNonZero(owned, points);

        for (int i = 0; i < points.Rows; i++)
        {
            Point p = points.At<Point>(i);
            int label = small.At<ushort>(p.Y, p.X);
            if (!byLabel.TryGetValue(label, out var paint)) continue;

            Vec3b was = bgr.At<Vec3b>(p.Y, p.X);
            double keep = paint.Picked ? 0.25 : 0.45;
            bgr.Set(p.Y, p.X, new Vec3b(
                (byte)(was.Item0 * keep + paint.Colour.Item0 * (1 - keep)),
                (byte)(was.Item1 * keep + paint.Colour.Item1 * (1 - keep)),
                (byte)(was.Item2 * keep + paint.Colour.Item2 * (1 - keep))));
        }
    }

    /// <summary>
    /// Every defect PAINTED in its code's colour over its own pixels (user: no boxes, only the mask). A screen pixel
    /// is painted when any of the blob's pixels falls in it, and the paint is grown by one screen pixel around, so a
    /// break of a few pixels still shows on a picture reduced five times; the shape stays the blob's.
    /// </summary>
    private static void PaintDefects(Mat bgr, InspectionResult result, double scale)
    {
        int w = bgr.Cols, h = bgr.Rows;
        using Mat codes = new Mat(h, w, MatType.CV_8UC1, Scalar.All(0));
        bool any = false;
        foreach (RoiResult roi in result.Rois)
        {
            foreach (Defect d in roi.Defects)
            {
                if (d.Pixels is not { } px || px.Length != d.Width * d.Height) continue;
                byte code = (byte)Math.Clamp((int)d.Code, 1, 255);
                for (int y = 0; y < d.Height; y++)
                {
                    int sy = (int)((d.Y + y) * scale);
                    if (sy < 0 || sy >= h) continue;
                    for (int x = 0; x < d.Width; x++)
                    {
                        if (px[y * d.Width + x] == 0) continue;
                        int sx = (int)((d.X + x) * scale);
                        if (sx < 0 || sx >= w) continue;
                        codes.Set(sy, sx, code);
                        any = true;
                    }
                }
            }
        }
        if (!any) return;

        using Mat grown = new Mat();
        using Mat kernel = Cv2.GetStructuringElement(MorphShapes.Rect, new Size(3, 3));
        Cv2.Dilate(codes, grown, kernel);
        using Mat points = new Mat();
        Cv2.FindNonZero(grown, points);
        for (int i = 0; i < points.Rows; i++)
        {
            Point p = points.At<Point>(i);
            Scalar c = ColourFor((DefectCode)grown.At<byte>(p.Y, p.X));
            bgr.Set(p.Y, p.X, new Vec3b((byte)c.Val0, (byte)c.Val1, (byte)c.Val2));
        }
    }

    private static Rect Scaled(Rect r, double scale) =>
        new Rect((int)Math.Round(r.X * scale), (int)Math.Round(r.Y * scale),
                 (int)Math.Round(r.Width * scale), (int)Math.Round(r.Height * scale));
}
