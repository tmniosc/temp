using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using FilmVision.Devices;
using FilmVision.Pages;

namespace FilmVision;

public partial class MainWindow : Window
{
    private readonly LineScanCamera _cam = LineScanCamera.Instance;
    private readonly TestPage _testPage = new();
    private readonly ModelPage _modelPage = new();
    private readonly DevicePage _devicePage = new();
    private readonly ManualPage _manualPage = new();
    private readonly SystemLogPage _systemLogPage = new();
    private readonly FoldersPage _foldersPage = new();
    private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(1) };

    public MainWindow()
    {
        InitializeComponent();

        PageHost.Content = _testPage;

        _cam.StateChanged += OnCameraStateChanged;
        ApplyState(_cam.State, _cam.StateMessage);

        // the servo pill follows connect / close at once, and the Servo ON / running state with the clock
        Motion.ServoSystem servo = Motion.ServoSystem.Instance;
        servo.Changed += () => Dispatcher.BeginInvoke(ApplyServoState);
        ApplyServoState();

        _clock.Tick += (_, _) =>
        {
            ClockText.Text = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            ApplyServoState();
        };
        _clock.Start();

        VersionText.Text = "v" + (typeof(MainWindow).Assembly.GetName().Version?.ToString(3) ?? "");
        if (Core.AutomationServer.Enabled) _automation = new Core.AutomationServer(this);
    }

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (PageHost == null) return;

        if (ReferenceEquals(sender, NavTest)) PageHost.Content = _testPage;
        else if (ReferenceEquals(sender, NavModel)) PageHost.Content = _modelPage;
        else if (ReferenceEquals(sender, NavDevice)) PageHost.Content = _devicePage;
        else if (ReferenceEquals(sender, NavManual)) PageHost.Content = _manualPage;
        else if (ReferenceEquals(sender, NavSystemLog)) PageHost.Content = _systemLogPage;
        else if (ReferenceEquals(sender, NavFolders)) PageHost.Content = _foldersPage;
    }

    private void OnCameraStateChanged(CameraState state, string message)
    {
        Dispatcher.BeginInvoke(() => ApplyState(state, message));
    }

    private void ApplyState(CameraState state, string message)
    {
        Brush dot;
        string text;
        switch (state)
        {
            case CameraState.Searching:
                dot = (Brush)FindResource("AmberBrush");
                text = "Searching";
                break;
            case CameraState.Connected:
                dot = (Brush)FindResource("GreenBrush");
                text = "Connected";
                break;
            case CameraState.Grabbing:
                dot = (Brush)FindResource("AccentBrush");
                text = "Grabbing";
                break;
            default:
                dot = (Brush)FindResource("RedBrush");
                text = "Disconnected";
                break;
        }

        CameraDot.Fill = dot;
        CameraStateText.Text = text;
        FooterText.Text = message;
        CameraPill.ToolTip = state == CameraState.Disconnected || state == CameraState.Searching
            ? "No camera"
            : string.Join(Environment.NewLine, _cam.ModelName, $"SN {_cam.SerialNumber}", $"IP {_cam.IpAddress}");
    }

    /// <summary>
    /// The servo system in the header: red not connected, amber connecting or not every axis Servo ON,
    /// green every open axis Servo ON, blue while a model or a homing runs.
    /// </summary>
    private void ApplyServoState()
    {
        Motion.ServoSystem servo = Motion.ServoSystem.Instance;
        string text;
        string brush;
        if (servo.Busy)
        {
            text = "Connecting";
            brush = "AmberBrush";
        }
        else if (!servo.Master.IsOpen)
        {
            text = "Disconnected";
            brush = "RedBrush";
        }
        else if (servo.Runner.IsRunning)
        {
            text = "Running";
            brush = "AccentBrush";
        }
        else
        {
            List<Motion.ServoAxis> axes = servo.Axes.OpenAxes;
            int on = axes.Count(a =>
            {
                try { return a.IsServoOn; }
                catch (Exception) { return false; }
            });
            text = axes.Count == 0 ? "No axis open"
                : on == axes.Count ? $"{axes.Count} axes  Servo ON"
                : on == 0 ? $"{axes.Count} axes  Servo OFF"
                : $"{axes.Count} axes  Servo ON {on}/{axes.Count}";
            brush = axes.Count > 0 && on == axes.Count ? "GreenBrush" : "AmberBrush";
        }
        ServoDot.Fill = (Brush)FindResource(brush);
        ServoText.Text = text;
        ServoFooterText.Text = "Servo: " + servo.StateMessage;
        ServoPill.ToolTip = servo.Master.IsOpen ? $"{servo.Master.DeviceName} - click for the Servo System tab" : "Click for the Servo System tab";
    }

    private AppInfoWindow? _appInfo;

    /// <summary>INFO on the rail: the App Info window, one at a time (not modal, so automation can click it and go on).</summary>
    private void AppInfo_Click(object sender, RoutedEventArgs e)
    {
        if (_appInfo != null) { _appInfo.Activate(); return; }
        _appInfo = new AppInfoWindow { Owner = this };
        _appInfo.Closed += (_, _) => _appInfo = null;
        _appInfo.Show();
    }

    private void ServoPill_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        ShowPage("device");
        _devicePage.ShowServoTab();
    }

    private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        // A drive left Servo ON stays enabled after the program has gone: ask, as ServoPci1203 does
        Motion.ServoSystem servo = Motion.ServoSystem.Instance;
        if (servo.Master.IsOpen && servo.AnyServoOn())
        {
            MessageBoxResult answer = MessageBox.Show(this,
                "The servo system is still Servo ON. The drives stay enabled after Film Vision closes.\n\n" +
                "Yes = Servo OFF, then close\nNo = close and leave the servo ON\nCancel = do not close",
                "Film Vision", MessageBoxButton.YesNoCancel, MessageBoxImage.Exclamation);
            if (answer == MessageBoxResult.Cancel)
            {
                e.Cancel = true;
                return;
            }
            servo.Close(servoOff: answer == MessageBoxResult.Yes);
        }

        _cam.StateChanged -= OnCameraStateChanged;
        _clock.Stop();
        _automation?.Dispose();
    }

    // ---- what the automation pipe reaches (Core/AutomationServer.cs), always on the UI thread

    private Core.AutomationServer? _automation;

    internal ModelPage ModelPage => _modelPage;

    /// <summary>The page shown: test, manual, model, device, systemlog or folders.</summary>
    internal object PageHostContent => PageHost.Content;

    internal string PageName => PageHost.Content switch
    {
        Pages.ModelPage => "model",
        DevicePage => "device",
        ManualPage => "manual",
        SystemLogPage => "systemlog",
        FoldersPage => "folders",
        _ => "test"
    };

    /// <summary>What a click on the left nav does.</summary>
    internal void ShowPage(string name)
    {
        RadioButton nav = name.ToLowerInvariant() switch
        {
            "test" => NavTest,
            "model" => NavModel,
            "device" or "devicesetting" or "setting" => NavDevice,  // the old names still work
            "manual" => NavManual,
            "systemlog" or "log" => NavSystemLog,
            "folders" => NavFolders,
            _ => throw new ArgumentException($"page is test, manual, model, device, systemlog or folders, not '{name}'")
        };
        nav.IsChecked = true;
    }

    internal string CameraText => CameraStateText.Text;

    /// <summary>The window a page is shown in.</summary>
    internal static MainWindow? Of(DependencyObject page) => Window.GetWindow(page) as MainWindow;

    /// <summary>What the last capture went wrong with, in the footer; empty clears it.</summary>
    internal void ShowCaptureWarning(string? text)
    {
        CaptureWarningText.Text = text ?? "";
        CaptureWarningText.ToolTip = string.IsNullOrEmpty(text) ? null : text;   // the whole of it when cut short
    }
}
