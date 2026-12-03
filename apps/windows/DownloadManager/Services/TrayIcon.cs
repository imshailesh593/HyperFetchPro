using System.Runtime.InteropServices;

namespace DownloadManager.Services;

/// <summary>
/// The notification-area icon, plus the window messages the app has to answer while its window can be hidden:
/// clicks on the icon, "show yourself" from a second launch, Explorer restarting, and Windows shutting down.
/// WinUI has no tray API, so this uses Shell_NotifyIcon and subclasses the main window.
/// </summary>
internal sealed class TrayIcon : IDisposable
{
    private const uint TrayMessage = 0x8001; // WM_APP + 1
    private const uint WM_LBUTTONUP = 0x202, WM_LBUTTONDBLCLK = 0x203, WM_RBUTTONUP = 0x205, WM_CONTEXTMENU = 0x7B;
    private const uint WM_QUERYENDSESSION = 0x11, WM_ENDSESSION = 0x16;
    private const uint NIM_ADD = 0, NIM_MODIFY = 1, NIM_DELETE = 2;
    private const uint NIF_MESSAGE = 1, NIF_ICON = 2, NIF_TIP = 4, NIF_INFO = 0x10;
    private const uint CmdOpen = 1, CmdExit = 2;

    private static readonly uint ShowMessage = RegisterWindowMessage("HyperFetchPro.ShowWindow");
    private static readonly uint QuitMessage = RegisterWindowMessage("HyperFetchPro.Quit");
    private readonly uint _taskbarCreated = RegisterWindowMessage("TaskbarCreated");
    private readonly IntPtr _hwnd;
    private readonly IntPtr _icon;
    private readonly string _tip;
    private readonly SubclassProc _proc; // kept in a field so the delegate is not collected while Windows can still call it
    private bool _added;
    private bool _disposed;

    /// <summary>The icon was clicked, or another copy of the app asked this one to show itself.</summary>
    public event Action? OpenRequested;
    public event Action? ExitRequested;
    /// <summary>Windows asks whether it may end the session (shutdown, or the installer replacing the app): do not refuse.</summary>
    public event Action? SessionEnding;
    /// <summary>Windows is ending the session now; the process has to leave.</summary>
    public event Action? SessionEnded;

    public TrayIcon(IntPtr window, string iconFile, string tip)
    {
        _hwnd = window;
        _tip = tip;
        _icon = File.Exists(iconFile)
            ? LoadImage(IntPtr.Zero, iconFile, 1, GetSystemMetrics(49), GetSystemMetrics(50), 0x10)
            : IntPtr.Zero;
        if (_icon == IntPtr.Zero) _icon = LoadIcon(IntPtr.Zero, (IntPtr)32512); // the stock application icon
        _proc = WndProc;
        SetWindowSubclass(_hwnd, _proc, (UIntPtr)1, UIntPtr.Zero);
        Add();
    }

    /// <summary>Asks the copy of the app that is already running to show its window (a second launch calls this, then exits).</summary>
    public static void AskRunningInstanceToShow() => PostMessage((IntPtr)0xFFFF, ShowMessage, IntPtr.Zero, IntPtr.Zero);

    /// <summary>Asks the running copy to quit properly (the installer and uninstaller launch the app with --quit).</summary>
    public static void AskRunningInstanceToQuit() => PostMessage((IntPtr)0xFFFF, QuitMessage, IntPtr.Zero, IntPtr.Zero);

    /// <summary>A speech-bubble notice from the icon (for example the first time the window is hidden).</summary>
    public void Balloon(string title, string text)
    {
        if (!_added) return;
        var d = Data();
        d.uFlags = NIF_INFO;
        d.szInfoTitle = title.Length > 63 ? title[..63] : title;
        d.szInfo = text.Length > 255 ? text[..255] : text;
        d.dwInfoFlags = 1; // NIIF_INFO
        Shell_NotifyIcon(NIM_MODIFY, ref d);
    }

    private NOTIFYICONDATA Data() => new()
    {
        cbSize = Marshal.SizeOf<NOTIFYICONDATA>(),
        hWnd = _hwnd,
        uID = 1,
        uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP,
        uCallbackMessage = TrayMessage,
        hIcon = _icon,
        szTip = _tip,
        szInfo = "",
        szInfoTitle = "",
    };

    private void Add()
    {
        var d = Data();
        _added = Shell_NotifyIcon(NIM_ADD, ref d);
    }

    private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, UIntPtr id, UIntPtr data)
    {
        try
        {
            if (msg == TrayMessage)
            {
                switch ((uint)(lParam.ToInt64() & 0xFFFF))
                {
                    case WM_LBUTTONUP or WM_LBUTTONDBLCLK: OpenRequested?.Invoke(); break;
                    case WM_RBUTTONUP or WM_CONTEXTMENU: ShowMenu(); break;
                }
                return IntPtr.Zero;
            }
            if (msg == ShowMessage) { OpenRequested?.Invoke(); return IntPtr.Zero; }
            if (msg == QuitMessage) { ExitRequested?.Invoke(); return IntPtr.Zero; }
            if (msg == _taskbarCreated) { Add(); return IntPtr.Zero; } // Explorer restarted: the icon has to be added again
            if (msg == WM_QUERYENDSESSION) { SessionEnding?.Invoke(); return (IntPtr)1; }
            if (msg == WM_ENDSESSION && wParam != IntPtr.Zero) SessionEnded?.Invoke();
        }
        catch { /* an exception must never cross back into Windows */ }
        return DefSubclassProc(hWnd, msg, wParam, lParam);
    }

    private void ShowMenu()
    {
        var menu = CreatePopupMenu();
        AppendMenu(menu, 0, (UIntPtr)CmdOpen, "Open HyperFetch Pro");
        AppendMenu(menu, 0x800, UIntPtr.Zero, null); // separator
        AppendMenu(menu, 0, (UIntPtr)CmdExit, "Exit");
        SetMenuDefaultItem(menu, CmdOpen, 0);
        GetCursorPos(out var pt);
        SetForegroundWindow(_hwnd); // without this the menu does not close when the user clicks elsewhere
        var cmd = TrackPopupMenu(menu, 0x122 /* RETURNCMD | RIGHTBUTTON | BOTTOMALIGN */, pt.X, pt.Y, 0, _hwnd, IntPtr.Zero);
        PostMessage(_hwnd, 0, IntPtr.Zero, IntPtr.Zero);
        DestroyMenu(menu);
        if (cmd == CmdOpen) OpenRequested?.Invoke();
        else if (cmd == CmdExit) ExitRequested?.Invoke();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_added)
        {
            var d = Data();
            Shell_NotifyIcon(NIM_DELETE, ref d);
        }
        RemoveWindowSubclass(_hwnd, _proc, (UIntPtr)1);
    }

    // --- Win32 ------------------------------------------------------------------------

    private delegate IntPtr SubclassProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, UIntPtr id, UIntPtr data);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATA
    {
        public int cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
        public uint dwState;
        public uint dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
        public uint uTimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
        public uint dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }

    [DllImport("shell32.dll", EntryPoint = "Shell_NotifyIconW", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool Shell_NotifyIcon(uint message, ref NOTIFYICONDATA data);

    [DllImport("comctl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowSubclass(IntPtr hWnd, SubclassProc proc, UIntPtr id, UIntPtr data);

    [DllImport("comctl32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RemoveWindowSubclass(IntPtr hWnd, SubclassProc proc, UIntPtr id);

    [DllImport("comctl32.dll")]
    private static extern IntPtr DefSubclassProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string name);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadImage(IntPtr instance, string name, uint type, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr LoadIcon(IntPtr instance, IntPtr name);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AppendMenu(IntPtr menu, uint flags, UIntPtr id, string? text);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetMenuDefaultItem(IntPtr menu, uint item, uint byPosition);

    [DllImport("user32.dll")]
    private static extern uint TrackPopupMenu(IntPtr menu, uint flags, int x, int y, int reserved, IntPtr hWnd, IntPtr rect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyMenu(IntPtr menu);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out POINT point);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hWnd);
}
