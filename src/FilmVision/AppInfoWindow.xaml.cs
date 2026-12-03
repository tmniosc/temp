using System.IO;
using System.Windows;

namespace FilmVision;

/// <summary>The INFO button's window: the company that makes the software, its logo, the version, the release day.</summary>
public partial class AppInfoWindow : Window
{
    public AppInfoWindow()
    {
        InitializeComponent();

        VersionLine.Text = "Version " + (typeof(AppInfoWindow).Assembly.GetName().Version?.ToString(3) ?? "");
        // released the day this exe was built
        string? exe = Environment.ProcessPath;
        ReleaseLine.Text = exe != null && File.Exists(exe) ? $"Released {File.GetLastWriteTime(exe):yyyy-MM-dd}" : "";
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    /// <summary>No title bar: a drag anywhere on the window moves it.</summary>
    private void Window_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        if (e.ButtonState == System.Windows.Input.MouseButtonState.Pressed) DragMove();
    }

    private void Window_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Escape) Close();
    }
}
