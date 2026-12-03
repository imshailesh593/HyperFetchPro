using DownloadManager.Services;
using Microsoft.UI.Xaml;

namespace DownloadManager;

public partial class App : Application
{
    private Window? _window;

    public App()
    {
        InitializeComponent();
        UnhandledException += (_, e) =>
        {
            LogCrash(e.Exception);
            e.Handled = false;
        };
    }

    // Held for the life of the process: only one copy runs, so a second launch cannot start a second engine.
    private static Mutex? _singleInstance;

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            // "--quit": used by the installer and uninstaller to close the copy that is running (hidden in the tray), cleanly.
            if (Environment.GetCommandLineArgs().Contains("--quit"))
            {
                TrayIcon.AskRunningInstanceToQuit();
                Exit();
                return;
            }

            // A custom data folder (DM_DATA_DIR: tests, portable copies) is its own app and may run beside the real one.
            if (Environment.GetEnvironmentVariable("DM_DATA_DIR") is null)
            {
                _singleInstance = new Mutex(true, @"Local\HyperFetchPro.Main", out var first);
                if (!first)
                {
                    TrayIcon.AskRunningInstanceToShow(); // it may be hidden in the tray
                    Exit();
                    return;
                }
            }

            _window = new MainWindow();
            // Started by Windows at sign-in (--minimized): never show the window, only the tray icon, so the browser hand-off
            // works without anything getting in the way. Clicking the icon opens it.
            if (!Environment.GetCommandLineArgs().Contains("--minimized")) _window.Activate();
        }
        catch (Exception ex)
        {
            LogCrash(ex);
            throw;
        }
    }

    /// <summary>Writes unhandled exceptions to %LOCALAPPDATA%\DownloadManager\crash.log.</summary>
    private static void LogCrash(Exception ex)
    {
        try
        {
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DownloadManager");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "crash.log"), $"[{DateTime.Now:O}]\n{ex}\n\n");
        }
        catch { /* nothing else we can do */ }
    }
}
