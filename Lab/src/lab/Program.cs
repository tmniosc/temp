namespace LineCameraLab;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        LogCrashes();
        ApplicationConfiguration.Initialize();
        Application.Run(new LabForm());
    }

    /// <summary>An exception nothing caught is written to %LOCALAPPDATA%\LineCameraLab\Lab\crash.log before the window
    /// goes, so a window that closed by itself says why.</summary>
    private static void LogCrashes()
    {
        static void Write(object? e)
        {
            try
            {
                string folder = LabApp.DataFolderOf(LabForm.Part);
                Directory.CreateDirectory(folder);
                File.AppendAllText(Path.Combine(folder, "crash.log"), $"{DateTime.Now:s} {e}{Environment.NewLine}{Environment.NewLine}");
            }
            catch (IOException) { }
        }
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) =>
        {
            Write(e.Exception);
            MessageBox.Show(e.Exception.Message, "Line camera lab - error (written to crash.log)", MessageBoxButtons.OK, MessageBoxIcon.Error);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Write(e.ExceptionObject);
        TaskScheduler.UnobservedTaskException += (_, e) => { Write(e.Exception); e.SetObserved(); };
    }
}
