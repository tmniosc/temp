using System;
using System.Collections.Generic;
using FilmVision.Models;
using OpenCvSharp;

namespace FilmVision.Inspection;

/// <summary>One region as the splitter found it: its box in the golden and its own ink pixels, cut to the box.</summary>
public sealed class SplitRegion : IDisposable
{
    public Rect Box { get; init; }

    /// <summary>The region's own ink (0 / 255), the size of <see cref="Box"/>. Nothing drawn round it.</summary>
    public Mat Ink { get; init; } = new();

    public int InkPx { get; init; }

    public void Dispose() => Ink.Dispose();
}

/// <summary>
/// Step 1 of the regions: the PIECES of ink (8-connected) are joined into regions by where they sit, never by what
/// they look like. Four ways, from no merge to the cleverest:
///
///   None        every piece is a region of its own
///   Fixed       the density split the program used before 1.1.0: dense ink grown by an X x Y ellipse, the
///               sparse ink grown in the room left
///   GraphAlpha  two neighbouring pieces join when their gaps across (gx) and down (gy) satisfy
///               (gx / (aX s))^2 + (gy / (aY s))^2 &lt;= 1, s the longer side of the smaller piece: big print may sit
///               further apart than small print, and a speck does not stick to the letter beside it
///   Dbscan      the same score with eps for alpha, and a piece needs MinSamples pieces (itself counted) within
///               eps to be a core; cores join, a piece near a core joins its nearest core, any other piece stands
///               alone. MinSamples 1 or 2 is GraphAlpha itself
///
/// Neighbours come from a distance transform with labels: the blank film is shared out to the nearest ink, and
/// two pieces whose shares touch are neighbours; where they meet, the nearest ink pixel of each side gives the gap.
/// </summary>
public static class RegionSplitter
{
    /// <summary>A region (or, without a merge, a piece) with less ink than this is dust.</summary>
    public const int MinRegionInkPx = 30;

    /// <summary>Fixed: share of ink in the density window above which print counts as dense.</summary>
    private const double DenseFill = 0.22;

    /// <summary>Fixed: a dense object with less ink is a speck.</summary>
    private const int MinDenseInkPx = 10;

    public static List<SplitRegion> Split(Mat ink, RegionSettings settings, out int pieceCount)
    {
        pieceCount = 0;
        return settings.Mode switch
        {
            RegionMode.None => NoMerge(ink, out pieceCount),
            RegionMode.Fixed => Fixed(ink, Math.Max(2, settings.MergePx), Math.Max(1, settings.MergeYPx)),
            RegionMode.Dbscan => PieceGraph(ink, settings.EpsX, settings.EpsY, Math.Max(1, settings.MinSamples), out pieceCount),
            _ => PieceGraph(ink, settings.AlphaX, settings.AlphaY, null, out pieceCount),
        };
    }

    // ------------------------------------------------------------------ None

    private static List<SplitRegion> NoMerge(Mat ink, out int pieceCount)
    {
        using Mat labels = new Mat();
        using Mat stats = new Mat();
        using Mat centroids = new Mat();
        int count = Cv2.ConnectedComponentsWithStats(ink, labels, stats, centroids, PixelConnectivity.Connectivity8, MatType.CV_32S);
        pieceCount = count - 1;

        List<SplitRegion> found = new();
        for (int i = 1; i < count; i++)
        {
            if (stats.At<int>(i, 4) < MinRegionInkPx) continue;
            Rect box = BoxOf(stats, i);
            found.Add(Cut(labels, box, i));
        }
        return found;
    }

    // ------------------------------------------------------------------ Fixed (the density split before 1.1.0)

    private static List<SplitRegion> Fixed(Mat ink, int merge, int mergeY)
    {
        Size window = new Size(2 * merge + 1, 2 * mergeY + 1);
        using Mat density = new Mat();
        Cv2.Blur(ink, density, window);                                          // mean of 0 / 255 = local fill
        using Mat dense = new Mat();
        Cv2.Threshold(density, dense, DenseFill * 255, 255, ThresholdTypes.Binary);
        Cv2.BitwiseAnd(dense, ink, dense);                                       // dense INK, not the halo round it

        using Mat kernel = Cv2.GetStructuringElement(MorphShapes.Ellipse, window);
        using Mat denseZones = new Mat();
        Cv2.Dilate(dense, denseZones, kernel);

        List<SplitRegion> found = new();
        AddZones(denseZones, ink, found, MinDenseInkPx);

        // the sparse ink between them, grown in the room the dense objects left
        using Mat notDense = new Mat();
        Cv2.BitwiseNot(denseZones, notDense);
        using Mat sparse = new Mat();
        Cv2.BitwiseAnd(ink, notDense, sparse);
        using Mat sparseZones = new Mat();
        Cv2.Dilate(sparse, sparseZones, kernel);
        Cv2.BitwiseAnd(sparseZones, notDense, sparseZones);
        AddZones(sparseZones, sparse, found, MinRegionInkPx);
        return found;
    }

    /// <summary>Every connected piece of a zone picture is a region: the ink inside it.</summary>
    private static void AddZones(Mat zones, Mat ink, List<SplitRegion> found, int minInk)
    {
        using Mat labels = new Mat();
        using Mat stats = new Mat();
        using Mat centroids = new Mat();
        int count = Cv2.ConnectedComponentsWithStats(zones, labels, stats, centroids, PixelConnectivity.Connectivity8, MatType.CV_32S);
        for (int i = 1; i < count; i++)
        {
            Rect box = BoxOf(stats, i);
            using Mat zone = new Mat();
            using (Mat labelBox = new Mat(labels, box)) Cv2.InRange(labelBox, new Scalar(i), new Scalar(i), zone);
            Mat inkHere = new Mat();
            Cv2.BitwiseAnd(new Mat(ink, box), zone, inkHere);
            int inkPx = Cv2.CountNonZero(inkHere);
            if (inkPx < minInk) { inkHere.Dispose(); continue; }
            Rect tight = Cv2.BoundingRect(inkHere);
            Mat own = new Mat(inkHere, tight).Clone();
            inkHere.Dispose();
            found.Add(new SplitRegion { Box = new Rect(box.X + tight.X, box.Y + tight.Y, tight.Width, tight.Height), Ink = own, InkPx = inkPx });
        }
    }

    // ------------------------------------------------------------------ Graph alpha and DBSCAN

    /// <summary>
    /// The pieces and their neighbours, joined by alpha's rule (minSamples null) or by DBSCAN (minSamples given,
    /// alpha read as eps).
    /// </summary>
    private static unsafe List<SplitRegion> PieceGraph(Mat ink, double alphaX, double alphaY, int? minSamples, out int pieceCount)
    {
        using Mat cc = new Mat();
        using Mat stats = new Mat();
        using Mat centroids = new Mat();
        int count = Cv2.ConnectedComponentsWithStats(ink, cc, stats, centroids, PixelConnectivity.Connectivity8, MatType.CV_32S);
        int n = count - 1;
        pieceCount = n;
        List<SplitRegion> found = new();
        if (n <= 0) return found;

        // every pixel belongs to the piece whose ink is nearest: each ink pixel is a seed with a label of its own
        using Mat seeds = new Mat();
        Cv2.Threshold(ink, seeds, 0, 255, ThresholdTypes.BinaryInv);           // ink 0 (the seeds), film 255
        using Mat dist = new Mat();
        using Mat lab = new Mat();
        Cv2.DistanceTransformWithLabels(seeds, dist, lab, DistanceTypes.L2, DistanceTransformMasks.Mask5,
                                        DistanceTransformLabelTypes.Pixel);
        int rows = ink.Rows, cols = ink.Cols;
        int labels = 0;
        for (int y = 0; y < rows; y++)
        {
            int* l = (int*)lab.Ptr(y);
            for (int x = 0; x < cols; x++) if (l[x] > labels) labels = l[x];
        }
        int[] toPiece = new int[labels + 1];
        int[] lx = new int[labels + 1];
        int[] ly = new int[labels + 1];
        for (int y = 0; y < rows; y++)
        {
            byte* m = (byte*)ink.Ptr(y);
            int* l = (int*)lab.Ptr(y);
            int* c = (int*)cc.Ptr(y);
            for (int x = 0; x < cols; x++)
            {
                if (m[x] == 0) continue;
                toPiece[l[x]] = c[x];
                lx[l[x]] = x;
                ly[l[x]] = y;
            }
        }

        double[] size = new double[n + 1];
        for (int i = 1; i <= n; i++) size[i] = Math.Max(stats.At<int>(i, 2), stats.At<int>(i, 3));
        double ay = alphaY;

        // where the shares of two pieces meet (right or lower neighbour of another owner): the smallest score per pair
        Dictionary<long, double> best = new();
        void Meet(int la, int lb)
        {
            int a = toPiece[la], b = toPiece[lb];
            if (a == b || a == 0 || b == 0) return;
            double gx = Math.Max(0, Math.Abs(lx[la] - lx[lb]) - 1);
            double gy = Math.Max(0, Math.Abs(ly[la] - ly[lb]) - 1);
            double s = Math.Min(size[a], size[b]);
            double score = Math.Sqrt(Math.Pow(gx / (alphaX * s), 2) + Math.Pow(gy / (ay * s), 2));
            long key = (long)Math.Min(a, b) * (n + 1) + Math.Max(a, b);
            if (!best.TryGetValue(key, out double old) || score < old) best[key] = score;
        }
        for (int y = 0; y < rows; y++)
        {
            int* l = (int*)lab.Ptr(y);
            int* below = y + 1 < rows ? (int*)lab.Ptr(y + 1) : null;
            for (int x = 0; x < cols; x++)
            {
                if (x + 1 < cols) Meet(l[x], l[x + 1]);
                if (below != null) Meet(l[x], below[x]);
            }
        }

        // the pairs that join, by alpha or by DBSCAN
        int[] parent = new int[n + 1];
        for (int i = 0; i <= n; i++) parent[i] = i;
        int Root(int i)
        {
            while (parent[i] != i) { parent[i] = parent[parent[i]]; i = parent[i]; }
            return i;
        }
        void Join(int a, int b)
        {
            int ra = Root(a), rb = Root(b);
            if (ra != rb) parent[rb] = ra;
        }

        if (minSamples is not int k)
        {
            foreach (var (key, score) in best)
                if (score <= 1.0) Join((int)(key / (n + 1)), (int)(key % (n + 1)));
        }
        else
        {
            int[] near = new int[n + 1];
            foreach (var (key, score) in best)
            {
                if (score > 1.0) continue;
                near[key / (n + 1)]++;
                near[key % (n + 1)]++;
            }
            bool Core(int p) => 1 + near[p] >= k;
            var border = new Dictionary<int, (double Score, int Core)>();   // a piece that is not a core: its nearest core
            foreach (var (key, score) in best)
            {
                if (score > 1.0) continue;
                int a = (int)(key / (n + 1)), b = (int)(key % (n + 1));
                if (Core(a) && Core(b)) { Join(a, b); continue; }
                foreach (var (piece, other) in new[] { (a, b), (b, a) })
                {
                    if (Core(piece) || !Core(other)) continue;
                    if (!border.TryGetValue(piece, out var was) || score < was.Score) border[piece] = (score, other);
                }
            }
            foreach (var (piece, near0) in border) Join(piece, near0.Core);
        }

        // each group of pieces is a region, its own ink only
        var members = new Dictionary<int, List<int>>();
        for (int i = 1; i <= n; i++)
        {
            int r = Root(i);
            if (!members.TryGetValue(r, out var list)) members[r] = list = new List<int>();
            list.Add(i);
        }
        int[] regionOf = new int[n + 1];
        foreach (var (root, list) in members)
        {
            int inkPx = 0, x0 = int.MaxValue, y0 = int.MaxValue, x1 = 0, y1 = 0;
            foreach (int p in list)
            {
                inkPx += stats.At<int>(p, 4);
                x0 = Math.Min(x0, stats.At<int>(p, 0));
                y0 = Math.Min(y0, stats.At<int>(p, 1));
                x1 = Math.Max(x1, stats.At<int>(p, 0) + stats.At<int>(p, 2));
                y1 = Math.Max(y1, stats.At<int>(p, 1) + stats.At<int>(p, 3));
            }
            if (inkPx < MinRegionInkPx) continue;
            foreach (int p in list) regionOf[p] = root;
            Rect box = new Rect(x0, y0, x1 - x0, y1 - y0);
            Mat own = new Mat(box.Size, MatType.CV_8UC1, Scalar.Black);
            for (int y = 0; y < box.Height; y++)
            {
                int* c = (int*)cc.Ptr(box.Y + y) + box.X;
                byte* o = (byte*)own.Ptr(y);
                for (int x = 0; x < box.Width; x++)
                    if (c[x] > 0 && regionOf[c[x]] == root) o[x] = 255;
            }
            found.Add(new SplitRegion { Box = box, Ink = own, InkPx = inkPx });
        }
        return found;
    }

    // ------------------------------------------------------------------ helpers

    private static Rect BoxOf(Mat stats, int i) =>
        new Rect(stats.At<int>(i, 0), stats.At<int>(i, 1), stats.At<int>(i, 2), stats.At<int>(i, 3));

    /// <summary>Label i of a component picture as its own region.</summary>
    private static SplitRegion Cut(Mat labels, Rect box, int i)
    {
        Mat own = new Mat();
        using (Mat window = new Mat(labels, box)) Cv2.InRange(window, new Scalar(i), new Scalar(i), own);
        return new SplitRegion { Box = box, Ink = own, InkPx = Cv2.CountNonZero(own) };
    }
}
