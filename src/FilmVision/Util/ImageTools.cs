// Ported unchanged from the Solder Vision project (D:\HAENGSUNG\Solder Vision); only the namespace root differs.
#nullable disable
using System;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenCvSharp;
using OpenCvSharp.WpfExtensions;

namespace FilmVision.Util
{
    /// <summary>Bridges OpenCV images into WPF.</summary>
    public static class ImageTools
    {
        /// <summary>
        /// Converts a BGR image into a frozen bitmap, which is safe to hand to the UI
        /// thread from anywhere.
        /// </summary>
        public static BitmapSource ToBitmapSource(Mat bgr)
        {
            if (bgr == null || bgr.Empty()) return null;
            BitmapSource source = BitmapSourceConverter.ToBitmapSource(bgr);
            if (source.CanFreeze) source.Freeze();
            return source;
        }

        /// <summary>Loads an image file as BGR, returning null when it cannot be read.</summary>
        public static Mat LoadBgr(string path)
        {
            try
            {
                Mat m = Cv2.ImRead(path, ImreadModes.Color);
                return m == null || m.Empty() ? null : m;
            }
            catch
            {
                return null;
            }
        }

        public static void SaveJpeg(Mat bgr, string path, int quality = 90)
        {
            Cv2.ImWrite(path, bgr, new[] { (int)ImwriteFlags.JpegQuality, quality });
        }

        /// <summary>Scales an image so its longest edge is at most <paramref name="maxEdge"/>.</summary>
        public static Mat LimitSize(Mat src, int maxEdge)
        {
            int longest = Math.Max(src.Width, src.Height);
            if (longest <= maxEdge) return src.Clone();

            double scale = (double)maxEdge / longest;
            Mat dst = new Mat();
            Cv2.Resize(src, dst, new Size(0, 0), scale, scale, InterpolationFlags.Area);
            return dst;
        }

        public static Color ToWpfColor(Scalar bgr)
        {
            return Color.FromRgb((byte)bgr.Val2, (byte)bgr.Val1, (byte)bgr.Val0);
        }
    }
}
