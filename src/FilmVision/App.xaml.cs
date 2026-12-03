using System.Windows;
using System.Windows.Threading;
using FilmVision.Core;
using FilmVision.Devices;
using FilmVision.Models;
using FilmVision.Motion;

namespace FilmVision;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        AppLog.Cleanup();
        IoTrace.Cleanup();
        AppLog.Info("APP", $"==== Film Vision started, exe={AppContext.BaseDirectory} ====");

        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            AppLog.Error("APP", "Unhandled exception", args.ExceptionObject as Exception);

        // Release the camera on every exit path the runtime lets us see (a hard kill cannot be caught;
        // the short heartbeat timeout covers that case).
        AppDomain.CurrentDomain.ProcessExit += (_, _) => LineScanCamera.Instance.Dispose();
        SessionEnding += (_, _) => LineScanCamera.Instance.Dispose();

        AppSettings.Load();
        Inspection.PrintInspector.Threads = AppSettings.Current.Vision.InspectionThreads;      // regions judged at once
        Util.AppState.Current.LoadLastModelAsync();

        LineScanCamera cam = LineScanCamera.Instance;
        cam.PreferredSerial = AppSettings.Current.PreferredSerial;
        cam.AutoStartGrab = AppSettings.Current.AutoStartGrab;
        // On every connection, before grabbing starts: restore the saved camera setup, then tell the capture
        // monitor the frame geometry that is now in the camera.
        cam.Connected += () =>
        {
            if (AppSettings.Current.AutoApplyProfile) CameraProfileStore.ApplyOnConnect(cam);
            if (AppSettings.Current.Io.StartInFreeRun) ConveyorIo.DisableAll(cam);       // Device > Start in Free Run
            if (cam.TryGetInt("Height", out long height)) CaptureMonitor.Instance.Configure(AppSettings.Current.Io, height);
        };

        // The camera opens itself on startup; no button click required.
        cam.Start();

        // The servo system only when asked to (Device > Servo System > Connect at start): the card serves one
        // program at a time, and ServoPci1203 or Motion Utility may be the one using it.
        if (AppSettings.Current.Servo.AutoConnect)
        {
            bool servoOn = AppSettings.Current.Servo.AutoServoOn;
            Task.Run(() => ServoSystem.Instance.Connect(servoOn));
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        AppLog.Error("APP", "UI exception", e.Exception);
        MessageBox.Show("Unexpected error:\n\n" + e.Exception.Message, "Film Vision", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        LineScanCamera.Instance.Dispose();
        ServoSystem.Instance.Dispose();
        AppLog.Info("APP", "==== Film Vision closed ====");
        base.OnExit(e);
    }
}
