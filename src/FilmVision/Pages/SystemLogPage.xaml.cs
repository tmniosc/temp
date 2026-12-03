using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using FilmVision.Core;

namespace FilmVision.Pages;

/// <summary>Diagnostic log viewer. The page exists from startup, so it records lines even while another page is shown.</summary>
public partial class SystemLogPage : UserControl
{
    /// <summary>The on-screen list is emptied when it reaches this many lines (the log file keeps everything).</summary>
    private const int MaxLines = 1000;

    public SystemLogPage()
    {
        InitializeComponent();
        AppLog.Written += OnLogWritten;
    }

    private void OnLogWritten(string line)
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (LogList.Items.Count >= MaxLines)
            {
                LogList.Items.Clear();
            }
            LogList.Items.Add(line);
            if (AutoScrollCheck.IsChecked == true && IsVisible)
            {
                LogList.ScrollIntoView(LogList.Items[LogList.Items.Count - 1]);
            }
        });
    }

    private void Clear_Click(object sender, RoutedEventArgs e) => LogList.Items.Clear();

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        if (LogList.Items.Count == 0) return;
        try { Clipboard.SetText(string.Join(System.Environment.NewLine, LogList.Items.Cast<object>())); }
        catch (System.Exception ex) { AppLog.Warn("UI", "Copy failed: " + ex.Message); }
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(AppLog.Folder);
            Process.Start(new ProcessStartInfo { FileName = AppLog.Folder, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show("Folder could not be opened: " + ex.Message, "Film Vision", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
