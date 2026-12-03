using DownloadManager.Models;
using DownloadManager.Services;
using DownloadManager.ViewModels;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Storage.Pickers;

namespace DownloadManager;

/// <summary>
/// The small "Download File Info" window shown for a download grabbed from the browser (like IDM's): pick the name,
/// category and folder for this one download, then start it, put it in the queue for later, or cancel.
/// It is its own window so it appears even when the main window is hidden in the tray.
/// </summary>
public sealed partial class CaptureWindow : Window
{
    private sealed record CategoryChoice(int? Id, string Name, string? SaveDir)
    {
        public override string ToString() => Name;
    }

    private static int _open; // windows currently shown, used to stagger new ones so they do not hide each other

    private readonly MainViewModel _vm;
    private readonly CaptureRequestDto _req;
    private SuggestDto? _suggest;
    private bool _nameEdited;
    private bool _folderEdited;
    private bool _programmatic; // true while the code (not the user) changes a box

    public CaptureWindow(MainViewModel vm, CaptureRequestDto req)
    {
        _vm = vm;
        _req = req;
        InitializeComponent();
        Title = "Download File Info";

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
        AppWindow.Resize(new Windows.Graphics.SizeInt32((int)(580 * scale), (int)(470 * scale)));
        if (AppWindow.Presenter is OverlappedPresenter p)
        {
            p.IsAlwaysOnTop = true; // shows over the browser even though this program is not the foreground one
            p.IsResizable = false;
            p.IsMaximizable = false;
            p.IsMinimizable = false;
        }
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        var step = (int)(30 * scale) * (_open % 6);
        AppWindow.Move(new Windows.Graphics.PointInt32(
            area.X + (area.Width - AppWindow.Size.Width) / 2 + step,
            area.Y + (area.Height - AppWindow.Size.Height) / 2 + step));
        _open++;
        Closed += (_, _) => _open--;

        UrlText.Text = req.Url;
        ToolTipService.SetToolTip(UrlText, req.Url);
        _programmatic = true;
        NameBox.Text = req.Filename ?? GuessName(req.Url);
        FolderBox.Text = vm.DefaultDir;
        CategoryBox.Items.Add(new CategoryChoice(null, "Automatic (by file type)", null));
        foreach (var c in vm.CategoryList) CategoryBox.Items.Add(new CategoryChoice(c.Id, c.Name, c.SaveDir));
        CategoryBox.SelectedIndex = 0;
        _programmatic = false;
        InfoText.Text = "Checking the file…";

        var esc = new KeyboardAccelerator { Key = Windows.System.VirtualKey.Escape };
        esc.Invoked += (_, e) => { Close(); e.Handled = true; };
        Root.KeyboardAccelerators.Add(esc);

        Activate();
        NativeMethods.SetForegroundWindow(hwnd);
        _ = SuggestAsync();
    }

    private static string GuessName(string url)
    {
        try
        {
            var name = Uri.UnescapeDataString(Path.GetFileName(new Uri(url).AbsolutePath));
            return string.IsNullOrWhiteSpace(name) ? "download" : name;
        }
        catch { return "download"; }
    }

    /// <summary>Asks the core for the real file name, size and folder (a request to the server, so it can take a moment).</summary>
    private async Task SuggestAsync()
    {
        try
        {
            var s = await _vm.SuggestAsync(_req.Url, _req.Headers, _req.Filename);
            _suggest = s;
            _programmatic = true;
            if (!_nameEdited) NameBox.Text = s.Filename;
            if (!_folderEdited && SelectedCategory.Id is null) FolderBox.Text = s.Dir;
            _programmatic = false;
            var category = s.CategoryId is { } id ? _vm.CategoryList.FirstOrDefault(c => c.Id == id)?.Name : null;
            InfoText.Text = string.Join("  ·  ", new[]
            {
                s.Size is { } size ? Fmt.Bytes(size) : "Size unknown",
                s.Resumable ? "can be paused and resumed" : "cannot be resumed",
                category is null ? null : "Category: " + category,
            }.Where(x => x is not null));
        }
        catch (Exception ex)
        {
            _programmatic = false;
            InfoText.Text = "Could not read the file details (" + ex.Message + "). It can still be downloaded.";
        }
    }

    private CategoryChoice SelectedCategory => CategoryBox.SelectedItem as CategoryChoice ?? new CategoryChoice(null, "", null);

    private void NameBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_programmatic) _nameEdited = true;
    }

    private void FolderBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_programmatic) _folderEdited = true;
    }

    /// <summary>Picking a category moves the folder to that category's folder, unless the user typed one already.</summary>
    private void CategoryBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_programmatic || _folderEdited || CategoryBox.SelectedItem is not CategoryChoice c) return;
        _programmatic = true;
        FolderBox.Text = c.Id is null
            ? _suggest?.Dir ?? _vm.DefaultDir
            : c.SaveDir ?? Path.Combine(_vm.DefaultDir, c.Name);
        _programmatic = false;
    }

    private async void Browse_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FolderPicker { SuggestedStartLocation = PickerLocationId.Downloads };
        picker.FileTypeFilter.Add("*");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
        var folder = await picker.PickSingleFolderAsync();
        if (folder is null) return;
        FolderBox.Text = folder.Path; // a user's choice: raises TextChanged, which marks the folder as edited
    }

    private async void Start_Click(object sender, RoutedEventArgs e) => await DecideAsync(startNow: true);
    private async void Later_Click(object sender, RoutedEventArgs e) => await DecideAsync(startNow: false);
    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();

    private async Task DecideAsync(bool startNow)
    {
        var folder = FolderBox.Text.Trim();
        if (folder.Length > 0 && (!Path.IsPathRooted(folder) || folder.IndexOfAny(Path.GetInvalidPathChars()) >= 0))
        {
            InfoText.Text = "Enter a full folder path, for example D:\\Downloads.";
            return;
        }
        StartButton.IsEnabled = LaterButton.IsEnabled = false;
        try
        {
            var name = NameBox.Text.Trim();
            // The folder is only sent when the user chose one, so the category's own folder (and later changes to it) still apply.
            await _vm.AddFileAsync(_req.Url, startNow, SelectedCategory.Id, _folderEdited && folder.Length > 0 ? folder : null,
                name.Length > 0 ? name : null, _req.Headers);
            if (DontAskBox.IsChecked == true) await _vm.SetAskOnCaptureAsync(false);
            Close();
        }
        catch (Exception ex)
        {
            InfoText.Text = "Could not add the download: " + ex.Message;
            StartButton.IsEnabled = LaterButton.IsEnabled = true;
        }
    }
}
