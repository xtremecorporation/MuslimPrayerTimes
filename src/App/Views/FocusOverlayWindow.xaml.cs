using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using PrayerTimes.App.Helpers;
using PrayerTimes.App.Models;
using PrayerTimes.App.Services;
using Windows.Graphics;
using Windows.UI;

namespace PrayerTimes.App.Views;

/// <summary>
/// Focus Mode overlay (parity 3.5): covers the whole display at prayer time —
/// night-sky gradient, soft glow, eight-pointed star pattern, "It's time for …",
/// a verse/hadith with source, countdown to the end of the block, and a visible
/// Dismiss button + emergency-exit shortcut (Ctrl+Alt+Esc) when enabled.
/// One window per display; the manager below owns them.
/// </summary>
public sealed partial class FocusOverlayWindow : Window
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private DateTimeOffset _endsAt;

    public event EventHandler? Dismissed;

    public FocusOverlayWindow()
    {
        InitializeComponent();
        Title = AppInfo.AppName;

        var appWindow = WindowHelpers.AppWindowOf(this);
        if (appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
            presenter.IsAlwaysOnTop = true;
            presenter.SetBorderAndTitleBar(hasBorder: false, hasTitleBar: false);
        }
        appWindow.IsShownInSwitchers = false;

        var iconPath = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.png");
        if (File.Exists(iconPath))
            AppIconImage.Source = new BitmapImage(new Uri(iconPath));

        _timer.Tick += (_, _) => UpdateCountdown();
        Root.SizeChanged += (_, _) => DrawPattern();
        Root.KeyDown += (_, e) =>
        {
            if (e.Key == Windows.System.VirtualKey.Escape &&
                AppServices.Settings.Current.FocusEmergencyExit)
                Dismiss();
        };
    }

    public void ShowOn(DisplayArea display, PrayerName prayer, double durationMinutes)
    {
        var settings = AppServices.Settings.Current;
        var loc = AppServices.Loc;

        var bounds = display.OuterBounds;
        WindowHelpers.AppWindowOf(this).MoveAndResize(bounds);

        TitleText.Text = loc.Format("focus.itsTime", loc.PrayerName(prayer));
        var (verse, source) = FocusVerses.Random(loc.CurrentCode);
        VerseText.Text = "“" + verse + "”";
        VerseSourceText.Text = "— " + source;
        DismissButton.Visibility = settings.FocusEmergencyExit
            ? Visibility.Visible
            : Visibility.Collapsed;
        ShortcutHintText.Text = settings.FocusEmergencyExit
            ? loc.Get("focus.shortcutHint")
            : "";
        Root.Opacity = settings.FocusBlur switch
        {
            FocusBlur.Low => 0.88,
            FocusBlur.Medium => 0.95,
            FocusBlur.High => 0.99,
            _ => 1.0, // Opaque
        };

        _endsAt = DateTimeOffset.Now.AddMinutes(durationMinutes);
        loc.Apply(Root);
        Activate();
        DrawPattern();
        UpdateCountdown();
        _timer.Start();
    }

    public void Dismiss()
    {
        _timer.Stop();
        Dismissed?.Invoke(this, EventArgs.Empty);
        Close();
    }

    private void UpdateCountdown()
    {
        var remaining = _endsAt - DateTimeOffset.Now;
        if (remaining <= TimeSpan.Zero)
        {
            Dismiss();
            return;
        }
        CountdownText.Text = AppServices.Loc.Format("focus.endsIn",
            TimeFormat.Countdown(remaining, showSeconds: true));
    }

    private void DismissButton_Click(object sender, RoutedEventArgs e) => Dismiss();

    /// <summary>Subtle eight-pointed star lattice across the overlay.</summary>
    private void DrawPattern()
    {
        PatternCanvas.Children.Clear();
        var width = Root.ActualWidth;
        var height = Root.ActualHeight;
        if (width <= 0 || height <= 0) return;

        var stroke = new SolidColorBrush(Color.FromArgb(36, 232, 197, 109));
        const double spacing = 150;
        const double radius = 34;
        for (var x = spacing / 2; x < width + spacing; x += spacing)
        {
            for (var y = spacing / 2; y < height + spacing; y += spacing)
            {
                var star = new Polygon { Stroke = stroke, StrokeThickness = 1.2 };
                for (var i = 0; i < 16; i++)
                {
                    var angle = i * Math.PI / 8;
                    var r = i % 2 == 0 ? radius : radius * 0.45;
                    star.Points.Add(new Windows.Foundation.Point(
                        x + r * Math.Cos(angle), y + r * Math.Sin(angle)));
                }
                PatternCanvas.Children.Add(star);
            }
        }
    }
}

/// <summary>
/// Owns the Focus overlays (one per display — parity leaves multi-monitor
/// unverified; covering every display is the safe Windows behaviour) and the
/// global emergency-exit hotkey Ctrl+Alt+Esc.
/// </summary>
public sealed class FocusOverlayManager : IDisposable
{
    private readonly List<FocusOverlayWindow> _windows = new();
    private IntPtr _hotkeyWindow;
    private WndProcDelegate? _wndProc;

    public void Show(PrayerName prayer, double durationMinutes)
    {
        DismissAll();
        var displays = DisplayArea.FindAll();
        if (displays.Count == 0) return;
        foreach (var display in displays)
        {
            var window = new FocusOverlayWindow();
            window.Dismissed += (_, _) => DismissAll();
            _windows.Add(window);
            window.ShowOn(display, prayer, durationMinutes);
        }
        RegisterEmergencyHotkey();
    }

    public void DismissAll()
    {
        UnregisterEmergencyHotkey();
        foreach (var window in _windows.ToList())
        {
            try { window.Close(); } catch { /* already closed */ }
        }
        _windows.Clear();
    }

    public void Dispose() => DismissAll();

    // Ctrl+Alt+Esc: does not clash with Start (Ctrl+Esc) or Task Manager
    // (Ctrl+Shift+Esc), and is layout-independent (virtual-key based).
    private const int HotkeyId = 0xB001;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint VkEscape = 0x1B;
    private const uint WmHotkey = 0x0312;

    private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    private void RegisterEmergencyHotkey()
    {
        if (!AppServices.Settings.Current.FocusEmergencyExit) return;
        if (_hotkeyWindow != IntPtr.Zero) return;
        _wndProc = (hWnd, msg, wParam, lParam) =>
        {
            if (msg == WmHotkey)
            {
                AppServices.Dispatcher.TryEnqueue(DismissAll);
                return IntPtr.Zero;
            }
            return DefWindowProc(hWnd, msg, wParam, lParam);
        };
        var windowClass = new WndClassEx
        {
            cbSize = (uint)Marshal.SizeOf<WndClassEx>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
            hInstance = GetModuleHandle(null),
            lpszClassName = "PrayerTimesFocusHotkey",
        };
        RegisterClassEx(ref windowClass);
        _hotkeyWindow = CreateWindowEx(0, windowClass.lpszClassName, "", 0,
            0, 0, 0, 0, new IntPtr(-3), IntPtr.Zero, windowClass.hInstance, IntPtr.Zero);
        if (_hotkeyWindow != IntPtr.Zero)
            RegisterHotKey(_hotkeyWindow, HotkeyId, ModControl | ModAlt, VkEscape);
    }

    private void UnregisterEmergencyHotkey()
    {
        if (_hotkeyWindow == IntPtr.Zero) return;
        UnregisterHotKey(_hotkeyWindow, HotkeyId);
        DestroyWindow(_hotkeyWindow);
        _hotkeyWindow = IntPtr.Zero;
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

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern ushort RegisterClassEx(ref WndClassEx lpwcx);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWindowEx(
        uint dwExStyle, string lpClassName, string lpWindowName, uint dwStyle,
        int x, int y, int nWidth, int nHeight,
        IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

    [DllImport("user32.dll")]
    private static extern IntPtr DefWindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(IntPtr hWnd);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);
}
