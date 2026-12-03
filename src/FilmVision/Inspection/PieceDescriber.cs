using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using FilmVision.Core;
using FilmVision.Models;
using FilmVision.Util;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using OpenCvSharp;

namespace FilmVision.Inspection;

/// <summary>One 8-connected piece of a region's ink, with what it looks like.</summary>
public sealed class Piece
{
    public int Region { get; init; }

    /// <summary>The piece's box in golden pixels.</summary>
    public Rect Box { get; init; }

    public int InkPx { get; init; }

    /// <summary>The longer side of the box: two pieces are only compared when this is at most twice apart.</summary>
    public int Size => Math.Max(Box.Width, Box.Height);

    /// <summary>What the piece looks like: a DINOv2 embedding (length 1) or a Fourier descriptor.</summary>
    public float[] Vector { get; set; } = Array.Empty<float>();
}

/// <summary>
/// Step 2 of the regions, the first half: every piece of every region, however small, and a vector that says what
/// it looks like. Three ways:
///
///   DinoSmall / DinoBase  the piece's own ink, black on white, padded to a square with a 12 % margin (so its size
///                         drops out), 224 x 224 px, ImageNet mean / std, through DINOv2; the CLS token, length 1.
///                         The model is not turn-invariant: Turns > 1 averages the crop turned to 0, 360/turns...
///   Fourier               the Fourier descriptor of the piece's outer outline: 128 points evenly by arc length,
///                         |c2..c9| and |c-1..c-8| over |c1|. Moving, scaling, turning and mirroring drop out;
///                         holes do too (an O and a dot look the same). A fraction of a second for a whole film
///
/// The models are ONNX exports of facebook/dinov2-small and -base (onnx-community on Hugging Face, Apache-2.0) in
/// &lt;exe&gt;\Onnx; without the file that model is simply not offered.
/// </summary>
public static class PieceDescriber
{
    public const int FdPoints = 128;
    public const int FdHarmonics = 8;
    public const double FdSigma = 0.4;

    private const int CropSize = 224;
    private const double CropMargin = 0.12;
    private const int Batch = 16;
    private static readonly float[] Mean = { 0.485f, 0.456f, 0.406f };
    private static readonly float[] Std = { 0.229f, 0.224f, 0.225f };

    private static readonly Dictionary<PieceModel, InferenceSession> Sessions = new();

    /// <summary>
    /// Every crop's CLS (length 1) by the crop's own pixels and the turn, per model; read from and written to
    /// &lt;exe&gt;\Onnx\cache\dino_&lt;model&gt;.bin, so a film split again (the pieces are the same 8-connected bits of
    /// ink whatever the merge) or the program started again embeds only the pieces it has not seen.
    /// </summary>
    private static readonly Dictionary<PieceModel, Dictionary<string, float[]>> Cache = new();
    private static readonly object CacheLock = new();

    /// <summary>While new crops go through DINOv2: (done, of how many). Raised on the worker thread.</summary>
    public static event Action<int, int>? Progress;
    private static readonly object SessionLock = new();

    /// <summary>The ONNX file of a DINOv2 model, or null for Fourier.</summary>
    public static string? ModelFile(PieceModel model) => model switch
    {
        PieceModel.DinoSmall => AppPaths.OnnxModel("dinov2_small.onnx"),
        PieceModel.DinoBase => AppPaths.OnnxModel("dinov2_base.onnx"),
        _ => null
    };

    /// <summary>The model can be used: Fourier always, DINOv2 when its file is there.</summary>
    public static bool Available(PieceModel model) => ModelFile(model) is not string f || File.Exists(f);

    /// <summary>Every 8-connected piece of every region, its vector filled in.</summary>
    public static List<Piece> Describe(IReadOnlyList<SplitRegion> regions, PieceModel model, int turns)
    {
        List<Piece> pieces = new();
        List<Mat> crops = new();
        try
        {
            for (int k = 0; k < regions.Count; k++)
            {
                SplitRegion region = regions[k];
                using Mat labels = new Mat();
                using Mat stats = new Mat();
                using Mat centroids = new Mat();
                int count = Cv2.ConnectedComponentsWithStats(region.Ink, labels, stats, centroids, PixelConnectivity.Connectivity8, MatType.CV_32S);
                for (int i = 1; i < count; i++)
                {
                    Rect box = new Rect(stats.At<int>(i, 0), stats.At<int>(i, 1), stats.At<int>(i, 2), stats.At<int>(i, 3));
                    Mat crop = new Mat();
                    using (Mat window = new Mat(labels, box)) Cv2.InRange(window, new Scalar(i), new Scalar(i), crop);
                    crops.Add(crop);
                    pieces.Add(new Piece
                    {
                        Region = k,
                        Box = new Rect(region.Box.X + box.X, region.Box.Y + box.Y, box.Width, box.Height),
                        InkPx = stats.At<int>(i, 4)
                    });
                }
            }

            if (model == PieceModel.Fourier)
            {
                for (int i = 0; i < pieces.Count; i++) pieces[i].Vector = Fourier(crops[i]);
            }
            else
            {
                float[][] z = Embed(crops, model, Math.Max(1, turns));
                for (int i = 0; i < pieces.Count; i++) pieces[i].Vector = z[i];
            }
            return pieces;
        }
        finally
        {
            foreach (Mat c in crops) c.Dispose();
        }
    }

    /// <summary>How alike two pieces are, 0..1: the cosine of the embeddings, or exp(-d^2 / 2 sigma^2) of the descriptors.</summary>
    public static double Similarity(Piece a, Piece b, PieceModel model)
    {
        float[] x = a.Vector, y = b.Vector;
        if (model == PieceModel.Fourier)
        {
            double d2 = 0;
            for (int i = 0; i < x.Length; i++) { double d = x[i] - y[i]; d2 += d * d; }
            return Math.Exp(-d2 / (2 * FdSigma * FdSigma));
        }
        double dot = 0;
        for (int i = 0; i < x.Length; i++) dot += x[i] * y[i];
        return dot;
    }

    // ------------------------------------------------------------------ Fourier descriptor

    /// <summary>|c2..c_h+1| and |c-1..c-h|, each over |c1|, of the outer outline of a piece (0 / 255 mask).</summary>
    public static float[] Fourier(Mat crop)
    {
        float[] fd = new float[2 * FdHarmonics];
        Cv2.FindContours(crop, out Point[][] contours, out _, RetrievalModes.External, ContourApproximationModes.ApproxNone);
        if (contours.Length == 0) return fd;
        Point[] c = contours.OrderByDescending(p => Cv2.ContourArea(p)).First();
        if (c.Length < 4) return fd;                                        // a speck has no shape to speak of

        // resample evenly by arc length (the pixel chain has steps of 1 and sqrt 2)
        int m = c.Length;
        double[] s = new double[m + 1];
        for (int i = 0; i < m; i++)
        {
            Point p = c[i], q = c[(i + 1) % m];
            s[i + 1] = s[i] + Math.Sqrt((q.X - p.X) * (q.X - p.X) + (q.Y - p.Y) * (q.Y - p.Y));
        }
        double[] x = new double[FdPoints], y = new double[FdPoints];
        int j = 0;
        for (int t = 0; t < FdPoints; t++)
        {
            double at = s[m] * t / FdPoints;
            while (j < m - 1 && s[j + 1] < at) j++;
            double span = s[j + 1] - s[j];
            double f = span > 0 ? (at - s[j]) / span : 0;
            Point p = c[j], q = c[(j + 1) % m];
            x[t] = p.X + f * (q.X - p.X);
            y[t] = p.Y + f * (q.Y - p.Y);
        }
        double area = 0;                                                    // signed area: one direction for all
        for (int t = 0; t < FdPoints; t++) area += x[t] * y[(t + 1) % FdPoints] - x[(t + 1) % FdPoints] * y[t];
        if (area < 0) { Array.Reverse(x); Array.Reverse(y); }

        Complex Coefficient(int k)
        {
            Complex sum = Complex.Zero;
            for (int t = 0; t < FdPoints; t++)
                sum += new Complex(x[t], y[t]) * Complex.FromPolarCoordinates(1, -2 * Math.PI * k * t / FdPoints);
            return sum / FdPoints;
        }
        double c1 = Math.Max(Coefficient(1).Magnitude, 1e-9);
        for (int h = 0; h < FdHarmonics; h++)
        {
            fd[h] = (float)(Coefficient(h + 2).Magnitude / c1);
            fd[FdHarmonics + h] = (float)(Coefficient(-(h + 1)).Magnitude / c1);
        }
        return fd;
    }

    // ------------------------------------------------------------------ DINOv2

    private static InferenceSession Session(PieceModel model)
    {
        lock (SessionLock)
        {
            if (!Sessions.TryGetValue(model, out InferenceSession? session))
            {
                string file = ModelFile(model) ?? throw new ArgumentException("not a DINOv2 model", nameof(model));
                if (!File.Exists(file)) throw new FileNotFoundException("DINOv2 model missing", file);
                session = new InferenceSession(file);
                Sessions[model] = session;
            }
            return session;
        }
    }

    /// <summary>One length-1 CLS embedding per crop, averaged over the turns; crops seen before come from the cache.</summary>
    private static float[][] Embed(List<Mat> crops, PieceModel model, int turns)
    {
        Dictionary<string, float[]> kept = Cached(model);
        var jobs = new List<(int Piece, double Angle, string Key)>();
        for (int i = 0; i < crops.Count; i++)
            for (int k = 0; k < turns; k++)
            {
                double angle = 360.0 * k / turns;
                jobs.Add((i, angle, Key(crops[i], angle)));
            }

        List<(int Piece, double Angle, string Key)> todo;
        lock (CacheLock) todo = jobs.Where(j => !kept.ContainsKey(j.Key)).GroupBy(j => j.Key).Select(g => g.First()).ToList();
        if (todo.Count > 0)
        {
            InferenceSession session = Session(model);
            int plane = CropSize * CropSize;
            for (int start = 0; start < todo.Count; start += Batch)
            {
                Progress?.Invoke(start, todo.Count);
                var part = todo.Skip(start).Take(Batch).ToList();
                var input = new DenseTensor<float>(new[] { part.Count, 3, CropSize, CropSize });
                Span<float> buffer = input.Buffer.Span;
                for (int b = 0; b < part.Count; b++)
                    Fill(buffer.Slice(b * 3 * plane, 3 * plane), crops[part[b].Piece], part[b].Angle);

                using var results = session.Run(new[] { NamedOnnxValue.CreateFromTensor("pixel_values", input) });
                Tensor<float> hidden = results.First().AsTensor<float>();              // batch x tokens x dim
                int dim = hidden.Dimensions[2];
                lock (CacheLock)
                    for (int b = 0; b < part.Count; b++)
                    {
                        double norm = 0;
                        for (int d = 0; d < dim; d++) norm += hidden[b, 0, d] * hidden[b, 0, d];
                        norm = Math.Max(Math.Sqrt(norm), 1e-12);
                        float[] v = new float[dim];
                        for (int d = 0; d < dim; d++) v[d] = (float)(hidden[b, 0, d] / norm);
                        kept[part[b].Key] = v;
                    }
            }
            Progress?.Invoke(todo.Count, todo.Count);
            SaveCache(model);
        }

        double[][] sums = new double[crops.Count][];
        lock (CacheLock)
            foreach (var (piece, _, key) in jobs)
            {
                float[] v = kept[key];
                double[] sum = sums[piece] ??= new double[v.Length];
                for (int d = 0; d < v.Length; d++) sum[d] += v[d];
            }

        float[][] z = new float[crops.Count][];
        for (int i = 0; i < crops.Count; i++)
        {
            double norm = Math.Max(Math.Sqrt(sums[i].Sum(v => v * v)), 1e-12);
            z[i] = sums[i].Select(v => (float)(v / norm)).ToArray();
        }
        return z;
    }

    /// <summary>A crop by its own pixels and the turn: the same piece of ink is the same key on any film.</summary>
    private static string Key(Mat crop, double angle)
    {
        byte[] head = new byte[16];
        BitConverter.TryWriteBytes(head.AsSpan(0, 4), crop.Rows);
        BitConverter.TryWriteBytes(head.AsSpan(4, 4), crop.Cols);
        BitConverter.TryWriteBytes(head.AsSpan(8, 8), angle);
        byte[] pixels = new byte[crop.Rows * crop.Cols];
        using (Mat flat = crop.IsContinuous() ? crop : crop.Clone()) Marshal.Copy(flat.Data, pixels, 0, pixels.Length);
        using var sha = SHA1.Create();
        sha.TransformBlock(head, 0, head.Length, null, 0);
        sha.TransformFinalBlock(pixels, 0, pixels.Length);
        return Convert.ToHexString(sha.Hash!);
    }

    private static string CacheFile(PieceModel model) =>
        Path.Combine(Path.GetDirectoryName(ModelFile(model)!)!, "cache", $"dino_{model.ToString().ToLowerInvariant()}.bin");

    /// <summary>The model's cache, read from disk the first time (empty when there is none or it cannot be read).</summary>
    private static Dictionary<string, float[]> Cached(PieceModel model)
    {
        lock (CacheLock)
        {
            if (Cache.TryGetValue(model, out var kept)) return kept;
            kept = new Dictionary<string, float[]>();
            try
            {
                string file = CacheFile(model);
                if (File.Exists(file))
                {
                    using var reader = new BinaryReader(File.OpenRead(file));
                    int count = reader.ReadInt32(), dim = reader.ReadInt32();
                    for (int i = 0; i < count; i++)
                    {
                        string key = reader.ReadString();
                        float[] v = new float[dim];
                        for (int d = 0; d < dim; d++) v[d] = reader.ReadSingle();
                        kept[key] = v;
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                AppLog.Warn("GROUP", "DINOv2 cache not read: " + ex.Message);
                kept.Clear();
            }
            Cache[model] = kept;
            return kept;
        }
    }

    /// <summary>The cache written whole, through a temporary file so a reader never sees half of it.</summary>
    private static void SaveCache(PieceModel model)
    {
        lock (CacheLock)
        {
            Dictionary<string, float[]> kept = Cache[model];
            if (kept.Count == 0) return;
            string file = CacheFile(model);
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                using (var writer = new BinaryWriter(File.Create(file + ".tmp")))
                {
                    writer.Write(kept.Count);
                    writer.Write(kept.Values.First().Length);
                    foreach (var (key, v) in kept)
                    {
                        writer.Write(key);
                        foreach (float f in v) writer.Write(f);
                    }
                }
                File.Move(file + ".tmp", file, overwrite: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                AppLog.Warn("GROUP", "DINOv2 cache not written: " + ex.Message);
            }
        }
    }

    /// <summary>The 3 x 224 x 224 input for one piece, turned by angle degrees: black ink on white, ImageNet mean / std.</summary>
    private static unsafe void Fill(Span<float> target, Mat ink, double angle)
    {
        int h = ink.Rows, w = ink.Cols;
        int side = (int)(Math.Max(h, w) * (1 + 2 * CropMargin)) + 2;
        using Mat square = new Mat(side, side, MatType.CV_8UC1, Scalar.Black);
        using (Mat place = new Mat(square, new Rect((side - w) / 2, (side - h) / 2, w, h))) ink.CopyTo(place);
        if (angle != 0)
        {
            using Mat turn = Cv2.GetRotationMatrix2D(new Point2f(side / 2f, side / 2f), angle, 1.0);
            Cv2.WarpAffine(square, square, turn, new Size(side, side), InterpolationFlags.Linear);
        }
        using Mat small = new Mat();
        Cv2.Resize(square, small, new Size(CropSize, CropSize), 0, 0, InterpolationFlags.Area);
        int plane = CropSize * CropSize;
        for (int y = 0; y < CropSize; y++)
        {
            byte* row = (byte*)small.Ptr(y);
            for (int x = 0; x < CropSize; x++)
            {
                float v = 1f - row[x] / 255f;
                for (int ch = 0; ch < 3; ch++) target[ch * plane + y * CropSize + x] = (v - Mean[ch]) / Std[ch];
            }
        }
    }
}
