using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Conditions;
using FlaUI.Core.Tools;
using FlaUI.UIA3;

namespace SocWindowMover.UITests;

/// <summary>
/// El cerrojo del escritorio que comparten los agentes que hacen pruebas de interfaz en este equipo:
/// <c>D:\dev\tmp\escritorio.lock</c> creado en exclusiva. Si lo tiene otro, se espera (cada 30 s,
/// 30 min como mucho); uno de más de 40 min es huérfano y se borra. Se coge una vez para toda la tanda.
/// </summary>
public sealed class DesktopLock : IDisposable
{
    public const string FilePath = @"D:\dev\tmp\escritorio.lock";
    private readonly FileStream _stream;

    public DesktopLock()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var until = DateTime.UtcNow.AddMinutes(30);
        while (true)
        {
            try
            {
                _stream = new FileStream(FilePath, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
                var name = System.Text.Encoding.UTF8.GetBytes($"WindowMover.UITests {Environment.ProcessId} {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
                _stream.Write(name);
                _stream.Flush();
                return;
            }
            catch (IOException) when (File.Exists(FilePath))
            {
                if (DateTime.UtcNow - File.GetLastWriteTimeUtc(FilePath) > TimeSpan.FromMinutes(40))
                {
                    try { File.Delete(FilePath); } catch (IOException) { }
                    continue;
                }
                if (DateTime.UtcNow > until)
                    throw new TimeoutException($"El cerrojo del escritorio lo tiene otro desde hace rato: {File.ReadAllText(FilePath)}");
                Thread.Sleep(TimeSpan.FromSeconds(30));
            }
        }
    }

    public void Dispose()
    {
        _stream.Dispose();
        try { File.Delete(FilePath); } catch (IOException) { }
    }
}

[CollectionDefinition("escritorio")]
public sealed class DesktopCollection : ICollectionFixture<DesktopLock>;

/// <summary>
/// Una instancia de la aplicación para una prueba: el exe Debug en modo aislado (SOC_SANDBOX con una
/// carpeta nueva), con utilidades para esperar ventanas, buscar por AutomationId y capturar sin robar
/// el foco (PrintWindow). Como ScanApp de sOC Scanner.
/// </summary>
public sealed class WmApp : IDisposable
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    /// <summary>Lo que se espera a que arranque (con la cobertura medida y el equipo cargado tarda).</summary>
    public static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(90);

    private readonly string _testName;
    private int _shot;

    public Application App { get; }
    public UIA3Automation Automation { get; } = new();
    public Window Main { get; private set; }
    public ConditionFactory Cf => Automation.ConditionFactory;
    public string DataFolder { get; }

    private WmApp(string testName, string? settingsJson, IDictionary<string, string> env, bool waitMain)
    {
        _testName = testName;
        DataFolder = Path.Combine(Path.GetTempPath(), "sOCWindowMover-uitests", $"{testName}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(DataFolder);
        File.WriteAllText(Path.Combine(DataFolder, "settings.json"), settingsJson ?? DefaultSettings());
        var psi = new ProcessStartInfo(ExePath) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(ExePath)! };
        psi.Environment["SOC_SANDBOX"] = DataFolder;
        foreach (var (k, v) in env)
            psi.Environment[k] = v;
        App = Application.Launch(psi);
        Main = null!;
        if (waitMain)
            CurrentMain();
    }

    public static string DefaultSettings(string language = "es", string extra = "") =>
        $$"""{ "Language": "{{language}}", "GuideShown": true, "LastSeenVersion": "{{AppVersion}}"{{extra}} }""";

    public static WmApp Launch(string? settingsJson = null, IDictionary<string, string>? env = null, bool waitMain = true,
        [System.Runtime.CompilerServices.CallerMemberName] string testName = "") =>
        new(testName, settingsJson, env ?? new Dictionary<string, string>(), waitMain);

    public static string AppVersion => FileVersionInfo.GetVersionInfo(ExePath).FileVersion ?? "0";

    public static string RepoRoot { get; } = FindRepoRoot();

    /// <summary>El exe Debug (WINDOWMOVER_EXE lo cambia; tiene que ser Debug: en Release no hay modo aislado).</summary>
    public static string ExePath
    {
        get
        {
            var path = Environment.GetEnvironmentVariable("WINDOWMOVER_EXE") is { Length: > 0 } custom
                ? custom
                : Path.Combine(RepoRoot, "src", "WindowMover.App", "bin", "Debug", "net10.0-windows", "sOCWindowMover.exe");
            if (!File.Exists(path))
                throw new FileNotFoundException($"Compila antes la aplicación en Debug. Buscado en {path}");
            return path;
        }
    }

    public static string ArtifactsFolder { get; } = Directory.CreateDirectory(Path.Combine(RepoRoot, "tests", "WindowMover.UITests", "artifacts")).FullName;

    private static string FindRepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "WindowMover.slnx")))
                return dir.FullName;
        throw new DirectoryNotFoundException("WindowMover.slnx");
    }

    public AutomationElement ById(AutomationElement parent, string id) =>
        Retry.WhileNull(() => parent.FindFirstDescendant(Cf.ByAutomationId(id)), Timeout, throwOnTimeout: true, timeoutMessage: $"No aparece {id}").Result!;

    public static void Press(AutomationElement button) => button.Patterns.Invoke.Pattern.Invoke();

    /// <summary>Pulsar un botón que abre un diálogo modal sin esperar a que se cierre.</summary>
    public static void PressNoWait(AutomationElement button) => _ = Task.Run(() =>
    {
        try { button.Patterns.Invoke.Pattern.Invoke(); }
        catch (Exception) { }
    });

    public Window WaitModal(Window? owner = null)
    {
        var w = owner ?? Main;
        var modal = Retry.WhileNull(() => w.ModalWindows.FirstOrDefault(), Timeout, throwOnTimeout: true, timeoutMessage: "No se abre el diálogo").Result!;
        modal.WaitUntilClickable(Timeout);
        return modal;
    }

    public void WaitNoModal(Window? owner = null) =>
        Retry.WhileTrue(() => (owner ?? Main).ModalWindows.Length > 0, Timeout, throwOnTimeout: true, timeoutMessage: "El diálogo no se cierra");

    /// <summary>Las ventanas de primer nivel de la aplicación.</summary>
    public AutomationElement[] TopWindows() => Automation.GetDesktop().FindAllChildren(Cf.ByProcessId(App.ProcessId));

    /// <summary>La ventana principal vigente (al cambiar de idioma se rehace).</summary>
    public Window CurrentMain()
    {
        Main = Retry.WhileNull(() => TopWindows()
            .FirstOrDefault(w => w.FindFirstDescendant(Cf.ByAutomationId("WindowList")) is not null)?.AsWindow(),
            Main is null ? StartTimeout : Timeout, throwOnTimeout: true, timeoutMessage: "No está la ventana principal").Result!;
        return Main;
    }

    public string Settings() => File.ReadAllText(Path.Combine(DataFolder, "settings.json"));

    public string Capture(AutomationElement window, string step)
    {
        var hwnd = window.Properties.NativeWindowHandle.Value;
        GetWindowRect(hwnd, out var r);
        var (w, h) = (Math.Max(1, r.Right - r.Left), Math.Max(1, r.Bottom - r.Top));
        using var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            var hdc = g.GetHdc();
            try { PrintWindow(hwnd, hdc, 2); }
            finally { g.ReleaseHdc(hdc); }
        }
        var file = Path.Combine(ArtifactsFolder, $"{_testName}-{++_shot:00}-{step}.png");
        bmp.Save(file, ImageFormat.Png);
        return file;
    }

    /// <summary>El color de un punto de una captura (para ver el tema).</summary>
    public static Color PixelAt(string png, int x, int y)
    {
        using var bmp = new Bitmap(png);
        return bmp.GetPixel(x, y);
    }

    /// <summary>Espera a que la aplicación termine sola (sale escribiendo la cobertura, si se mide).</summary>
    public bool WaitExit(int ms)
    {
        try { return Process.GetProcessById(App.ProcessId).WaitForExit(ms); }
        catch (ArgumentException) { return true; }
    }

    public void Dispose()
    {
        try
        {
            if (!WaitExit(0))
            {
                foreach (var modal in CurrentMain().ModalWindows)
                    modal.Close();
                // Cerrar la ventana en modo aislado es salir (y así se escribe la cobertura).
                Main.Close();
                if (!WaitExit(5000))
                    Process.GetProcessById(App.ProcessId).Kill(entireProcessTree: true);
            }
        }
        catch (Exception)
        {
            try { Process.GetProcessById(App.ProcessId).Kill(entireProcessTree: true); } catch { }
        }
        App.Dispose();
        Automation.Dispose();
        try { Directory.Delete(DataFolder, recursive: true); } catch { }
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
}
