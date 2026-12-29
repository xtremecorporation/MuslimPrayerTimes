using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace PrayerTimes.App.Services;

/// <summary>Commands in the tray right-click menu.</summary>
public enum TrayMenuCommand
{
    OpenPanel = 1001,
    OpenSettings = 1002,
    StopAdhan = 1003,
    CheckForUpdates = 1004,
    RestartToUpdate = 1005,
    Exit = 1006,
    OpenApp = 1007,
}

/// <summary>
/// Native system-tray icon via Shell_NotifyIcon (no third-party tray library).
/// A hidden message-only window receives tray callbacks; the icon image is rendered
/// dynamically (crescent, or countdown minutes / prayer initial drawn into it) which
/// is how the seven macOS label styles are expressed on Windows, together with the
/// tooltip. Right-click shows a native popup menu. Explorer restarts are handled
/// through the TaskbarCreated broadcast.
/// </summary>
public sealed class TrayIconService : IDisposable
{
    private const int TrayIconId = 1;
    private const uint WmTrayIcon = 0x0400 + 1; // WM_APP + 1

    private IntPtr _windowHandle;
    private IntPtr _currentIcon;
    private uint _taskbarCreatedMessage;
    private WndProcDelegate? _wndProc; // kept alive for the window's lifetime
    private string _tooltip = AppInfo.AppName;
    private string? _iconText;
    private bool _added;

    public event EventHandler? LeftClicked;
    public event EventHandler? DoubleClicked;
    public event EventHandler<TrayMenuCommand>? MenuCommand;

    /// <summary>Labels/state for the right-click menu, supplied by App at click time.</summary>
    public Func<IReadOnlyList<(TrayMenuCommand Command, string Label, bool Enabled, bool SeparatorBefore)>>?
        MenuProvider { get; set; }

    public void Initialize()
    {
        _taskbarCreatedMessage = RegisterWindowMessage("TaskbarCreated");
        CreateMessageWindow();
        AddIcon();
    }

    /// <summary>Updates the drawn icon text (null = plain crescent) and tooltip.</summary>
    public void Update(string? iconText, string tooltip)
    {
        var iconChanged = !string.Equals(_iconText, iconText, StringComparison.Ordinal);
        var tooltipChanged = !string.Equals(_tooltip, tooltip, StringComparison.Ordinal);
        _iconText = iconText;
        _tooltip = tooltip.Length > 127 ? tooltip[..127] : tooltip;
        if (!_added) return;

        if (iconChanged)
        {
            var newIcon = RenderIcon(_iconText);
            ModifyIcon(newIcon, _tooltip);
            if (_currentIcon != IntPtr.Zero) DestroyIcon(_currentIcon);
            _currentIcon = newIcon;
        }
        else if (tooltipChanged)
        {
            ModifyIcon(_currentIcon, _tooltip);
        }
    }

    /// <summary>Tray balloon — fallback when a toast cannot be shown.</summary>
    public void ShowBalloon(string title, string text)
    {
        if (!_added) return;
        var data = CreateData();
        data.uFlags = NifInfo;
        data.szInfoTitle = title.Length > 63 ? title[..63] : title;
        data.szInfo = text.Length > 255 ? text[..255] : text;
        data.dwInfoFlags = NiifInfo;
        Shell_NotifyIcon(NimModify, ref data);
    }

    public void Dispose()
    {
        if (_added)
        {
            var data = CreateData();
            Shell_NotifyIcon(NimDelete, ref data);
            _added = false;
        }
        if (_currentIcon != IntPtr.Zero) DestroyIcon(_currentIcon);
        if (_windowHandle != IntPtr.Zero) DestroyWindow(_windowHandle);
        _windowHandle = IntPtr.Zero;
    }

    // ------------------------------------------------------------------ window

    private void CreateMessageWindow()
    {
        _wndProc = WindowProc;
        var className = "PrayerTimesTrayWindow";
        var windowClass = new WndClassEx
        {
            cbSize = (uint)Marshal.SizeOf<WndClassEx>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
            hInstance = GetModuleHandle(null),
            lpszClassName = className,
        };
        RegisterClassEx(ref windowClass); // re-registering on restart is harmless

        _windowHandle = CreateWindowEx(
            0, className, AppInfo.AppName, 0,
            0, 0, 0, 0,
            HwndMessage, IntPtr.Zero, windowClass.hInstance, IntPtr.Zero);
    }

    private IntPtr WindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == _taskbarCreatedMessage && _taskbarCreatedMessage != 0)
        {
            // Explorer restarted: the tray icon is gone, add it again.
            _added = false;
            AddIcon();
            return IntPtr.Zero;
        }

        if (msg == WmTrayIcon)
        {
            var mouseMessage = (uint)(lParam.ToInt64() & 0xFFFF);
            switch (mouseMessage)
            {
                case WmLButtonUp:
                    LeftClicked?.Invoke(this, EventArgs.Empty);
                    break;
                case WmLButtonDoubleClick:
                    DoubleClicked?.Invoke(this, EventArgs.Empty);
                    break;
                case WmRButtonUp:
                case WmContextMenu:
                    ShowContextMenu();
                    break;
            }
            return IntPtr.Zero;
        }

        return DefWindowProc(hWnd, msg, wParam, lParam);
    }

    private void ShowContextMenu()
    {
        var items = MenuProvider?.Invoke();
        if (items is null || items.Count == 0) return;

        var menu = CreatePopupMenu();
        try
        {
            foreach (var (command, label, enabled, separatorBefore) in items)
            {
                if (separatorBefore)
                    AppendMenu(menu, MfSeparator, 0, null);
                AppendMenu(menu,
                    MfString | (enabled ? MfEnabled : MfGrayed),
                    (uint)command, label);
            }

            GetCursorPos(out var point);
            // Required so the menu dismisses when clicking elsewhere.
            SetForegroundWindow(_windowHandle);
            var chosen = TrackPopupMenuEx(menu,
                TpmReturnCmd | TpmRightButton, point.X, point.Y, _windowHandle, IntPtr.Zero);
            PostMessage(_windowHandle, WmNull, IntPtr.Zero, IntPtr.Zero);
            if (chosen != 0)
                MenuCommand?.Invoke(this, (TrayMenuCommand)chosen);
        }
        finally
        {
            DestroyMenu(menu);
        }
    }

    // ------------------------------------------------------------------ icon

    private void AddIcon()
    {
        if (_windowHandle == IntPtr.Zero) return;
        if (_currentIcon == IntPtr.Zero)
            _currentIcon = RenderIcon(_iconText);
        var data = CreateData();
        data.uFlags = NifMessage | NifIcon | NifTip | NifShowTip;
        data.uCallbackMessage = WmTrayIcon;
        data.hIcon = _currentIcon;
        data.szTip = _tooltip;
        data.uVersion = NotifyIconVersion4;
        _added = Shell_NotifyIcon(NimAdd, ref data);
        if (_added) Shell_NotifyIcon(NimSetVersion, ref data);
    }

    private void ModifyIcon(IntPtr icon, string tooltip)
    {
        var data = CreateData();
        data.uFlags = NifIcon | NifTip | NifShowTip;
        data.hIcon = icon;
        data.szTip = tooltip;
        Shell_NotifyIcon(NimModify, ref data);
    }

    private NotifyIconData CreateData() => new()
    {
        cbSize = (uint)Marshal.SizeOf<NotifyIconData>(),
        hWnd = _windowHandle,
        uID = TrayIconId,
        szTip = string.Empty,
        szInfo = string.Empty,
        szInfoTitle = string.Empty,
    };

    /// <summary>
    /// Draws the tray icon at 64×64 (Windows scales it): deep-green rounded square with
    /// a gold crescent; when <paramref name="text"/> is given (countdown minutes or the
    /// prayer initial) it is drawn large in white instead, readable at tray size.
    /// The plain style uses Rayhan's supplied logo (Assets\AppIcon.ico) exactly;
    /// the text styles keep this renderer.
    /// </summary>
    private static IntPtr RenderIcon(string? text)
    {
        // Plain style: Rayhan's supplied logo (Assets\AppIcon.ico), exactly as given.
        if (string.IsNullOrEmpty(text))
        {
            try
            {
                var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");
                if (File.Exists(iconPath))
                {
                    using var icon = new Icon(iconPath, new Size(64, 64));
                    return CopyIcon(icon.Handle);
                }
            }
            catch { /* fall through to the drawn crescent */ }
        }

        const int size = 64;
        using var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            graphics.Clear(Color.Transparent);

            using var background = new LinearGradientBrush(
                new Rectangle(0, 0, size, size),
                Color.FromArgb(255, 13, 92, 63),   // deep green
                Color.FromArgb(255, 7, 54, 40),
                LinearGradientMode.ForwardDiagonal);
            using var path = RoundedRectangle(new RectangleF(2, 2, size - 4, size - 4), 14);
            graphics.FillPath(background, path);

            if (string.IsNullOrEmpty(text))
            {
                // Gold crescent: gold disc with a background-coloured disc cut out.
                using var gold = new SolidBrush(Color.FromArgb(255, 232, 197, 109));
                graphics.FillEllipse(gold, 14, 10, 36, 44);
                using var cut = new SolidBrush(Color.FromArgb(255, 10, 73, 51));
                graphics.FillEllipse(cut, 26, 6, 36, 44);
                // Small star.
                graphics.FillEllipse(gold, 44, 14, 7, 7);
            }
            else
            {
                var fontSize = text.Length switch { 1 => 40f, 2 => 34f, _ => 26f };
                using var font = new Font("Segoe UI", fontSize, FontStyle.Bold, GraphicsUnit.Pixel);
                using var format = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center,
                };
                var bounds = new RectangleF(0, 1, size, size);
                using var shadow = new SolidBrush(Color.FromArgb(160, 0, 0, 0));
                graphics.DrawString(text, font, shadow,
                    new RectangleF(bounds.X + 1, bounds.Y + 2, bounds.Width, bounds.Height), format);
                graphics.DrawString(text, font, Brushes.White, bounds, format);
            }
        }
        return bitmap.GetHicon();
    }

    private static GraphicsPath RoundedRectangle(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        var diameter = radius * 2;
        path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
        return path;
    }

    // ------------------------------------------------------------------ P/Invoke

    private const uint NimAdd = 0x00000000;
    private const uint NimModify = 0x00000001;
    private const uint NimDelete = 0x00000002;
    private const uint NimSetVersion = 0x00000004;
    private const uint NifMessage = 0x00000001;
    private const uint NifIcon = 0x00000002;
    private const uint NifTip = 0x00000004;
    private const uint NifInfo = 0x00000010;
    private const uint NifShowTip = 0x00000080;
    private const uint NiifInfo = 0x00000001;
    private const uint NotifyIconVersion4 = 4;

    private const uint WmNull = 0x0000;
    private const uint WmContextMenu = 0x007B;
    private const uint WmLButtonUp = 0x0202;
    private const uint WmLButtonDoubleClick = 0x0203;
    private const uint WmRButtonUp = 0x0205;

    private const uint MfString = 0x00000000;
    private const uint MfGrayed = 0x00000001;
    private const uint MfEnabled = 0x00000000;
    private const uint MfSeparator = 0x00000800;
    private const uint TpmRightButton = 0x0002;
    private const uint TpmReturnCmd = 0x0100;

    private static readonly IntPtr HwndMessage = new(-3);

    private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
        public uint dwState;
        public uint dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
        public uint uVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
        public uint dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WndClassEx
    {
        public uint cbSize;
        public uint style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        public string? lpszMenuName;
        public string lpszClassName;
        public IntPtr hIconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X; public int Y; }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern bool Shell_NotifyIcon(uint dwMessage, ref NotifyIconData lpData);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string lpString);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern ushort RegisterClassEx(ref WndClassEx lpwcx);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWindowEx(
        uint dwExStyle, string lpClassName, string lpWindowName, uint dwStyle,
        int x, int y, int nWidth, int nHeight,
        IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr DefWindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("user32.dll")]
    private static extern IntPtr CopyIcon(IntPtr hIcon);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool AppendMenu(IntPtr hMenu, uint uFlags, uint uIDNewItem, string? lpNewItem);

    [DllImport("user32.dll")]
    private static extern int TrackPopupMenuEx(
        IntPtr hMenu, uint fuFlags, int x, int y, IntPtr hwnd, IntPtr lptpm);

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(IntPtr hMenu);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Point lpPoint);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
}
