using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using SocWindowMover.Localization;

namespace SocWindowMover.App.Services;

/// <summary>
/// El icono junto al reloj, que está mientras la aplicación corre (los atajos viven con él): clic
/// para abrir la ventana y clic derecho para el menú (General §6.14). Como el de sOC ScreenShare y
/// sOC WSManager (Shell_NotifyIcon sobre una ventana de mensajes propia).
/// </summary>
public sealed class TrayIcon : IDisposable
{
    private const int WmTray = 0x8001;
    private const int WmLButtonUp = 0x0202, WmRButtonUp = 0x0205, WmContextMenu = 0x007B;
    private static readonly uint TaskbarCreated = RegisterWindowMessage("TaskbarCreated");

    private readonly HwndSource _source;
    private readonly Func<ContextMenu> _buildMenu;
    private readonly Action _open;
    private bool _added;
    private string _tip = string.Empty;

    public TrayIcon(Func<ContextMenu> buildMenu, Action open)
    {
        _buildMenu = buildMenu;
        _open = open;
        _source = new HwndSource(new HwndSourceParameters("sOCWindowMoverTray") { Width = 0, Height = 0, WindowStyle = 0 });
        _source.AddHook(Hook);
        Add();
    }

    public void SetTip(string tip)
    {
        _tip = tip.Length > 127 ? tip[..127] : tip;
        if (!_added)
            return;
        var data = Data();
        data.uFlags = 0x4;   // NIF_TIP
        data.szTip = _tip;
        Shell_NotifyIcon(1, ref data);
    }

    public void Notify(string title, string text, bool warning = false)
    {
        if (!_added)
            return;
        var data = Data();
        data.uFlags = 0x10;   // NIF_INFO
        data.szInfoTitle = title.Length > 63 ? title[..63] : title;
        data.szInfo = text.Length > 255 ? text[..255] : text;
        data.dwInfoFlags = warning ? 0x2 : 0x1;   // NIIF_WARNING / NIIF_INFO
        Shell_NotifyIcon(1, ref data);
    }

    private IntPtr Hook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmTray)
        {
            var evt = (int)((long)lParam & 0xFFFF);
            if (evt == WmLButtonUp)
                _open();
            else if (evt is WmRButtonUp or WmContextMenu)
                ShowMenu();
            handled = true;
        }
        else if ((uint)msg == TaskbarCreated)
        {
            _added = false;
            Add();
        }
        return IntPtr.Zero;
    }

    private void ShowMenu()
    {
        var menu = _buildMenu();
        menu.Placement = PlacementMode.MousePoint;
        menu.Opened += (_, _) =>
        {
            if (PresentationSource.FromVisual(menu) is HwndSource popup)
            {
                SetForegroundWindow(popup.Handle);
            }
        };
        menu.IsOpen = true;
    }

    private void Add()
    {
        if (_added)
            return;
        var data = Data();
        data.uFlags = 0x1 | 0x2 | 0x4;
        data.uCallbackMessage = WmTray;
        data.hIcon = LoadAppIcon();
        data.szTip = _tip.Length > 0 ? _tip : Loc.Get("AppTitle");
        _added = Shell_NotifyIcon(0, ref data);
    }

    private NotifyIconData Data() => new() { cbSize = Marshal.SizeOf<NotifyIconData>(), hWnd = _source.Handle, uID = 1 };

    private static IntPtr LoadAppIcon()
    {
        try
        {
            if (Environment.ProcessPath is { } path)
            {
                var large = new IntPtr[1];
                var small = new IntPtr[1];
                if (ExtractIconEx(path, 0, large, small, 1) > 0 && small[0] != IntPtr.Zero)
                    return small[0];
            }
        }
        catch (Exception) { }
        return LoadIcon(IntPtr.Zero, new IntPtr(32512));
    }

    public void Dispose()
    {
        if (_added)
        {
            var data = Data();
            Shell_NotifyIcon(2, ref data);
            _added = false;
        }
        _source.Dispose();
    }

    /// <summary>Un elemento del menú con su icono plano (glifo de Segoe Fluent Icons).</summary>
    public static MenuItem Item(string text, string glyph, Action action, bool enabled = true, bool danger = false, string? id = null)
    {
        var item = new MenuItem
        {
            Header = text,
            Style = (Style)Application.Current.FindResource("TrayItem"),
            IsEnabled = enabled,
            Icon = new TextBlock
            {
                Text = glyph,
                FontFamily = (FontFamily)Application.Current.FindResource("IconFont"),
                FontSize = 14,
                Foreground = (Brush)Application.Current.FindResource(danger ? "Danger" : "PrimaryText"),
            },
        };
        if (id is not null)
            System.Windows.Automation.AutomationProperties.SetAutomationId(item, id);
        item.Click += (_, _) => action();
        return item;
    }

    public static Separator Separator() => new() { Style = (Style)Application.Current.FindResource("TraySeparator") };

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        public int cbSize;
        public IntPtr hWnd;
        public int uID;
        public int uFlags;
        public int uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
        public int dwState, dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
        public int uTimeoutOrVersion;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
        public int dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern bool Shell_NotifyIcon(int message, ref NotifyIconData data);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr LoadIcon(IntPtr instance, IntPtr name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessage(string message);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern int ExtractIconEx(string file, int index, IntPtr[] large, IntPtr[] small, int count);
}
