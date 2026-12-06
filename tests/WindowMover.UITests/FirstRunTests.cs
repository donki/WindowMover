using System.Diagnostics;
using System.Runtime.InteropServices;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;
using FlaUI.Core.Input;
using FlaUI.Core.Tools;
using FlaUI.Core.WindowsAPI;
using Forms = System.Windows.Forms;

namespace SocWindowMover.UITests;

/// <summary>
/// El primer arranque de verdad, automatizado: la aplicación con las pantallas de verdad, los atajos,
/// el icono junto al reloj y los avisos en pantalla, pero que solo ve y solo mueve una ventana que
/// abre la prueba en su propio proceso (SOC_SANDBOX_REAL_PIDS). Nunca toca otra ventana. Los atajos
/// son otros que los de fábrica (Ctrl+Alt+Mayús+F5/F6/F8/F9/F11) para no chocar con una instancia
/// abierta de la aplicación. Teclea y activa ventanas: va con el cerrojo del escritorio.
/// </summary>
[Collection("escritorio")]
public sealed class FirstRunTests : IDisposable
{
    private readonly Process _target;
    private readonly string _title = "sOC WM ventana de prueba " + Guid.NewGuid().ToString("N")[..6];

    public FirstRunTests()
    {
        // Una ventana normal de un proceso propio (no el de las pruebas ni uno que pueda tener otra persona abierto).
        var script = "Add-Type -AssemblyName System.Windows.Forms; $f = New-Object Windows.Forms.Form; " +
            $"$f.Text = '{_title}'; $f.StartPosition = 'Manual'; $f.Left = 220; $f.Top = 180; $f.Width = 640; $f.Height = 420; " +
            "[Windows.Forms.Application]::Run($f)";
        _target = Process.Start(new ProcessStartInfo("powershell.exe", ["-NoProfile", "-NonInteractive", "-Command", script])
        {
            UseShellExecute = false,
            CreateNoWindow = true,
        })!;
    }

    public void Dispose()
    {
        try { _target.Kill(entireProcessTree: true); } catch { }
        _target.Dispose();
    }

    private static string Settings() => WmApp.DefaultSettings(extra: """
        , "Hotkeys": {
            "NextScreen": "Ctrl+Alt+Shift+F9", "PreviousScreen": "Ctrl+Alt+Shift+F8", "OpenApp": "Ctrl+Alt+Shift+F11",
            "Screen1": "Ctrl+Alt+Shift+F5", "Screen2": "Ctrl+Alt+Shift+F6", "Screen3": "", "Screen4": "", "Screen5": "",
            "Screen6": "", "Screen7": "", "Screen8": "", "Screen9": "" }
        """);

    /// <summary>La pantalla (de Windows) en la que está la ventana de prueba ahora: índice en AllScreens.</summary>
    private int ScreenOfTarget(nint hwnd)
    {
        var placement = new WINDOWPLACEMENT { length = Marshal.SizeOf<WINDOWPLACEMENT>() };
        WmApp.GetWindowRect(hwnd, out var r);
        var rect = Rectangle(r);
        if (IsIconic(hwnd) && GetWindowPlacement(hwnd, ref placement))
            rect = Rectangle(placement.rcNormalPosition);
        var screen = Forms.Screen.FromRectangle(rect);
        return Array.FindIndex(Forms.Screen.AllScreens, s => s.DeviceName == screen.DeviceName);
    }

    private static System.Drawing.Rectangle Rectangle(WmApp.RECT r) => System.Drawing.Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);

    [Fact]
    public void Primer_arranque_mover_atajos_aviso_y_bandeja()
    {
        if (Forms.Screen.AllScreens.Length < 2)
            Assert.Fail("Hacen falta dos pantallas para el primer arranque de verdad.");

        using var automation = new FlaUI.UIA3.UIA3Automation();
        var target = Retry.WhileNull(() => automation.GetDesktop().FindFirstChild(automation.ConditionFactory.ByName(_title))?.AsWindow(),
            WmApp.StartTimeout, throwOnTimeout: true, timeoutMessage: "No se abre la ventana de prueba").Result!;
        var hwnd = target.Properties.NativeWindowHandle.Value;

        using var app = WmApp.Launch(Settings(), new Dictionary<string, string> { ["SOC_SANDBOX_REAL_PIDS"] = _target.Id.ToString() });
        var main = app.Main;

        // La lista: solo la ventana de la prueba; el mapa: las pantallas de verdad.
        var list = app.ById(main, "WindowList");
        var items = Retry.WhileEmpty(() => list.FindAllChildren(app.Cf.ByControlType(ControlType.ListItem)), WmApp.Timeout, throwOnTimeout: true).Result;
        Assert.Single(items);
        for (var n = 1; n <= Forms.Screen.AllScreens.Length; n++)
            Assert.NotNull(app.ById(main, "MapScreen" + n));
        Assert.Null(main.FindFirstDescendant(app.Cf.ByAutomationId("MapScreen" + (Forms.Screen.AllScreens.Length + 1))));
        // Con la cobertura medida la ventana tarda en habilitarse; si es un diálogo lo que la bloquea, se dice cuál.
        Retry.WhileFalse(() => items[0].IsEnabled, WmApp.StartTimeout, throwOnTimeout: true,
            timeoutMessage: "La lista no se habilita; diálogos: " + string.Join(", ", main.ModalWindows.Select(m => m.Title)));
        items[0].Patterns.SelectionItem.Pattern.Select();
        Assert.Equal(_title, app.ById(main, "SelectedTitle").Name);
        app.Capture(main, "lista-y-mapa");

        int Number(int screenIndex) => ScreenNumber(Forms.Screen.AllScreens[screenIndex]);
        var start = ScreenOfTarget(hwnd);
        var other = start == 0 ? 1 : 0;

        // 1. Normal, con el mapa.
        WmApp.Press(app.ById(main, "MapScreen" + Number(other)));
        Retry.WhileFalse(() => ScreenOfTarget(hwnd) == other, WmApp.Timeout, throwOnTimeout: true, timeoutMessage: "La normal no cambia de pantalla");

        // 2. Maximizada: sigue maximizada en la otra.
        SysCommand(hwnd, 0xF030 /* SC_MAXIMIZE */);
        Retry.WhileFalse(() => IsZoomed(hwnd), WmApp.Timeout, throwOnTimeout: true);
        WmApp.Press(app.ById(main, "Screen" + Number(start)));
        Retry.WhileFalse(() => ScreenOfTarget(hwnd) == start, WmApp.Timeout, throwOnTimeout: true, timeoutMessage: "La maximizada no cambia de pantalla");
        Assert.True(IsZoomed(hwnd), "La maximizada ha dejado de estarlo");

        // 3. Minimizada: sigue minimizada y sale en la otra al restaurarla.
        SysCommand(hwnd, 0xF120 /* SC_RESTORE */);
        SysCommand(hwnd, 0xF020 /* SC_MINIMIZE */);
        Retry.WhileFalse(() => IsIconic(hwnd), WmApp.Timeout, throwOnTimeout: true);
        WmApp.Press(app.ById(main, "RefreshButton"));
        WmApp.Press(app.ById(main, "NextButton"));
        Retry.WhileFalse(() => ScreenOfTarget(hwnd) == other, WmApp.Timeout, throwOnTimeout: true, timeoutMessage: "La minimizada no cambia de pantalla");
        Assert.True(IsIconic(hwnd), "La minimizada ha dejado de estarlo");
        SysCommand(hwnd, 0xF120 /* SC_RESTORE */);
        Retry.WhileFalse(() => !IsIconic(hwnd) && ScreenOfTarget(hwnd) == other, WmApp.Timeout, throwOnTimeout: true, timeoutMessage: "Restaurada no sale en la otra");
        app.Capture(main, "movida");

        // 4. Identificar: un aviso con su número en cada pantalla.
        WmApp.Press(app.ById(main, "IdentifyButton"));
        Retry.WhileFalse(() => VisibleWindows(app.App.ProcessId) >= 1 + Forms.Screen.AllScreens.Length, WmApp.Timeout, TimeSpan.FromMilliseconds(50), throwOnTimeout: true, timeoutMessage: "No salen los números");
        Retry.WhileFalse(() => VisibleWindows(app.App.ProcessId) == 1, TimeSpan.FromSeconds(6), TimeSpan.FromMilliseconds(100), throwOnTimeout: true, timeoutMessage: "Los números no se van");

        // 5. Atajos sobre la ventana activa (la de la prueba), con el aviso en la pantalla de destino.
        Press(target, hwnd, VirtualKeyShort.F9);
        Retry.WhileFalse(() => ScreenOfTarget(hwnd) == start, WmApp.Timeout, throwOnTimeout: true, timeoutMessage: "El atajo de la siguiente no la mueve");
        Retry.WhileFalse(() => VisibleWindows(app.App.ProcessId) >= 2, TimeSpan.FromSeconds(3), TimeSpan.FromMilliseconds(50), throwOnTimeout: true, timeoutMessage: "No sale el aviso en destino");
        Press(target, hwnd, Number(other) == 1 ? VirtualKeyShort.F5 : VirtualKeyShort.F6);
        Retry.WhileFalse(() => ScreenOfTarget(hwnd) == other, WmApp.Timeout, throwOnTimeout: true, timeoutMessage: "El atajo de «pantalla N» no la mueve");
        Press(target, hwnd, VirtualKeyShort.F8);
        Retry.WhileFalse(() => ScreenOfTarget(hwnd) == start, WmApp.Timeout, throwOnTimeout: true, timeoutMessage: "El atajo de la anterior no la mueve");

        // 6. Cerrar la ventana la deja junto al reloj; el atajo de abrir la trae con la ventana activa elegida.
        main.Patterns.Window.Pattern.Close();
        Retry.WhileFalse(() => app.TopWindows().All(w => w.FindFirstDescendant(app.Cf.ByAutomationId("WindowList")) is null || w.IsOffscreen),
            WmApp.Timeout, throwOnTimeout: true, timeoutMessage: "Cerrar no la esconde");
        Assert.False(app.WaitExit(500), "Cerrar la ventana ha cerrado la aplicación");
        Press(target, hwnd, VirtualKeyShort.F11);
        main = app.CurrentMain();
        Retry.WhileFalse(() => app.ById(main, "SelectedTitle").Name == _title, WmApp.Timeout, throwOnTimeout: true, timeoutMessage: "Abrir con el atajo no elige la ventana activa");
        main.Patterns.Window.Pattern.Close();

        // 7. El icono junto al reloj: clic la abre; clic derecho → Salir la cierra.
        var tray = TrayWindow(app.App.ProcessId);
        Assert.NotEqual(0, tray);
        PostMessage(tray, 0x8001, 0, 0x0202);
        main = app.CurrentMain();
        Assert.False(main.IsOffscreen);
        // El menú es una ventana emergente de WPF que se cierra en cuanto otra ventana coge el foco (no
        // hay que traer nada delante justo antes: lo cierra). Si se cierra solo, se vuelve a pedir.
        AutomationElement? exit = null;
        var seen = new List<int>();
        for (var attempt = 0; attempt < 5 && exit is null; attempt++)
        {
            var before = VisibleWindows(app.App.ProcessId);
            PostMessage(tray, 0x8001, 0, 0x0205);
            var popup = Retry.WhileFalse(() => VisibleWindows(app.App.ProcessId) > before, TimeSpan.FromSeconds(3), TimeSpan.FromMilliseconds(20)).Result;
            seen.Add(popup ? VisibleWindows(app.App.ProcessId) - before : 0);
            exit = Retry.WhileNull(() => app.TopWindows().Select(w => w.FindFirstDescendant(app.Cf.ByAutomationId("TrayExit"))).FirstOrDefault(x => x is not null),
                TimeSpan.FromSeconds(6), throwOnTimeout: false).Result;
        }
        Assert.True(exit is not null, $"No sale el menú del reloj (ventanas nuevas visibles por intento: {string.Join(",", seen)}; delante: {GetForegroundWindow()}); ventanas: " + string.Join(" | ",
            app.TopWindows().Select(w => $"'{w.Name}' {w.ControlType} offscreen={w.IsOffscreen} hijos={w.FindAllDescendants().Length}")));
        exit!.AsMenuItem().Invoke();
        Assert.True(app.WaitExit(10000), "Salir no cierra la aplicación");
    }

    /// <summary>Ctrl+Alt+Mayús+tecla con la ventana de prueba delante (si otra cosa coge el foco, se para: es interferencia).</summary>
    private static void Press(Window target, nint hwnd, VirtualKeyShort key)
    {
        target.SetForeground();
        Retry.WhileFalse(() => GetForegroundWindow() == hwnd, TimeSpan.FromSeconds(3), throwOnTimeout: true,
            timeoutMessage: "La ventana de prueba no se queda delante (¿alguien usa el teclado?)");
        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.ALT, VirtualKeyShort.SHIFT, key);
        Thread.Sleep(300);
    }

    /// <summary>Lo mismo que los botones de la barra de título (maximizar, minimizar, restaurar).</summary>
    private static void SysCommand(nint hwnd, int command)
    {
        SendMessage(hwnd, 0x0112 /* WM_SYSCOMMAND */, command, 0);
        Thread.Sleep(400);
    }

    /// <summary>El número que la aplicación da a una pantalla: de izquierda a derecha y de arriba abajo.</summary>
    private static int ScreenNumber(Forms.Screen screen) =>
        Forms.Screen.AllScreens.OrderBy(s => s.Bounds.Left).ThenBy(s => s.Bounds.Top).ThenBy(s => s.DeviceName, StringComparer.OrdinalIgnoreCase)
            .ToList().FindIndex(s => s.DeviceName == screen.DeviceName) + 1;

    /// <summary>Las ventanas visibles de primer nivel de un proceso (por Win32: UI Automation tarda y los avisos duran poco).</summary>
    private static int VisibleWindows(int pid)
    {
        var count = 0;
        EnumWindows((h, _) =>
        {
            GetWindowThreadProcessId(h, out var p);
            if (p == pid && IsWindowVisible(h))
                count++;
            return true;
        }, 0);
        return count;
    }

    private static nint TrayWindow(int pid)
    {
        nint found = 0;
        EnumWindows((h, _) =>
        {
            GetWindowThreadProcessId(h, out var p);
            var sb = new System.Text.StringBuilder(64);
            GetWindowText(h, sb, sb.Capacity);
            if (p == pid && sb.ToString() == "sOCWindowMoverTray")
            {
                found = h;
                return false;
            }
            return true;
        }, 0);
        return found;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct WINDOWPLACEMENT
    {
        public int length, flags, showCmd;
        public POINT ptMinPosition, ptMaxPosition;
        public WmApp.RECT rcNormalPosition;
    }

    private delegate bool EnumProc(nint hwnd, nint data);

    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint hwnd);
    [DllImport("user32.dll")] private static extern bool IsZoomed(nint hwnd);
    [DllImport("user32.dll")] private static extern bool GetWindowPlacement(nint hwnd, ref WINDOWPLACEMENT placement);
    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern nint SendMessage(nint hwnd, uint msg, nint wParam, nint lParam);
    [DllImport("user32.dll")] private static extern bool PostMessage(nint hwnd, uint msg, nint wParam, nint lParam);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc proc, nint data);
    [DllImport("user32.dll")] private static extern int GetWindowThreadProcessId(nint hwnd, out int pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(nint hwnd, System.Text.StringBuilder text, int max);
}
