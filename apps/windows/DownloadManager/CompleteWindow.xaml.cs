using System.Diagnostics;
using DownloadManager.Models;
using DownloadManager.Services;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;

namespace DownloadManager;

/// <summary>
/// The small "Download complete" window shown when a download finishes (like IDM's): open the file, open its folder
/// with the file selected, or close. Its own window, so it appears even when the main window is hidden in the tray.
/// </summary>
public sealed partial class CompleteWindow : Window
{
    private static int _open; // windows currently shown, used to stagger new ones

    private readonly string _path;
    private readonly string _dir;

    public CompleteWindow(DownloadItem item)
    {
        _path = item.FullPath;
        _dir = item.Dir;
        InitializeComponent();
        Title = "Download complete";

        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        var icon = Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");
        if (File.Exists(icon)) AppWindow.SetIcon(icon);
        if (AppWindowTitleBar.IsCustomizationSupported())
        {
            var bar = AppWindow.TitleBar;
            var bg = Windows.UI.Color.FromArgb(255, 13, 15, 23);
            bar.BackgroundColor = bar.InactiveBackgroundColor = bar.ButtonBackgroundColor = bar.ButtonInactiveBackgroundColor = bg;
            bar.ForegroundColor = bar.ButtonForegroundColor = Microsoft.UI.Colors.White;
        }
        var scale = NativeMethods.GetDpiForWindow(hwnd) / 96.0;
        AppWindow.Resize(new Windows.Graphics.SizeInt32((int)(520 * scale), (int)(250 * scale)));
        if (AppWindow.Presenter is OverlappedPresenter p)
        {
            p.IsAlwaysOnTop = true;
            p.IsResizable = false;
            p.IsMaximizable = false;
            p.IsMinimizable = false;
        }
        // Bottom-right corner like a notification, stepping up for each window already open.
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        var step = (int)(30 * scale) * (_open % 6);
        AppWindow.Move(new Windows.Graphics.PointInt32(
            area.X + area.Width - AppWindow.Size.Width - (int)(16 * scale) - step,
            area.Y + area.Height - AppWindow.Size.Height - (int)(16 * scale) - step));
        _open++;
        Closed += (_, _) => _open--;

        NameText.Text = item.Filename;
        PathText.Text = (item.Size is { } size ? Fmt.Bytes(size) + "  ·  " : "") + item.Dir;
        if (!File.Exists(_path))
        {
            OpenButton.IsEnabled = false;
            ErrorText.Text = "The file is no longer at this location.";
        }

        var esc = new KeyboardAccelerator { Key = Windows.System.VirtualKey.Escape };
        esc.Invoked += (_, e) => { Close(); e.Handled = true; };
        Root.KeyboardAccelerators.Add(esc);

        // Shown without stealing typing focus from what the user is doing is not possible for a normal window, so just
        // bring it to the front; it stays on top until closed.
        Activate();
    }

    private void Open_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(_path) { UseShellExecute = true });
            Close();
        }
        catch (Exception ex) { ErrorText.Text = "Could not open the file: " + ex.Message; }
    }

    private void Folder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (File.Exists(_path)) Process.Start("explorer.exe", $"/select,\"{_path}\"");
            else if (Directory.Exists(_dir)) Process.Start("explorer.exe", $"\"{_dir}\"");
            else { ErrorText.Text = "That folder does not exist."; return; }
            Close();
        }
        catch (Exception ex) { ErrorText.Text = "Could not open the folder: " + ex.Message; }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
