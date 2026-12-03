using System;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FilmVision.Core;
using FilmVision.Inspection;
using OpenCvSharp;

namespace FilmVision.Util;

/// <summary>
/// How a picture of this machine is laid on the screen. The frame is a mirror image of the board and the
/// product travels lengthwise under the line sensor, so a raw frame reads backwards AND lies on its side.
/// Both are taken out here - the mirror first, then whole quarter turns clockwise - for the raw pictures of
/// the Test, Manual and Model pages; the levelled board pictures go through <c>BoardView.Layout</c> instead.
/// The map the overlay, the clicks and the zoom go through is moved with the picture (<see cref="Oriented"/>),
/// so an ROI still lands on its joint.
/// Display only: the frame the inspection measures and the frame that is saved are untouched.
/// </summary>
public static class ViewOrientation
{
    public static bool Mirrored => AppSettings.Current.Vision.ModelViewMirrored;

    /// <summary>Quarter turns clockwise, 0 to 3.</summary>
    public static int Quarters => Wrap(AppSettings.Current.Vision.ViewRotationQuarters);

    /// <summary>True while the picture is moved at all; nothing is copied when it is false.</summary>
    public static bool Enabled => Mirrored || Quarters != 0;

    /// <summary>Raised when the setting is changed, so the picture already on the screen follows at once.</summary>
    public static event Action? Changed;

    public static void NotifyChanged() => Changed?.Invoke();

    public static int Wrap(int quarters) => ((quarters % 4) + 4) % 4;

    /// <summary>"Mirror, 90 degrees anticlockwise" - what the Device page and the dialog show.</summary>
    public static string Describe(bool mirrored, int quarters)
    {
        string turn = Wrap(quarters) switch
        {
            1 => "90 degrees clockwise",
            2 => "180 degrees",
            3 => "90 degrees anticlockwise",
            _ => "no turn"
        };
        return (mirrored ? "Mirror, " : "No mirror, ") + turn;
    }

    // ------------------------------------------------------------------ the picture

    /// <summary>The frame as it should be looked at, for a viewer that takes a WPF bitmap.</summary>
    public static BitmapSource? ForDisplay(BitmapSource? source) => ForDisplay(source, Mirrored, Quarters);

    public static BitmapSource? ForDisplay(BitmapSource? source, bool mirrored, int quarters)
    {
        quarters = Wrap(quarters);
        if (source == null || (!mirrored && quarters == 0)) return source;

        var group = new TransformGroup();
        if (mirrored) group.Children.Add(new ScaleTransform(-1, 1));
        if (quarters != 0) group.Children.Add(new RotateTransform(90.0 * quarters));

        var shown = new TransformedBitmap(source, group);
        shown.Freeze();
        return shown;
    }

    /// <summary>
    /// The same for a picture that is still an OpenCV image, BEFORE anything is drawn on it - moving it
    /// afterwards would mirror and turn the ROI names with it. Returns the picture itself when the setting
    /// is off, and a NEW image otherwise, which the caller owns.
    /// </summary>
    public static Mat Orient(Mat picture)
    {
        if (picture == null || picture.Empty() || !Enabled) return picture!;

        Mat shown = new Mat();
        if (Mirrored) Cv2.Flip(picture, shown, FlipMode.Y);
        else shown = picture.Clone();

        if (Quarters != 0)
        {
            RotateFlags flag = Quarters switch
            {
                1 => RotateFlags.Rotate90Clockwise,
                2 => RotateFlags.Rotate180,
                _ => RotateFlags.Rotate90Counterclockwise
            };
            Mat turned = new Mat();
            Cv2.Rotate(shown, turned, flag);
            shown.Dispose();
            shown = turned;
        }

        return shown;
    }

    // ------------------------------------------------------------------ the map

    /// <summary>Source picture pixel -> pixel of the picture that is shown.</summary>
    public static Transform2D PictureMap(double width, double height)
    {
        Transform2D t = Mirrored
            ? new Transform2D { A = -1, B = 0, Tx = width - 1, C = 0, D = 1, Ty = 0 }   // x -> width - 1 - x
            : Transform2D.Identity();

        // The mirrored picture is still width x height; the quarter turns clockwise come after it.
        Transform2D? turn = Quarters switch
        {
            1 => new Transform2D { A = 0, B = -1, Tx = height - 1, C = 1, D = 0, Ty = 0 },     // (x,y) -> (h-1-y, x)
            2 => new Transform2D { A = -1, B = 0, Tx = width - 1, C = 0, D = -1, Ty = height - 1 },
            3 => new Transform2D { A = 0, B = 1, Tx = 0, C = -1, D = 0, Ty = width - 1 },      // (x,y) -> (y, w-1-x)
            _ => null
        };

        return turn == null ? t : Transform2D.Compose(turn, t);
    }

    /// <summary>
    /// A map that ends in the source picture (board mm -> picture pixel, or camera pixel -> picture pixel)
    /// carried over to the picture that is shown. <paramref name="width"/> and <paramref name="height"/> are
    /// the size of the picture BEFORE it was oriented.
    /// </summary>
    public static Transform2D Oriented(Transform2D toPicture, double width, double height)
    {
        return Transform2D.Compose(PictureMap(width, height), toPicture);
    }

    /// <summary>The size the picture has after <see cref="Orient"/>: a quarter turn swaps the two.</summary>
    public static (double Width, double Height) ShownSize(double width, double height)
    {
        return Quarters % 2 == 0 ? (width, height) : (height, width);
    }
}
