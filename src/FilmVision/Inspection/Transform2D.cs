// The one affine map of this program: golden picture pixels <-> camera pixels, and the view orientation.
#nullable disable
using System;
using System.Collections.Generic;
using OpenCvSharp;

namespace FilmVision.Inspection
{
    /// <summary>
    /// Affine map from one picture to another - here golden picture pixels to camera pixels:
    /// px = A*x + B*y + Tx,  py = C*x + D*y + Ty.
    /// <see cref="ToPixel"/> goes forward, <see cref="ToMm"/> back; the two names come from the project this
    /// was written for and are kept so the view-orientation code reads the same in both programs.
    /// </summary>
    public sealed class Transform2D
    {
        public double A = 1, B = 0, Tx = 0;
        public double C = 0, D = 1, Ty = 0;

        public static Transform2D Identity()
        {
            return new Transform2D();
        }

        public Point2d ToPixel(double xMm, double yMm)
        {
            return new Point2d(A * xMm + B * yMm + Tx, C * xMm + D * yMm + Ty);
        }

        public Point2d ToMm(double px, double py)
        {
            double det = A * D - B * C;
            if (Math.Abs(det) < 1e-12) return new Point2d(0, 0);
            double ix = px - Tx;
            double iy = py - Ty;
            return new Point2d((D * ix - B * iy) / det, (-C * ix + A * iy) / det);
        }

        /// <summary>The map the other way round.</summary>
        public Transform2D Inverse()
        {
            double det = A * D - B * C;
            if (Math.Abs(det) < 1e-12) return Identity();
            Transform2D t = new Transform2D
            {
                A = D / det,
                B = -B / det,
                C = -C / det,
                D = A / det
            };
            t.Tx = -(t.A * Tx + t.B * Ty);
            t.Ty = -(t.C * Tx + t.D * Ty);
            return t;
        }

        /// <summary>The 2x3 matrix OpenCV warps with.</summary>
        public Mat ToWarpMatrix()
        {
            Mat m = new Mat(2, 3, MatType.CV_64FC1);
            m.Set(0, 0, A); m.Set(0, 1, B); m.Set(0, 2, Tx);
            m.Set(1, 0, C); m.Set(1, 1, D); m.Set(1, 2, Ty);
            return m;
        }

        /// <summary>Average scale of the map, ignoring rotation and mirroring.</summary>
        public double Scale
        {
            get
            {
                double sx = Math.Sqrt(A * A + C * C);
                double sy = Math.Sqrt(B * B + D * D);
                return (sx + sy) * 0.5;
            }
        }

        /// <summary>Rotation of the map, in degrees.</summary>
        public double RotationDeg
        {
            get { return Math.Atan2(C, A) * 180.0 / Math.PI; }
        }

        /// <summary>Returns <c>outer(inner(x))</c>.</summary>
        public static Transform2D Compose(Transform2D outer, Transform2D inner)
        {
            return new Transform2D
            {
                A = outer.A * inner.A + outer.B * inner.C,
                B = outer.A * inner.B + outer.B * inner.D,
                Tx = outer.A * inner.Tx + outer.B * inner.Ty + outer.Tx,
                C = outer.C * inner.A + outer.D * inner.C,
                D = outer.C * inner.B + outer.D * inner.D,
                Ty = outer.C * inner.Tx + outer.D * inner.Ty + outer.Ty
            };
        }

        /// <summary>
        /// Least-squares similarity (rotation, uniform scale, translation) mapping
        /// <paramref name="from"/> onto <paramref name="to"/>. Needs at least one pair;
        /// a single pair yields a pure translation.
        /// </summary>
        public static Transform2D FitSimilarity(IList<Point2d> from, IList<Point2d> to)
        {
            int n = Math.Min(from.Count, to.Count);
            if (n <= 0) return Identity();

            double fmx = 0, fmy = 0, tmx = 0, tmy = 0;
            for (int i = 0; i < n; i++)
            {
                fmx += from[i].X; fmy += from[i].Y;
                tmx += to[i].X; tmy += to[i].Y;
            }
            fmx /= n; fmy /= n; tmx /= n; tmy /= n;

            if (n == 1)
                return new Transform2D { A = 1, B = 0, C = 0, D = 1, Tx = tmx - fmx, Ty = tmy - fmy };

            double sa = 0, sb = 0, den = 0;
            for (int i = 0; i < n; i++)
            {
                double fx = from[i].X - fmx, fy = from[i].Y - fmy;
                double tx = to[i].X - tmx, ty = to[i].Y - tmy;
                sa += fx * tx + fy * ty;
                sb += fx * ty - fy * tx;
                den += fx * fx + fy * fy;
            }
            if (den < 1e-12)
                return new Transform2D { A = 1, B = 0, C = 0, D = 1, Tx = tmx - fmx, Ty = tmy - fmy };

            double a = sa / den;
            double b = sb / den;

            Transform2D t = new Transform2D { A = a, B = -b, C = b, D = a };
            t.Tx = tmx - (a * fmx - b * fmy);
            t.Ty = tmy - (b * fmx + a * fmy);
            return t;
        }

        /// <summary>
        /// Least-squares full affine fit. Falls back to a similarity fit when fewer
        /// than three pairs are available or the system is degenerate.
        /// </summary>
        public static Transform2D FitAffine(IList<Point2d> from, IList<Point2d> to)
        {
            int n = Math.Min(from.Count, to.Count);
            if (n < 3) return FitSimilarity(from, to);

            // Normal equations for [x y 1] * p = target, shared by both output rows.
            double sxx = 0, sxy = 0, sx = 0, syy = 0, sy = 0, s1 = n;
            double bx0 = 0, bx1 = 0, bx2 = 0;
            double by0 = 0, by1 = 0, by2 = 0;

            for (int i = 0; i < n; i++)
            {
                double x = from[i].X, y = from[i].Y;
                double u = to[i].X, v = to[i].Y;
                sxx += x * x; sxy += x * y; sx += x;
                syy += y * y; sy += y;
                bx0 += x * u; bx1 += y * u; bx2 += u;
                by0 += x * v; by1 += y * v; by2 += v;
            }

            double[,] m = { { sxx, sxy, sx }, { sxy, syy, sy }, { sx, sy, s1 } };
            double[] row1 = Solve3(m, new[] { bx0, bx1, bx2 });
            double[] row2 = Solve3(m, new[] { by0, by1, by2 });
            if (row1 == null || row2 == null) return FitSimilarity(from, to);

            return new Transform2D
            {
                A = row1[0], B = row1[1], Tx = row1[2],
                C = row2[0], D = row2[1], Ty = row2[2]
            };
        }

        private static double[] Solve3(double[,] mIn, double[] bIn)
        {
            double[,] m = (double[,])mIn.Clone();
            double[] b = (double[])bIn.Clone();

            for (int col = 0; col < 3; col++)
            {
                int pivot = col;
                for (int r = col + 1; r < 3; r++)
                    if (Math.Abs(m[r, col]) > Math.Abs(m[pivot, col])) pivot = r;
                if (Math.Abs(m[pivot, col]) < 1e-12) return null;

                if (pivot != col)
                {
                    for (int c = 0; c < 3; c++)
                    {
                        double tmp = m[col, c]; m[col, c] = m[pivot, c]; m[pivot, c] = tmp;
                    }
                    double tb = b[col]; b[col] = b[pivot]; b[pivot] = tb;
                }

                for (int r = col + 1; r < 3; r++)
                {
                    double f = m[r, col] / m[col, col];
                    for (int c = col; c < 3; c++) m[r, c] -= f * m[col, c];
                    b[r] -= f * b[col];
                }
            }

            double[] x = new double[3];
            for (int r = 2; r >= 0; r--)
            {
                double sum = b[r];
                for (int c = r + 1; c < 3; c++) sum -= m[r, c] * x[c];
                x[r] = sum / m[r, r];
            }
            return x;
        }

        public Transform2D Clone()
        {
            return (Transform2D)MemberwiseClone();
        }

        public override string ToString()
        {
            return string.Format("scale={0:0.0000}  rot={1:0.000} deg  offset=({2:0.0},{3:0.0})",
                Scale, RotationDeg, Tx, Ty);
        }
    }
}
