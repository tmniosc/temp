using System;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using FilmVision.Core;
using FilmVision.Util;
using Microsoft.Win32;

namespace FilmVision.Dialogs
{
    /// <summary>
    /// Turns the last frame on the screen until it stands the way the operator reads the product, and gives
    /// the chosen mirror / quarter turn back to the Device page (user request 2026-10-22). It only shows a
    /// picture: nothing is written here, and nothing the inspection measures is changed by it.
    /// </summary>
    public partial class ViewOrientationWindow : Window
    {
        /// <summary>A frame is 8192 px wide; the dialog only looks at it, so a file is decoded down to this.</summary>
        private const int PreviewWidth = 1600;

        private BitmapSource? _source;

        /// <summary>What the operator settled on.</summary>
        public bool Mirrored { get; private set; }

        /// <summary>Quarter turns clockwise, 0 to 3.</summary>
        public int Quarters { get; private set; }

        public ViewOrientationWindow(BitmapSource? source, bool mirrored, int quarters)
        {
            InitializeComponent();

            _source = source;
            Mirrored = mirrored;
            Quarters = ViewOrientation.Wrap(quarters);

            MirrorCheck.IsChecked = Mirrored;
            EmptyText.Visibility = source == null ? Visibility.Visible : Visibility.Collapsed;
            Refresh();
        }

        /// <summary>Draw the preview the way the settings on the dialog would show it.</summary>
        private void Refresh()
        {
            PreviewImage.Source = ViewOrientation.ForDisplay(_source, Mirrored, Quarters);
            StateText.Text = ViewOrientation.Describe(Mirrored, Quarters);
        }

        private void RotateLeft_Click(object sender, RoutedEventArgs e)
        {
            Quarters = ViewOrientation.Wrap(Quarters - 1);
            Refresh();
        }

        private void RotateRight_Click(object sender, RoutedEventArgs e)
        {
            Quarters = ViewOrientation.Wrap(Quarters + 1);
            Refresh();
        }

        private void Mirror_Click(object sender, RoutedEventArgs e)
        {
            Mirrored = MirrorCheck.IsChecked == true;
            Refresh();
        }

        private void Reset_Click(object sender, RoutedEventArgs e)
        {
            Mirrored = false;
            Quarters = 0;
            MirrorCheck.IsChecked = false;
            Refresh();
        }

        /// <summary>
        /// A picture from disk instead of the last frame - a saved frame, or one taken before the program was
        /// started (user request 2026-10-22). It is only what the dialog shows; the setting it produces is the
        /// same one every page uses.
        /// </summary>
        private void LoadImage_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dialog = new OpenFileDialog
            {
                Title = "Open a picture to turn",
                Filter = "Image files|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff|All files|*.*",
                InitialDirectory = AppSettings.Current.SaveFolder
            };
            if (dialog.ShowDialog() != true) return;

            try
            {
                Uri uri = new Uri(dialog.FileName);
                int width = BitmapFrame.Create(uri, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).PixelWidth;

                BitmapImage picture = new BitmapImage();
                picture.BeginInit();
                picture.UriSource = uri;
                picture.CacheOption = BitmapCacheOption.OnLoad;
                if (width > PreviewWidth) picture.DecodePixelWidth = PreviewWidth;
                picture.EndInit();
                picture.Freeze();

                _source = picture;
                EmptyText.Visibility = Visibility.Collapsed;
                Title = "View Rotation - " + Path.GetFileName(dialog.FileName);
                Refresh();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "The picture could not be opened: " + ex.Message, "Film Vision",
                                MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void Apply_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
        }
    }
}
