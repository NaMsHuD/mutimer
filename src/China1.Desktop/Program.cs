using System.Threading;
using System.Windows;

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
        app.Run(new MainWindow());
        singleton.ReleaseMutex();
    }
}
