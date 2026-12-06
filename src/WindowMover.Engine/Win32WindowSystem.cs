using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using SocWindowMover.Screens;
using SocWindowMover.Windows;

namespace SocWindowMover.Engine;

/// <summary>
/// Las pantallas y las ventanas de verdad. La aplicación tiene escala por monitor (PerMonitorV2), así
/// que todo va en píxeles físicos, igual que lo devuelve y lo pide Windows.
/// </summary>
/// <param name="excludeProcess">El proceso cuyas ventanas no salen (el de la aplicación); las pruebas
/// pasan otro para ver las suyas.</param>
public sealed class Win32WindowSystem(int? excludeProcess = null) : IWindowSystem
{
    private readonly int _ownProcess = excludeProcess ?? Environment.ProcessId;

    /// <summary>El proceso de una ventana (0 si ya no existe).</summary>
    public static int ProcessIdOf(nint hwnd)
    {
        GetWindowThreadProcessId(hwnd, out var pid);
        return pid;
    }

    // ------------------------------------------------------------------ pantallas

    public IReadOnlyList<ScreenInfo> GetScreens()
    {
        var names = FriendlyNames();
        var list = new List<ScreenInfo>();
        MonitorEnumProc callback = (hMonitor, _, _, _) =>
        {
            var info = new MonitorInfoEx { cbSize = Marshal.SizeOf<MonitorInfoEx>() };
            if (GetMonitorInfo(hMonitor, ref info))
            {
                var dpi = GetDpiForMonitor(hMonitor, 0, out var dx, out _) == 0 ? (int)dx : 96;
                var id = info.szDevice;
                list.Add(new ScreenInfo(0, id, names.TryGetValue(id, out var name) ? name : string.Empty,
                    info.rcMonitor.ToPixel(), info.rcWork.ToPixel(), (info.dwFlags & 1) != 0, dpi));
            }
            return true;
        };
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, callback, IntPtr.Zero);
        GC.KeepAlive(callback);
        return list;
    }

    /// <summary>
    /// El nombre de cada monitor (el que da su fabricante) por su nombre de GDI (<c>\\.\DISPLAY1</c>),
    /// de QueryDisplayConfig. Si falla, sin nombres: la aplicación los numera igual.
    /// </summary>
    private static Dictionary<string, string> FriendlyNames()
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (GetDisplayConfigBufferSizes(2 /* QDC_ONLY_ACTIVE_PATHS */, out var pathCount, out var modeCount) != 0)
                return result;
            var paths = new DisplayConfigPathInfo[pathCount];
            var modes = new DisplayConfigModeInfo[modeCount];
            if (QueryDisplayConfig(2, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero) != 0)
                return result;
            for (var i = 0; i < pathCount; i++)
            {
                var path = paths[i];
                var source = new DisplayConfigSourceDeviceName();
                source.header.type = 1; // DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME
                source.header.size = Marshal.SizeOf<DisplayConfigSourceDeviceName>();
                source.header.adapterId = path.sourceInfo.adapterId;
                source.header.id = path.sourceInfo.id;
                if (DisplayConfigGetDeviceInfo(ref source) != 0)
                    continue;
                var target = new DisplayConfigTargetDeviceName();
                target.header.type = 2; // DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME
                target.header.size = Marshal.SizeOf<DisplayConfigTargetDeviceName>();
                target.header.adapterId = path.targetInfo.adapterId;
                target.header.id = path.targetInfo.id;
                if (DisplayConfigGetDeviceInfo(ref target) != 0)
                    continue;
                var name = target.monitorFriendlyDeviceName?.Trim();
                if (!string.IsNullOrEmpty(name))
                    result[source.viewGdiDeviceName] = name;
            }
        }
        catch (Exception)
        {
            // Sin nombres: no es imprescindible.
        }
        return result;
    }

    // ------------------------------------------------------------------ ventanas

    public IReadOnlyList<WindowItem> GetWindows()
    {
        var list = new List<WindowItem>();
        EnumWindowsProc callback = (hwnd, _) =>
        {
            if (IsCandidate(hwnd) && Read(hwnd) is { } item)
                list.Add(item);
            return true;
        };
        EnumWindows(callback, IntPtr.Zero);
        GC.KeepAlive(callback);
        return list;
    }

    public WindowItem? GetWindow(nint handle) => handle != 0 && IsWindow(handle) ? Read(handle) : null;

    public nint GetForegroundWindow()
    {
        var hwnd = GetForegroundWindowNative();
        if (hwnd == IntPtr.Zero)
            return 0;
        // Un diálogo de otra ventana: se mueve la ventana de la que cuelga.
        var root = GetAncestor(hwnd, 3 /* GA_ROOTOWNER */);
        if (root != IntPtr.Zero)
            hwnd = root;
        return IsCandidate(hwnd, allowOwned: true) ? hwnd : 0;
    }

    /// <summary>Las de Alt+Tab: visibles, con título, sin dueño (o marcadas de aplicación), no herramientas, no ocultas por DWM, no de esta aplicación ni del escritorio.</summary>
    private bool IsCandidate(nint hwnd, bool allowOwned = false)
    {
        if (!IsWindowVisible(hwnd) || GetWindowTextLength(hwnd) == 0)
            return false;
        GetWindowThreadProcessId(hwnd, out var pid);
        if (pid == _ownProcess)
            return false;
        var ex = GetWindowLongPtr(hwnd, -20 /* GWL_EXSTYLE */).ToInt64();
        const long toolWindow = 0x80, appWindow = 0x40000, noActivate = 0x08000000;
        var owned = GetWindow(hwnd, 4 /* GW_OWNER */) != IntPtr.Zero;
        if ((ex & appWindow) == 0 && ((ex & toolWindow) != 0 || (owned && !allowOwned) || (ex & noActivate) != 0))
            return false;
        if (DwmGetWindowAttribute(hwnd, 14 /* DWMWA_CLOAKED */, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
            return false;
        var cls = ClassName(hwnd);
        return cls is not ("Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd");
    }

    private static string ClassName(nint hwnd)
    {
        var sb = new StringBuilder(256);
        return GetClassName(hwnd, sb, sb.Capacity) > 0 ? sb.ToString() : string.Empty;
    }

    private static WindowItem? Read(nint hwnd)
    {
        if (!GetWindowRect(hwnd, out var rect))
            return null;
        var placement = new WindowPlacement { length = Marshal.SizeOf<WindowPlacement>() };
        if (!GetWindowPlacement(hwnd, ref placement))
            return null;

        var state = IsIconic(hwnd) ? WindowShowState.Minimized
            : IsZoomed(hwnd) ? WindowShowState.Maximized
            : WindowShowState.Normal;
        var normal = WorkspaceToScreen(hwnd, placement.rcNormalPosition.ToPixel());
        var length = GetWindowTextLength(hwnd);
        var title = new StringBuilder(length + 1);
        GetWindowText(hwnd, title, title.Capacity);
        return new WindowItem(hwnd, title.ToString(), ProcessName(hwnd), rect.ToPixel(),
            state == WindowShowState.Normal ? rect.ToPixel() : normal, state);
    }

    private static string ProcessName(nint hwnd)
    {
        try
        {
            GetWindowThreadProcessId(hwnd, out var pid);
            using var p = Process.GetProcessById(pid);
            return p.ProcessName;
        }
        catch (Exception)
        {
            return string.Empty;
        }
    }

    // ------------------------------------------------------------------ mover

    public MoveOutcome Move(WindowItem window, PixelRect normalBounds)
    {
        var hwnd = window.Handle;
        if (!IsWindow(hwnd))
            return MoveOutcome.NoWindow;
        var before = Read(hwnd);
        try
        {
            switch (before?.State ?? window.State)
            {
                case WindowShowState.Minimized:
                    // Sigue minimizada y vuelve a salir en la pantalla nueva.
                    var placement = new WindowPlacement { length = Marshal.SizeOf<WindowPlacement>() };
                    if (!GetWindowPlacement(hwnd, ref placement))
                        return Error();
                    if ((placement.flags & 0x2) != 0)
                    {
                        // Estaba maximizada antes de minimizarla (WPF_RESTORETOMAXIMIZED): se cambia
                        // dónde vuelve a salir y vuelve maximizada en la pantalla nueva.
                        placement.rcNormalPosition = Rect.From(ScreenToWorkspace(hwnd, normalBounds));
                        placement.showCmd = 7; // SW_SHOWMINNOACTIVE
                        placement.flags = 0x2;
                        return SetWindowPlacement(hwnd, ref placement) ? Check(hwnd, before) : Error();
                    }
                    // Cambiar solo el rectángulo normal no basta: hay programas (los de Windows Forms,
                    // por ejemplo) que se guardan su sitio y vuelven a él al restaurarlos. Se saca un
                    // instante sin activarla, se lleva y se vuelve a minimizar.
                    ShowWindow(hwnd, 4 /* SW_SHOWNOACTIVATE */);
                    var placed = Place(hwnd, normalBounds);
                    ShowWindow(hwnd, 7 /* SW_SHOWMINNOACTIVE */);
                    return placed ? Check(hwnd, before) : Error();

                case WindowShowState.Maximized:
                    // Se restaura, se lleva y se vuelve a maximizar: así se maximiza en la pantalla nueva.
                    ShowWindow(hwnd, 9 /* SW_RESTORE */);
                    if (!Place(hwnd, normalBounds))
                        return Error();
                    ShowWindow(hwnd, 3 /* SW_MAXIMIZE */);
                    return Check(hwnd, before);

                default:
                    return Place(hwnd, normalBounds) ? Check(hwnd, before) : Error();
            }
        }
        catch (Exception)
        {
            return MoveOutcome.Failed;
        }
    }

    /// <summary>
    /// Dos veces: al cruzar a una pantalla con otra escala la ventana se redimensiona ella sola
    /// (WM_DPICHANGED), y la segunda vez la deja con el tamaño pedido ya en su pantalla nueva.
    /// </summary>
    private static bool Place(nint hwnd, PixelRect r)
    {
        const uint flags = 0x0004 /* NOZORDER */ | 0x0010 /* NOACTIVATE */ | 0x0200 /* NOOWNERZORDER */;
        if (!SetWindowPos(hwnd, IntPtr.Zero, r.Left, r.Top, r.Width, r.Height, flags))
            return false;
        SetWindowPos(hwnd, IntPtr.Zero, r.Left, r.Top, r.Width, r.Height, flags);
        return true;
    }

    private static MoveOutcome Error() =>
        Marshal.GetLastWin32Error() == 5 /* ERROR_ACCESS_DENIED */ ? MoveOutcome.Denied : MoveOutcome.Failed;

    /// <summary>Windows puede decir que sí y no mover nada (ventanas de otro nivel de integridad): se mira.</summary>
    private static MoveOutcome Check(nint hwnd, WindowItem? before)
    {
        var after = Read(hwnd);
        if (after is null)
            return MoveOutcome.NoWindow;
        if (before is not null && after.NormalBounds == before.NormalBounds && after.Bounds == before.Bounds)
            return IsElevatedTarget(hwnd) ? MoveOutcome.Denied : MoveOutcome.Failed;
        return MoveOutcome.Moved;
    }

    /// <summary>¿Es de un proceso que no se deja ni consultar (abierto como administrador, si esta no lo está)?</summary>
    private static bool IsElevatedTarget(nint hwnd)
    {
        GetWindowThreadProcessId(hwnd, out var pid);
        var process = OpenProcess(0x1000 /* QUERY_LIMITED_INFORMATION */, false, pid);
        if (process == IntPtr.Zero)
            return true;
        try
        {
            if (!OpenProcessToken(process, 0x0008 /* TOKEN_QUERY */, out var token))
                return true;
            try
            {
                return GetTokenInformation(token, 20 /* TokenElevation */, out int elevated, sizeof(int), out _) && elevated != 0;
            }
            finally
            {
                CloseHandle(token);
            }
        }
        finally
        {
            CloseHandle(process);
        }
    }

    // GetWindowPlacement da el rectángulo normal en «coordenadas de área de trabajo» (respecto al área
    // de trabajo de la pantalla principal) salvo en las ventanas de herramientas.
    private static PixelRect WorkspaceToScreen(nint hwnd, PixelRect r)
    {
        var (dx, dy) = WorkspaceOffset(hwnd);
        return r.Offset(dx, dy);
    }

    private static PixelRect ScreenToWorkspace(nint hwnd, PixelRect r)
    {
        var (dx, dy) = WorkspaceOffset(hwnd);
        return r.Offset(-dx, -dy);
    }

    private static (int, int) WorkspaceOffset(nint hwnd)
    {
        var ex = GetWindowLongPtr(hwnd, -20).ToInt64();
        if ((ex & 0x80) != 0)
            return (0, 0);
        var primary = MonitorFromPoint(new Point(0, 0), 1 /* PRIMARY */);
        var info = new MonitorInfoEx { cbSize = Marshal.SizeOf<MonitorInfoEx>() };
        return GetMonitorInfo(primary, ref info)
            ? (info.rcWork.Left - info.rcMonitor.Left, info.rcWork.Top - info.rcMonitor.Top)
            : (0, 0);
    }

    // ------------------------------------------------------------------ interop

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;

        public readonly PixelRect ToPixel() => new(Left, Top, Right, Bottom);

        public static Rect From(PixelRect r) => new() { Left = r.Left, Top = r.Top, Right = r.Right, Bottom = r.Bottom };
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point(int x, int y)
    {
        public int X = x, Y = y;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MonitorInfoEx
    {
        public int cbSize;
        public Rect rcMonitor;
        public Rect rcWork;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowPlacement
    {
        public int length;
        public int flags;
        public int showCmd;
        public Point ptMinPosition;
        public Point ptMaxPosition;
        public Rect rcNormalPosition;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Luid
    {
        public uint LowPart;
        public int HighPart;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DisplayConfigPathSourceInfo
    {
        public Luid adapterId;
        public uint id;
        public uint modeInfoIdx;
        public uint statusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DisplayConfigRational
    {
        public uint Numerator, Denominator;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DisplayConfigPathTargetInfo
    {
        public Luid adapterId;
        public uint id;
        public uint modeInfoIdx;
        public uint outputTechnology;
        public uint rotation;
        public uint scaling;
        public DisplayConfigRational refreshRate;
        public uint scanLineOrdering;
        public int targetAvailable;
        public uint statusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DisplayConfigPathInfo
    {
        public DisplayConfigPathSourceInfo sourceInfo;
        public DisplayConfigPathTargetInfo targetInfo;
        public uint flags;
    }

    // DISPLAYCONFIG_MODE_INFO: 64 bytes; aquí no se lee, solo se reserva.
    [StructLayout(LayoutKind.Sequential, Size = 64)]
    private struct DisplayConfigModeInfo
    {
        public uint infoType;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DisplayConfigDeviceInfoHeader
    {
        public uint type;
        public int size;
        public Luid adapterId;
        public uint id;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayConfigSourceDeviceName
    {
        public DisplayConfigDeviceInfoHeader header;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string viewGdiDeviceName;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayConfigTargetDeviceName
    {
        public DisplayConfigDeviceInfoHeader header;
        public uint flags;
        public uint outputTechnology;
        public ushort edidManufactureId;
        public ushort edidProductCodeId;
        public uint connectorInstance;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string monitorFriendlyDeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string monitorDevicePath;
    }

    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, IntPtr rect, IntPtr data);

    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr data);

    [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc proc, IntPtr data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfoEx info);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(Point pt, uint flags);
    [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr hMonitor, int type, out uint dpiX, out uint dpiY);
    [DllImport("user32.dll")] private static extern int GetDisplayConfigBufferSizes(uint flags, out int pathCount, out int modeCount);
    [DllImport("user32.dll")] private static extern int QueryDisplayConfig(uint flags, ref int pathCount, [Out] DisplayConfigPathInfo[] paths, ref int modeCount, [Out] DisplayConfigModeInfo[] modes, IntPtr topology);
    [DllImport("user32.dll")] private static extern int DisplayConfigGetDeviceInfo(ref DisplayConfigSourceDeviceName info);
    [DllImport("user32.dll")] private static extern int DisplayConfigGetDeviceInfo(ref DisplayConfigTargetDeviceName info);

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc proc, IntPtr data);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr hwnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextLength(IntPtr hwnd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int max);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, StringBuilder text, int max);
    [DllImport("user32.dll")] private static extern int GetWindowThreadProcessId(IntPtr hwnd, out int pid);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hwnd, uint cmd);
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
    [DllImport("user32.dll", EntryPoint = "GetForegroundWindow")] private static extern IntPtr GetForegroundWindowNative();
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);
    [DllImport("user32.dll")] private static extern bool GetWindowPlacement(IntPtr hwnd, ref WindowPlacement placement);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool SetWindowPlacement(IntPtr hwnd, ref WindowPlacement placement);
    [DllImport("user32.dll", SetLastError = true)] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int cmd);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int value, int size);

    [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
    [DllImport("advapi32.dll")] private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
    [DllImport("advapi32.dll")] private static extern bool GetTokenInformation(IntPtr token, int cls, out int info, int length, out int returned);
}
