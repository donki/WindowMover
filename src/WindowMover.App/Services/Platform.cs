using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using SocWindowMover.Localization;
using SocWindowMover.Settings;

namespace SocWindowMover.App.Services;

/// <summary>La extensión <c>loc:T</c> del XAML: el texto traducido de una clave.</summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class TExtension : MarkupExtension
{
    public TExtension()
    {
    }

    public TExtension(string key) => Key = key;

    [ConstructorArgument("key")]
    public string Key { get; set; } = string.Empty;

    public override object ProvideValue(IServiceProvider serviceProvider) => Loc.Get(Key);
}

/// <summary>Tema claro u oscuro siguiendo al de Windows, con los nombres de recurso de App.xaml.</summary>
public static class ThemeManager
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    public static bool IsDark { get; private set; }

    public static void Apply()
    {
        IsDark = PrefersDark();
        var r = Application.Current.Resources;
        if (IsDark)
        {
            Set(r, "PageBackground", "#141318");
            Set(r, "CardBackground", "#201F27");
            Set(r, "Separator", "#48454F");
            Set(r, "TextPrimary", "#E6E1E9");
            Set(r, "TextSecondary", "#C7C4D8");
            Set(r, "WarningSurface", "#33291A");
            Set(r, "SelectionSurface", "#2E2A55");
            Set(r, "PrimaryLight", "#8F88FF");
            Set(r, "PrimaryText", "#A9A3FF");
        }
        else
        {
            Set(r, "PageBackground", "#F8F9FA");
            Set(r, "CardBackground", "#FFFFFF");
            Set(r, "Separator", "#C7C4D8");
            Set(r, "TextPrimary", "#191C1D");
            Set(r, "TextSecondary", "#464555");
            Set(r, "WarningSurface", "#FFF4E5");
            Set(r, "SelectionSurface", "#E4E1FF");
            Set(r, "PrimaryLight", "#635BF2");
            Set(r, "PrimaryText", "#3525CD");
        }
    }

    private static readonly Lazy<ImageSource?> AppIcon = new(() =>
    {
        try { return System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/sOCWindowMover;component/appicon.ico")); }
        catch (Exception) { return null; }
    });

    /// <summary>
    /// El icono de la aplicación en la barra de título y en la de tareas, y la barra de título
    /// siguiendo al tema (la pinta Windows: se le pide por DWM).
    /// </summary>
    public static void ApplyToWindow(Window window)
    {
        if (window.Icon is null && AppIcon.Value is { } icon)
            window.Icon = icon;
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
            return;
        var dark = IsDark ? 1 : 0;
        DwmSetWindowAttribute(handle, 20, ref dark, sizeof(int));
    }

    /// <summary>En modo aislado, <c>SOC_SANDBOX_THEME=dark|light</c> fija el tema sin tocar el de Windows (pruebas de interfaz).</summary>
    public const string SandboxThemeVariable = "SOC_SANDBOX_THEME";

    private static bool PrefersDark()
    {
        if (Sandbox.IsOn && Environment.GetEnvironmentVariable(SandboxThemeVariable) is "dark" or "light")
            return Environment.GetEnvironmentVariable(SandboxThemeVariable) == "dark";
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(PersonalizeKey);
            return key?.GetValue("AppsUseLightTheme") is int value && value == 0;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static void Set(ResourceDictionary resources, string key, string hex) =>
        resources[key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}

/// <summary>
/// Modo aislado para las pruebas de interfaz (solo Debug, General §8.4): con <c>SOC_SANDBOX</c> los
/// ajustes y el registro van a una carpeta temporal; no hay instancia única, ni atajos globales, ni
/// icono junto al reloj, ni arranque con Windows; las ventanas y pantallas son las del escritorio
/// simulado (no se mueve ninguna ventana de verdad) y las ventanas no se activan al abrir.
/// </summary>
public static class Sandbox
{
    public const string Variable = "SOC_SANDBOX";

#if DEBUG
    public static bool IsOn { get; } = Environment.GetEnvironmentVariable(Variable) is { Length: > 0 };
#else
    public static bool IsOn => false;
#endif

    /// <summary>
    /// Con <c>SOC_SANDBOX_REAL_PIDS</c> (procesos separados por comas), además del modo aislado: las
    /// pantallas y las ventanas son las de verdad, pero solo las de esos procesos (las que abre la
    /// prueba de primer arranque); hay icono junto al reloj, atajos (los de sus ajustes) y avisos en
    /// pantalla. Nunca se ve ni se mueve otra ventana.
    /// </summary>
    public const string RealVariable = "SOC_SANDBOX_REAL_PIDS";

    public static IReadOnlySet<int> AllowedProcesses { get; private set; } = new HashSet<int>();

    public static bool RealWindows => IsOn && AllowedProcesses.Count > 0;

    public static string? Folder { get; private set; }

    private static bool _metadataDone;

    public static void Apply()
    {
        if (!IsOn)
            return;
        var value = Environment.GetEnvironmentVariable(Variable)!.Trim();
        AllowedProcesses = ParseProcesses(Environment.GetEnvironmentVariable(RealVariable));
        Folder = Path.IsPathFullyQualified(value) ? value : Path.Combine(Path.GetTempPath(), "sOCWindowMover-sandbox");
        Directory.CreateDirectory(Folder);
        MoverSettings.FilePath = Path.Combine(Folder, "settings.json");
        AppLog.Folder = Folder;
        if (_metadataDone)
            return;
        _metadataDone = true;
        foreach (var type in typeof(Sandbox).Assembly.GetTypes().Where(t => t.IsSubclassOf(typeof(Window)) && !t.IsAbstract))
            Window.ShowActivatedProperty.OverrideMetadata(type, new FrameworkPropertyMetadata(false));
    }

    public static HashSet<int> ParseProcesses(string? text) =>
        [.. (text ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(p => int.TryParse(p, out var id) ? id : 0).Where(id => id > 0)];
}

/// <summary>
/// Arrancar con Windows: la entrada de la aplicación en <c>HKCU\...\Run</c>, con <c>--tray</c> para
/// que arranque junto al reloj sin abrir la ventana. Apunta al exe que corre ahora.
/// </summary>
public static class StartupRegistration
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "sOCWindowMover";

    public static bool IsOn
    {
        get
        {
            if (Sandbox.IsOn)
                return false;
            try
            {
                using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey);
                return key?.GetValue(ValueName) is string;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }

    /// <summary>La enciende o la apaga; false si no se pudo (se apunta en el registro).</summary>
    public static bool Set(bool on)
    {
        if (Sandbox.IsOn)
            return true;
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey);
            if (on)
                key.SetValue(ValueName, $"\"{Environment.ProcessPath}\" --tray");
            else
                key.DeleteValue(ValueName, throwOnMissingValue: false);
            return true;
        }
        catch (Exception ex)
        {
            AppLog.Write($"arranque con Windows: {ex.Message}");
            return false;
        }
    }

    /// <summary>Si estaba encendida y apunta a otro exe (otra carpeta, otra versión), la pone en este.</summary>
    public static void Refresh()
    {
        if (IsOn)
            Set(true);
    }
}

/// <summary>
/// Una sola instancia por sesión (General §8.3): manda la versión nueva; con la misma versión, la
/// abierta se enseña y avisa; si no contesta en unos segundos, arranca esta igual. Igual que en
/// sOC ScreenShare, sOC Scanner, sOC WSManager y sOC Credentials: si se toca uno, mirar los otros.
/// </summary>
public static class SingleInstance
{
    private const string MutexName = "Local\\sOCWindowMover.SingleInstance";
    private const string ShownEventName = "Local\\sOCWindowMover.Shown";
    private static Mutex? _mutex;

    public static uint ShowMessage { get; } = RegisterWindowMessage("sOCWindowMover.Show");

    public static bool Claim()
    {
        CloseOlderVersions();
        try
        {
            _mutex = new Mutex(initiallyOwned: true, MutexName, out var createdNew);
            if (createdNew)
                return true;
            _mutex.Dispose();
            _mutex = null;
        }
        catch (Exception)
        {
            return true;
        }
        try
        {
            using var shown = new EventWaitHandle(false, EventResetMode.AutoReset, ShownEventName);
            shown.Reset();
            AllowSetForegroundWindow(-1);
            for (var i = 0; i < 10; i++)
            {
                PostMessage(new IntPtr(0xFFFF), ShowMessage, IntPtr.Zero, IntPtr.Zero);
                if (shown.WaitOne(TimeSpan.FromSeconds(1)))
                    return false;
                if (!OtherInstanceAlive())
                    break;
            }
        }
        catch (Exception) { }
        try { _mutex = new Mutex(initiallyOwned: false, MutexName); } catch (Exception) { }
        return true;
    }

    private static void CloseOlderVersions()
    {
        try
        {
            using var me = Process.GetCurrentProcess();
            var mine = VersionOf(Environment.ProcessPath);
            if (mine is null)
                return;
            foreach (var other in Process.GetProcessesByName(me.ProcessName))
            {
                using (other)
                {
                    if (other.Id == me.Id)
                        continue;
                    try
                    {
                        var theirs = VersionOf(other.MainModule?.FileName);
                        if (theirs is null || theirs >= mine)
                            continue;
                        other.Kill();
                        other.WaitForExit(5000);
                    }
                    catch (Exception) { }
                }
            }
        }
        catch (Exception) { }
    }

    private static Version? VersionOf(string? exe) =>
        string.IsNullOrEmpty(exe) || !File.Exists(exe) ? null
        : Version.TryParse(FileVersionInfo.GetVersionInfo(exe).FileVersion, out var v) ? v : null;

    private static bool OtherInstanceAlive()
    {
        try
        {
            using var me = Process.GetCurrentProcess();
            return Process.GetProcessesByName(me.ProcessName).Any(p => { using (p) return p.Id != me.Id && !p.HasExited; });
        }
        catch (Exception) { return false; }
    }

    public static void NotifyShown()
    {
        try
        {
            using var shown = new EventWaitHandle(false, EventResetMode.AutoReset, ShownEventName);
            shown.Set();
        }
        catch (Exception) { }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessage(string message);
    [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(int processId);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
}
