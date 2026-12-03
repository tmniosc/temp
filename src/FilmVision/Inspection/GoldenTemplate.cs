using System;
using System.IO;
using OpenCvSharp;

namespace FilmVision.Inspection;

/// <summary>
/// The picture every film is compared against, and how sure the model is about each pixel of it.
///
/// One good film is enough to start: the golden is that film and every ink pixel is certain. Teaching more
/// good films moves the uncertain pixels - the edges of the print, which never land in exactly the same place
/// twice - into a band the inspection is told to ignore. That band is the print's OWN spread, measured instead
/// of guessed, which is what keeps a tight limit from calling good films bad.
/// </summary>
public sealed class GoldenTemplate : IDisposable
{
    // Where the maps are cut from InkProb (0..255), the defaults of a new model; the model keeps its own (SetLevels).
    /// <summary>InkEver: a pixel that was ink in at least this share (of 255) of the taught films may hold ink.</summary>
    public const int DefaultEverLevel = 6;

    /// <summary>InkAlways: certain ink where 255 - InkProb is at most this (10: InkProb 245 and up).</summary>
    public const int DefaultAlwaysLack = 10;

    /// <summary>A model saved before the lack was kept cut InkAlways at InkProb 250, a lack of 5.</summary>
    public const int LegacyAlwaysLack = 5;

    /// <summary>A stroke whose middle is no further than this from its edge is thin (px).</summary>
    public const double DefaultThinCore = 1.5;

    /// <summary>InkProb from which a pixel may hold ink (InkEver).</summary>
    public int EverLevel { get; private set; } = DefaultEverLevel;

    /// <summary>How far under 255 InkProb may be for certain ink (InkAlways).</summary>
    public int AlwaysLack { get; private set; } = DefaultAlwaysLack;

    /// <summary>InkProb from which a pixel is certain ink: 255 less the lack.</summary>
    public int AlwaysLevel => 255 - AlwaysLack;

    /// <summary>
    /// A stroke whose middle is no further than this from its edge is thin: kept whole instead of being
    /// eroded, and judged at one pixel (<see cref="InkThin"/>).
    /// </summary>
    public double ThinCore { get; private set; } = DefaultThinCore;

    /// <summary>The taught film, as the camera read it (grey).</summary>
    public Mat Gray { get; private set; } = new();

    /// <summary>How often each pixel was ink over the taught films, 0 = never, 255 = always.</summary>
    public Mat InkProb { get; private set; } = new();

    /// <summary>Ink in every taught film: what MUST be printed.</summary>
    public Mat InkAlways { get; private set; } = new();

    /// <summary>Ink in at least one taught film: where ink is ALLOWED to be.</summary>
    public Mat InkEver { get; private set; } = new();

    /// <summary>
    /// The part of the certain ink that is only one to three pixels wide - the fine traces. The inspection
    /// gives it a tolerance of one pixel whatever region it falls in, because a break in a fine trace is
    /// closed by any larger tolerance and would never be seen.
    /// </summary>
    public Mat InkThin { get; private set; } = new();

    /// <summary>Grey level that separates ink from film.</summary>
    public int Threshold { get; private set; } = 128;

    /// <summary>True when the print is darker than the film (back light), false when it is brighter.</summary>
    public bool InkIsDark { get; private set; } = true;

    public int TaughtCount { get; private set; }

    public int Width => Gray.Width;
    public int Height => Gray.Height;
    public bool Ready => !Gray.Empty();

    /// <summary>Running sum of the ink masks of every taught film, 32F.</summary>
    private Mat? _sum;

    // ------------------------------------------------------------------ teaching

    /// <summary>The first good film: it becomes the golden and sets the ink threshold and the polarity.</summary>
    public static GoldenTemplate FromFrame(Mat gray, bool? forceInkDark = null)
    {
        GoldenTemplate g = new GoldenTemplate();
        g.Gray = gray.Clone();

        // Otsu splits film from ink wherever the two are; which side is the ink is decided by area, because
        // print covers far less of a film than background does.
        using Mat dark = new Mat();
        double th = Cv2.Threshold(g.Gray, dark, 0, 255, ThresholdTypes.BinaryInv | ThresholdTypes.Otsu);
        int darkPixels = Cv2.CountNonZero(dark);
        g.Threshold = (int)Math.Round(th);
        g.InkIsDark = forceInkDark ?? darkPixels * 2 < g.Gray.Rows * g.Gray.Cols;

        Mat ink = g.Mask(g.Gray);
        g._sum = new Mat();
        ink.ConvertTo(g._sum, MatType.CV_32FC1, 1.0 / 255.0);
        g.TaughtCount = 1;
        ink.Dispose();

        g.Rebuild();
        return g;
    }

    /// <summary>
    /// Another good film, already aligned to the golden. Only the certainty map moves: the golden picture
    /// stays the first film, so it keeps its real sharpness instead of being averaged into a blur.
    /// </summary>
    public void Accumulate(Mat alignedGray)
    {
        if (_sum == null || alignedGray.Size() != Gray.Size()) return;

        using Mat ink = Mask(alignedGray);
        using Mat f = new Mat();
        ink.ConvertTo(f, MatType.CV_32FC1, 1.0 / 255.0);
        Cv2.Add(_sum, f, _sum);
        TaughtCount++;
        Rebuild();
    }

    /// <summary>
    /// Where the maps are cut from InkProb: InkEver from <paramref name="everLevel"/> up, InkAlways where InkProb lacks
    /// at most <paramref name="alwaysLack"/> of 255 (never under InkEver), strokes up to <paramref name="thinCore"/> px
    /// kept whole. Cheap: InkProb stays, only the masks are cut again.
    /// </summary>
    public void SetLevels(int everLevel, int alwaysLack, double thinCore)
    {
        EverLevel = Math.Clamp(everLevel, 1, 255);
        AlwaysLack = Math.Clamp(alwaysLack, 0, 255 - EverLevel);
        ThinCore = Math.Clamp(thinCore, 0, 10);
        if (!InkProb.Empty()) RebuildMasks();
    }

    /// <summary>Ink mask of a picture, with the golden's own threshold and polarity.</summary>
    public Mat Mask(Mat gray)
    {
        Mat mask = new Mat();
        Cv2.Threshold(gray, mask, Threshold, 255,
                      InkIsDark ? ThresholdTypes.BinaryInv : ThresholdTypes.Binary);
        return mask;
    }

    private void Rebuild()
    {
        InkProb.Dispose();
        InkProb = new Mat();
        if (_sum != null && TaughtCount > 0)
            _sum.ConvertTo(InkProb, MatType.CV_8UC1, 255.0 / TaughtCount);

        RebuildMasks();
    }

    private void RebuildMasks()
    {
        InkAlways.Dispose();
        InkEver.Dispose();
        InkAlways = new Mat();
        InkEver = new Mat();
        Cv2.Threshold(InkProb, InkEver, EverLevel - 1, 255, ThresholdTypes.Binary);

        // What MUST be printed is the CORE of the print - one pixel in from its edge, because the outermost
        // pixel is the one that lands differently every time the film sits half a pixel further over. But a
        // trace only two pixels wide HAS no core: eroding it leaves nothing, and then a break in it is a
        // break in nothing and cannot be reported. So the ink is eroded only where it is thick enough to
        // spare a pixel, and anything thinner is kept whole.
        using Mat certain = new Mat();
        Cv2.Threshold(InkProb, certain, AlwaysLevel - 1, 255, ThresholdTypes.Binary);

        using Mat distance = new Mat();
        Cv2.DistanceTransform(certain, distance, DistanceTypes.L2, DistanceTransformMasks.Mask3);

        // Thin is decided per STROKE, not per pixel. Every stroke, however thick, has a rim one pixel from its
        // edge, so "distance <= ThinCore" alone took the edge of EVERY stroke as thin, the OR below put back
        // what the erosion took, and InkAlways came out equal to the certain ink (measured in the lab
        // 2026-10-29, on the synthetic film and on the LG plate). So: the CORE is the ink deeper than ThinCore
        // from its edge (the distance map counts to the centre of the nearest film pixel, half a pixel past
        // the edge), the core grown by 2 px is the thick ink with its rim, and thin is what is left - ink with
        // no core anywhere near it, a stroke up to three pixels wide.
        using Mat core = new Mat();
        Cv2.Threshold(distance, core, ThinCore + 0.5, 255, ThresholdTypes.Binary);
        core.ConvertTo(core, MatType.CV_8UC1);

        using Mat reach = Cv2.GetStructuringElement(MorphShapes.Ellipse, new Size(5, 5));
        using Mat thick = new Mat();
        Cv2.Dilate(core, thick, reach);

        Mat thinInk = new Mat();
        Cv2.Subtract(certain, thick, thinInk);                                        // certain and not thick

        using Mat kernel = Cv2.GetStructuringElement(MorphShapes.Cross, new Size(3, 3));
        using Mat eroded = new Mat();
        Cv2.Erode(certain, eroded, kernel);
        Cv2.BitwiseOr(eroded, thinInk, InkAlways);

        InkThin.Dispose();
        InkThin = thinInk;
    }

    // ------------------------------------------------------------------ disk

    public void Save(string goldenPath, string inkPath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(goldenPath)!);
        Cv2.ImWrite(goldenPath, Gray);
        Cv2.ImWrite(inkPath, InkProb);
    }

    public static GoldenTemplate? Load(string goldenPath, string inkPath, int threshold, bool inkIsDark, int taught,
                                       int everLevel = DefaultEverLevel, int alwaysLack = DefaultAlwaysLack, double thinCore = DefaultThinCore)
    {
        if (!File.Exists(goldenPath)) return null;

        Mat gray = Cv2.ImRead(goldenPath, ImreadModes.Grayscale);
        if (gray.Empty()) { gray.Dispose(); return null; }

        GoldenTemplate g = new GoldenTemplate
        {
            Gray = gray,
            Threshold = threshold,
            InkIsDark = inkIsDark,
            TaughtCount = Math.Max(1, taught)
        };

        if (File.Exists(inkPath))
        {
            g.InkProb = Cv2.ImRead(inkPath, ImreadModes.Grayscale);
        }
        if (g.InkProb.Empty() || g.InkProb.Size() != gray.Size())
        {
            g.InkProb.Dispose();
            g.InkProb = g.Mask(gray);        // no certainty map saved: every ink pixel is certain
        }

        g._sum = new Mat();
        g.InkProb.ConvertTo(g._sum, MatType.CV_32FC1, g.TaughtCount / 255.0);
        g.SetLevels(everLevel, alwaysLack, thinCore);                                // cuts the masks
        return g;
    }

    public void Dispose()
    {
        Gray.Dispose();
        InkProb.Dispose();
        InkAlways.Dispose();
        InkEver.Dispose();
        InkThin.Dispose();
        _sum?.Dispose();
    }
}
