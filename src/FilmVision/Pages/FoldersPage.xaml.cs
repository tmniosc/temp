using System.IO;
using System.Windows;
using System.Windows.Controls;
using FilmVision.Core;
using FilmVision.Util;

namespace FilmVision.Pages;

/// <summary>Where Film Vision keeps its files (models, settings, saved frames, results, logs, servo models, DINOv2):
/// each folder's place and an Open button. Was a tab of the Device page.</summary>
public partial class FoldersPage : UserControl
{
    public FoldersPage()
    {
        InitializeComponent();
        // the places are read when the page is shown: Saved frames follows the Device page's folder
        IsVisibleChanged += (_, _) => { if (IsVisible) ShowPlaces(); };
    }

    private void ShowPlaces()
    {
        foreach (TextBlock place in Rows.Children.OfType<TextBlock>().Where(t => t.Tag is string))
            place.Text = FolderOf((string)place.Tag);
    }

    private static string FolderOf(string tag) => tag switch
    {
        "models" => AppPaths.ModelDirectory,
        "settings" => AppPaths.SettingsDirectory,
        "frames" => AppSettings.Current.SaveFolder,
        "results" => AppPaths.ResultDirectory,
        "logs" => AppLog.Folder,
        "servo" => AppPaths.ServoModelDirectory,
        _ => Path.Combine(AppPaths.BaseDirectory, "Onnx"),
    };

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        string path = FolderOf((sender as Button)?.Tag as string ?? "");
        try
        {
            Directory.CreateDirectory(path);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch (Exception ex) { AppLog.Warn("UI", "The folder could not be opened: " + ex.Message); }
    }
}
