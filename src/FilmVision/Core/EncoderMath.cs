namespace FilmVision.Core;

/// <summary>
/// Conversions between encoder counts, belt distance and image lines, plus the
/// frequency-converter ratio (Multiplier / PreDivider / PostDivider) the camera needs
/// so that one output line equals one pixel of belt travel.
/// </summary>
public static class EncoderMath
{
    public const long MaxMultiplier = 32;
    public const long MaxDivider = 128;

    /// <summary>Belt travel per encoder count from the mechanical data (0 when unknown).</summary>
    public static double MmPerCount(double mmPerRevolution, double pulsesPerRevolution, double countsPerPulse)
    {
        if (mmPerRevolution <= 0 || pulsesPerRevolution <= 0 || countsPerPulse <= 0) return 0;
        return mmPerRevolution / (pulsesPerRevolution * countsPerPulse);
    }

    /// <summary>Image lines that one encoder count must produce.</summary>
    public static double LinesPerCount(double mmPerCount, double pixelSizeMm)
    {
        if (mmPerCount <= 0 || pixelSizeMm <= 0) return 0;
        return mmPerCount / pixelSizeMm;
    }

    /// <summary>Lines needed to cover a product plus a safety margin.</summary>
    public static long LinesFor(double lengthMm, double pixelSizeMm, double marginPercent)
    {
        if (lengthMm <= 0 || pixelSizeMm <= 0) return 0;
        return (long)Math.Ceiling(lengthMm / pixelSizeMm * (1.0 + Math.Max(0, marginPercent) / 100.0));
    }

    /// <summary>
    /// Closest Multiplier / (PreDivider x PostDivider) to the wanted ratio within the camera limits
    /// (Multiplier 1..32, each divider 1..128). Returns the achieved ratio as well.
    /// </summary>
    public static (long multiplier, long preDivider, long postDivider, double achieved) ConverterFor(double ratio)
    {
        if (ratio <= 0) return (1, 1, 1, 1);

        long bestM = 1, bestD = 1;
        double bestErr = double.MaxValue;
        for (long m = 1; m <= MaxMultiplier; m++)
        {
            long d = (long)Math.Round(m / ratio);
            if (d < 1 || d > MaxDivider * MaxDivider) continue;
            double err = Math.Abs(m / (double)d - ratio) / ratio;
            if (err < bestErr)
            {
                bestErr = err;
                bestM = m;
                bestD = d;
            }
        }

        (long pre, long post) = SplitDivider(bestD);
        return (bestM, pre, post, bestM / (double)(pre * post));
    }

    /// <summary>Split a divider into PreDivider x PostDivider, each 1..128.</summary>
    public static (long pre, long post) SplitDivider(long d)
    {
        if (d <= MaxDivider) return (1, d);
        for (long pre = 2; pre <= MaxDivider; pre++)
        {
            if (d % pre == 0 && d / pre <= MaxDivider) return (pre, d / pre);
        }
        // Not factorisable inside the limits: nearest product.
        long p = (long)Math.Ceiling(Math.Sqrt(d));
        return (Math.Min(MaxDivider, p), Math.Min(MaxDivider, (long)Math.Round(d / (double)Math.Min(MaxDivider, p))));
    }
}
