using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace China1.Desktop;

public static class Program
{
    [STAThread]
    public static void Main()
    {
        using var singleton = new Mutex(true, "Local\\China1.Desktop", out bool first);
        if (!first)
        {
            MessageBox.Show("China#1 is already running.", "China#1", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        app.DispatcherUnhandledException += (_, args) =>
        {
            CrashLog.Write("dispatcher", args.Exception);
            if (args.Exception is not OutOfMemoryException) args.Handled = true;
        };
        TaskScheduler.UnobservedTaskException += (_, args) => { CrashLog.Write("task", args.Exception); args.SetObserved(); };
        AppDomain.CurrentDomain.UnhandledException += (_, args) => { if (args.ExceptionObject is Exception error) CrashLog.Write("process", error); };
        app.Run(new MainWindow());
        singleton.ReleaseMutex();
    }
}
