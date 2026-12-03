// Ported from the Solder Vision project. Differences: the picture is moved with the right (or middle) button so
// a left click stays free for picking, SourceScale tells the read-out how much the shown bitmap was reduced, and
// one shape (a turned box or an ellipse) can be shown that the operator moves and resizes with the left button
// (the page decides what it means).
#nullable disable
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace FilmVision.Controls
{
    /// <summary>What the operator grabbed of the edit box, and where the pointer is in image pixels.</summary>
    public sealed class EditBoxDragEventArgs : EventArgs
    {
        /// <summary>
        /// 0-3 = corner handle, 4-7 = handle of the side that starts at corner 0-3 (in the order the handles
        /// were given), 8 = the body (move).
        /// </summary>
        public int Handle { get; set; }
        public System.Windows.Point ImagePoint { get; set; }
    }

    /// <summary>
    /// Pan and zoom viewer for large board images: mouse wheel zooms about the pointer, dragging with the right
    /// button moves the picture. Screen and image coordinates stay tied together, so a page can ask where the
    /// operator clicked.
    /// </summary>
    public partial class ImageViewer : UserControl
    {
        private bool _dragging;
        private MouseButton _dragButton;
        private System.Windows.Point _dragStart;
        private double _dragStartX;
        private double _dragStartY;
        private bool _hasFitted;

        private bool _leftDown;
        private System.Windows.Point _leftStart;

        // edit box
        private System.Windows.Point[] _editOutline;    // image pixels, in order round the shape (convex)
        private System.Windows.Point[] _editGrips;      // image pixels, the centres of the eight handles
        private Color _editColour = Color.FromRgb(0xFF, 0xE6, 0x3C);
        private bool _editDragging;
        private int _editHandle;
        private Rectangle[] _editHandles;

        public ImageViewer()
        {
            InitializeComponent();
            _editHandles = new[] { EditHandle0, EditHandle1, EditHandle2, EditHandle3, EditHandle4, EditHandle5, EditHandle6, EditHandle7 };
        }

        // ---- edit box ------------------------------------------------------------

        /// <summary>False shows the box as a plain highlight: no handles, no dragging.</summary>
        public bool EditEnabled { get; set; } = true;

        public event EventHandler<EditBoxDragEventArgs> EditDragStarted;
        public event EventHandler<EditBoxDragEventArgs> EditDragged;
        public event EventHandler<EditBoxDragEventArgs> EditDragEnded;

        /// <summary>
        /// Shows the shape over the picture, everything in image pixels. <paramref name="outline"/> runs round
        /// it in order (the four corners of a box, which may be turned, or the points of an ellipse; it must be
        /// convex). <paramref name="handles"/> are the centres of the eight handles: 0-3 the corners, 4-7 the
        /// sides that start at corner 0-3. <paramref name="colour"/> is the colour it is drawn in.
        /// </summary>
        public void ShowEditBox(System.Windows.Point[] outline, System.Windows.Point[] handles, Color colour)
        {
            if (outline == null || outline.Length < 3 || handles == null || handles.Length != 8)
            {
                HideEditBox();
                return;
            }
            _editOutline = outline;
            _editGrips = handles;
            if (colour != _editColour)
            {
                _editColour = colour;
                EditOutline.Stroke = new SolidColorBrush(colour);
                EditOutline.Fill = new SolidColorBrush(Color.FromArgb(0x18, colour.R, colour.G, colour.B));
            }
            LayoutEditBox();
        }

        public void HideEditBox()
        {
            _editOutline = null;
            _editGrips = null;
            if (_editDragging)
            {
                _editDragging = false;
                RootGrid.ReleaseMouseCapture();
            }
            LayoutEditBox();
        }

        /// <summary>Places the outline and the handles; their line width and size stay the same on screen at any zoom.</summary>
        private void LayoutEditBox()
        {
            bool visible = _editOutline != null && DisplayImage.Source != null;
            EditOutline.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;

            double zoom = Math.Max(1e-6, ScaleTx.ScaleX);
            if (visible)
            {
                PointCollection points = new PointCollection(_editOutline.Length);
                foreach (System.Windows.Point c in _editOutline) points.Add(c);
                EditOutline.Points = points;
                // One image pixel, exactly like an ROI drawn into the bitmap, so the selected ROI does not
                // look different from the rest at any zoom (user rule 2026-10-02).
                EditOutline.StrokeThickness = 1.0;
            }

            double size = 9.0 / zoom;
            for (int i = 0; i < _editHandles.Length; i++)
            {
                Rectangle handle = _editHandles[i];
                handle.Visibility = visible && EditEnabled ? Visibility.Visible : Visibility.Collapsed;
                if (!visible) continue;

                System.Windows.Point c = _editGrips[i];
                handle.Width = size;
                handle.Height = size;
                handle.StrokeThickness = 1.0 / zoom;
                Canvas.SetLeft(handle, c.X - size * 0.5);
                Canvas.SetTop(handle, c.Y - size * 0.5);
            }
        }

        /// <summary>Which part of the edit box is under a screen point: 0-7 handle, 8 body, -1 nothing.</summary>
        private int HitEditBox(System.Windows.Point screen)
        {
            if (_editOutline == null || !EditEnabled || DisplayImage.Source == null) return -1;

            for (int i = 0; i < 8; i++)
            {
                System.Windows.Point c = _editGrips[i];
                System.Windows.Point s = ToScreenPoint(c.X, c.Y);
                if (Math.Abs(s.X - screen.X) <= 8 && Math.Abs(s.Y - screen.Y) <= 8) return i;
            }

            // inside the (convex) shape: on the same side of every edge
            System.Windows.Point p = ToImagePoint(screen);
            int sign = 0;
            for (int i = 0; i < _editOutline.Length; i++)
            {
                System.Windows.Point a = _editOutline[i], b = _editOutline[(i + 1) % _editOutline.Length];
                double cross = (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X);
                int side = cross > 0 ? 1 : (cross < 0 ? -1 : 0);
                if (side == 0) continue;
                if (sign == 0) sign = side;
                else if (side != sign) return -1;
            }
            return 8;
        }

        private void RaiseEdit(EventHandler<EditBoxDragEventArgs> handler, System.Windows.Point screen)
        {
            if (handler != null)
                handler(this, new EditBoxDragEventArgs { Handle = _editHandle, ImagePoint = ToImagePoint(screen) });
        }

        public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(
            "Source", typeof(ImageSource), typeof(ImageViewer),
            new PropertyMetadata(null, OnSourceChanged));

        public ImageSource Source
        {
            get { return (ImageSource)GetValue(SourceProperty); }
            set { SetValue(SourceProperty, value); }
        }

        /// <summary>Extra text shown in the corner read-out.</summary>
        public string StatusSuffix { get; set; } = "";

        /// <summary>
        /// Camera pixels per pixel of the shown bitmap (2 when the frame is shown at half size). Only the read-out
        /// and the 1:1 button use it; clicks and <see cref="CenterOn"/> stay in pixels of the shown bitmap.
        /// </summary>
        public double SourceScale { get; set; } = 1.0;

        /// <summary>Raised with image-pixel coordinates when the operator clicks without dragging.</summary>
        /// <summary>
        /// While this is on, a left drag draws a box instead of picking: used to add an ROI by hand
        /// (user request 2026-10-05). Panning stays on the right button, so both still work.
        /// </summary>
        public bool DrawMode { get; set; }

        /// <summary>
        /// The rubber band is drawn as an ellipse inside the dragged box instead of the box itself: the ROI
        /// being added is a round one (user request 2026-10-06).
        /// </summary>
        public bool DrawRound { get; set; }

        /// <summary>A box was drawn: the two opposite corners, in image pixels.</summary>
        public event EventHandler<System.Windows.Rect> BoxDrawn;

        private bool _drawing;
        private System.Windows.Point _drawStart;
        private System.Windows.Point _drawStartScreen;

        public event EventHandler<System.Windows.Point> ImageClicked;

        /// <summary>Raised when the operator clicks beside the picture, on the empty part of the viewer.</summary>
        public event EventHandler BackgroundClicked;

        /// <summary>Raised with image-pixel coordinates as the pointer moves over the image.</summary>
        public event EventHandler<System.Windows.Point> ImageHovered;

        public double Zoom { get { return ScaleTx.ScaleX; } }

        public double ImageWidth
        {
            get { return DisplayImage.Source != null ? DisplayImage.Source.Width : 0; }
        }

        public double ImageHeight
        {
            get { return DisplayImage.Source != null ? DisplayImage.Source.Height : 0; }
        }

        private static void OnSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ImageViewer viewer = (ImageViewer)d;
            ImageSource previous = e.OldValue as ImageSource;
            ImageSource current = e.NewValue as ImageSource;

            viewer.DisplayImage.Source = current;
            viewer.EmptyText.Visibility = current == null ? Visibility.Visible : Visibility.Collapsed;
            if (current == null)
            {
                viewer.LayoutEditBox();
                viewer.UpdateInfo(null);
                return;
            }

            // A new picture of the same size keeps the zoom and position, so the operator can stay on one
            // area of the board from frame to frame.
            bool sizeChanged = previous == null ||
                Math.Abs(previous.Width - current.Width) > 0.5 ||
                Math.Abs(previous.Height - current.Height) > 0.5;

            if (sizeChanged || !viewer._hasFitted)
            {
                viewer.FitToWindow();
                viewer._hasFitted = viewer.RootGrid.ActualWidth >= 4 && viewer.RootGrid.ActualHeight >= 4;
            }
            viewer.UpdateInfo(null);
        }

        /// <summary>Scales the image so the whole board is visible.</summary>
        public void FitToWindow()
        {
            if (DisplayImage.Source == null) return;
            double vw = RootGrid.ActualWidth;
            double vh = RootGrid.ActualHeight;
            if (vw < 4 || vh < 4) return;

            double scale = Math.Min(vw / ImageWidth, vh / ImageHeight);
            if (scale <= 0 || double.IsInfinity(scale)) scale = 1;

            SetZoom(scale);
            TranslateTx.X = (vw - ImageWidth * scale) * 0.5;
            TranslateTx.Y = (vh - ImageHeight * scale) * 0.5;
            UpdateInfo(null);
        }

        /// <summary>One screen pixel per camera pixel.</summary>
        public void ZoomToActualSize()
        {
            ZoomAbout(Math.Max(SourceScale, 1e-6), new System.Windows.Point(RootGrid.ActualWidth / 2, RootGrid.ActualHeight / 2));
        }

        /// <summary>Centres the view on an image point at the given zoom.</summary>
        public void CenterOn(double imageX, double imageY, double zoom)
        {
            if (DisplayImage.Source == null) return;
            SetZoom(zoom);
            double z = ScaleTx.ScaleX;
            TranslateTx.X = RootGrid.ActualWidth * 0.5 - imageX * z;
            TranslateTx.Y = RootGrid.ActualHeight * 0.5 - imageY * z;
            UpdateInfo(null);
        }

        private void SetZoom(double zoom)
        {
            double z = Math.Max(0.01, Math.Min(64.0, zoom));
            ScaleTx.ScaleX = z;
            ScaleTx.ScaleY = z;
            RenderOptions.SetBitmapScalingMode(DisplayImage,
                z >= 2.0 ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.LowQuality);
            LayoutEditBox();
        }

        private void ZoomAbout(double newZoom, System.Windows.Point screenPoint)
        {
            double oldZoom = ScaleTx.ScaleX;
            double z = Math.Max(0.01, Math.Min(64.0, newZoom));
            if (Math.Abs(z - oldZoom) < 1e-9) return;

            double imageX = (screenPoint.X - TranslateTx.X) / oldZoom;
            double imageY = (screenPoint.Y - TranslateTx.Y) / oldZoom;

            SetZoom(z);
            TranslateTx.X = screenPoint.X - imageX * z;
            TranslateTx.Y = screenPoint.Y - imageY * z;
            UpdateInfo(screenPoint);
        }

        public System.Windows.Point ToImagePoint(System.Windows.Point screenPoint)
        {
            double z = ScaleTx.ScaleX;
            return new System.Windows.Point((screenPoint.X - TranslateTx.X) / z,
                                            (screenPoint.Y - TranslateTx.Y) / z);
        }

        public System.Windows.Point ToScreenPoint(double imageX, double imageY)
        {
            double z = ScaleTx.ScaleX;
            return new System.Windows.Point(imageX * z + TranslateTx.X, imageY * z + TranslateTx.Y);
        }

        // ---- input -------------------------------------------------------------

        private void RootGrid_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (DisplayImage.Source == null) return;
            double factor = e.Delta > 0 ? 1.2 : 1 / 1.2;
            ZoomAbout(ScaleTx.ScaleX * factor, e.GetPosition(RootGrid));
            e.Handled = true;
        }

        private void RootGrid_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (DisplayImage.Source == null) return;
            Focus();

            if (e.ChangedButton == MouseButton.Right || e.ChangedButton == MouseButton.Middle)
            {
                _dragging = true;
                _dragButton = e.ChangedButton;
                _dragStart = e.GetPosition(RootGrid);
                _dragStartX = TranslateTx.X;
                _dragStartY = TranslateTx.Y;
                RootGrid.CaptureMouse();
                e.Handled = true;
            }
            else if (e.ChangedButton == MouseButton.Left)
            {
                System.Windows.Point p = e.GetPosition(RootGrid);

                if (DrawMode)
                {
                    _drawing = true;
                    _drawStartScreen = p;
                    _drawStart = ToImagePoint(p);
                    ShowBand(_drawStart, _drawStart);
                    RootGrid.CaptureMouse();
                    e.Handled = true;
                    return;
                }

                int hit = HitEditBox(p);
                if (hit >= 0)
                {
                    _editDragging = true;
                    _editHandle = hit;
                    RootGrid.CaptureMouse();
                    RaiseEdit(EditDragStarted, p);
                    e.Handled = true;
                    return;
                }

                _leftDown = true;
                _leftStart = p;
            }
        }

        /// <summary>The pointer says what the part of the edit box under it will do when it is dragged.</summary>
        private void ShowEditCursor(System.Windows.Point screen)
        {
            if (!EditEnabled || _editOutline == null) { RootGrid.Cursor = null; return; }

            switch (HitEditBox(screen))
            {
                case 0: case 2: RootGrid.Cursor = Cursors.SizeNWSE; break;   // corners
                case 1: case 3: RootGrid.Cursor = Cursors.SizeNESW; break;
                case 4: case 6: RootGrid.Cursor = Cursors.SizeNS; break;     // sides
                case 5: case 7: RootGrid.Cursor = Cursors.SizeWE; break;
                case 8: RootGrid.Cursor = Cursors.SizeAll; break;            // the ROI itself
                default: RootGrid.Cursor = null; break;
            }
        }

        private void RootGrid_MouseMove(object sender, MouseEventArgs e)
        {
            System.Windows.Point p = e.GetPosition(RootGrid);

            if (_dragging)
            {
                TranslateTx.X = _dragStartX + (p.X - _dragStart.X);
                TranslateTx.Y = _dragStartY + (p.Y - _dragStart.Y);
            }
            else if (_drawing)
            {
                ShowBand(_drawStart, ToImagePoint(p));
            }
            else if (_editDragging)
            {
                RaiseEdit(EditDragged, p);
            }
            else
            {
                ShowEditCursor(p);
            }

            UpdateInfo(p);

            EventHandler<System.Windows.Point> hovered = ImageHovered;
            if (hovered != null && DisplayImage.Source != null) hovered(this, ToImagePoint(p));
        }

        private void RootGrid_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (_dragging && e.ChangedButton == _dragButton)
            {
                _dragging = false;
                RootGrid.ReleaseMouseCapture();
                e.Handled = true;
                return;
            }

            if (_drawing && e.ChangedButton == MouseButton.Left)
            {
                _drawing = false;
                RootGrid.ReleaseMouseCapture();
                DrawBand.Visibility = Visibility.Collapsed;
                e.Handled = true;

                System.Windows.Point upAt = e.GetPosition(RootGrid);
                System.Windows.Point end = ToImagePoint(upAt);
                double x0 = Math.Min(_drawStart.X, end.X), x1 = Math.Max(_drawStart.X, end.X);
                double y0 = Math.Min(_drawStart.Y, end.Y), y1 = Math.Max(_drawStart.Y, end.Y);

                // A click with no drag is not a box: it picks, exactly as it does outside draw mode. Measured
                // in screen pixels, because at a small zoom the shake of a click is several image pixels.
                if (Math.Abs(upAt.X - _drawStartScreen.X) <= 3 && Math.Abs(upAt.Y - _drawStartScreen.Y) <= 3)
                {
                    RaiseClick(upAt);
                    return;
                }
                if (x1 - x0 < 2 || y1 - y0 < 2) return;

                EventHandler<System.Windows.Rect> drawn = BoxDrawn;
                if (drawn != null) drawn(this, new System.Windows.Rect(x0, y0, x1 - x0, y1 - y0));
                return;
            }

            if (_editDragging && e.ChangedButton == MouseButton.Left)
            {
                _editDragging = false;
                RootGrid.ReleaseMouseCapture();
                RaiseEdit(EditDragEnded, e.GetPosition(RootGrid));
                e.Handled = true;
                return;
            }

            if (_leftDown && e.ChangedButton == MouseButton.Left)
            {
                _leftDown = false;
                if (DisplayImage.Source == null) return;

                System.Windows.Point up = e.GetPosition(RootGrid);
                if (Math.Abs(up.X - _leftStart.X) > 3 || Math.Abs(up.Y - _leftStart.Y) > 3) return;

                RaiseClick(up);
            }
        }

        /// <summary>A left click: on the picture it picks, beside the picture it clears the pick.</summary>
        private void RaiseClick(System.Windows.Point screen)
        {
            if (DisplayImage.Source == null) return;

            System.Windows.Point image = ToImagePoint(screen);
            if (image.X >= 0 && image.Y >= 0 && image.X < ImageWidth && image.Y < ImageHeight)
            {
                EventHandler<System.Windows.Point> clicked = ImageClicked;
                if (clicked != null) clicked(this, image);
            }
            else
            {
                EventHandler outside = BackgroundClicked;
                if (outside != null) outside(this, EventArgs.Empty);
            }
        }

        /// <summary>The rubber band, in image pixels (the zoom layer is in those units).</summary>
        private void ShowBand(System.Windows.Point a, System.Windows.Point b)
        {
            double x0 = Math.Min(a.X, b.X), y0 = Math.Min(a.Y, b.Y);
            Canvas.SetLeft(DrawBand, x0);
            Canvas.SetTop(DrawBand, y0);
            DrawBand.Width = Math.Max(1, Math.Abs(b.X - a.X));
            DrawBand.Height = Math.Max(1, Math.Abs(b.Y - a.Y));
            DrawBand.RadiusX = DrawRound ? DrawBand.Width * 0.5 : 0;
            DrawBand.RadiusY = DrawRound ? DrawBand.Height * 0.5 : 0;
            DrawBand.StrokeThickness = 1.5 / Math.Max(0.0001, ScaleTx.ScaleX);
            DrawBand.Visibility = Visibility.Visible;
        }

        private void RootGrid_MouseLeave(object sender, MouseEventArgs e)
        {
            _leftDown = false;
            if (_dragging && !RootGrid.IsMouseCaptured) _dragging = false;
            if (_editDragging && !RootGrid.IsMouseCaptured) _editDragging = false;
        }

        private void RootGrid_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (!_hasFitted && DisplayImage.Source != null)
            {
                FitToWindow();
                _hasFitted = RootGrid.ActualWidth >= 4 && RootGrid.ActualHeight >= 4;
            }
        }

        /// <summary>
        /// The frame line and the wheel/drag hint were removed from the viewer (user request 2026-10-05),
        /// so there is nothing to write; the callers are left in place.
        /// </summary>
        private void UpdateInfo(System.Windows.Point? screenPoint)
        {
        }

        /// <summary>A page's own buttons for this picture, shown left of Fit / + / - (the Test page's Regions).</summary>
        public object? Tools
        {
            get { return ToolSlot.Content; }
            set { ToolSlot.Content = value; }
        }

        /// <summary>The 1:1 / + / - buttons. Off on a production page; Fit always stays.</summary>
        public bool ShowZoomButtons
        {
            get { return ZoomButtons.Visibility == Visibility.Visible; }
            set { ZoomButtons.Visibility = value ? Visibility.Visible : Visibility.Collapsed; }
        }

        private void Fit_Click(object sender, RoutedEventArgs e) { FitToWindow(); }


        private void ZoomIn_Click(object sender, RoutedEventArgs e)
        {
            ZoomAbout(ScaleTx.ScaleX * 1.4, new System.Windows.Point(RootGrid.ActualWidth / 2, RootGrid.ActualHeight / 2));
        }

        private void ZoomOut_Click(object sender, RoutedEventArgs e)
        {
            ZoomAbout(ScaleTx.ScaleX / 1.4, new System.Windows.Point(RootGrid.ActualWidth / 2, RootGrid.ActualHeight / 2));
        }
    }
}
