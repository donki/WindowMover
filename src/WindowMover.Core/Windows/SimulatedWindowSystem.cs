using SocWindowMover.Screens;

namespace SocWindowMover.Windows;

/// <summary>
/// Un escritorio de mentira para el modo aislado (General §8.4) y el banco de pruebas: dos pantallas
/// (una de 1920×1080 al 100 % y otra de 2560×1440 al 150 % a su derecha, un poco más alta) y unas
/// ventanas con nombres inventados. Mover cambia sus rectángulos; nunca se toca una ventana de verdad.
/// </summary>
public sealed class SimulatedWindowSystem : IWindowSystem
{
    private readonly object _gate = new();
    private readonly List<ScreenInfo> _screens = [];
    private readonly List<WindowItem> _windows = [];
    private readonly HashSet<nint> _protected = [];
    private readonly HashSet<nint> _stuck = [];

    /// <summary>Lo que se pidió mover, en orden (para las pruebas).</summary>
    public List<(nint Handle, PixelRect Bounds)> Moves { get; } = [];

    public nint Foreground { get; set; }

    /// <summary>El escritorio de siempre (<paramref name="names"/>: los títulos en el idioma de la interfaz).</summary>
    public static SimulatedWindowSystem CreateDefault(Func<string, string> names)
    {
        var sim = new SimulatedWindowSystem();
        // A propósito en orden distinto del de la pantalla: la aplicación las numera ella.
        sim.AddScreen("\\\\.\\DISPLAY2", names("SimScreenWide"), PixelRect.FromSize(1920, -180, 2560, 1440), PixelRect.FromSize(1920, -180, 2560, 1392), false, 144);
        sim.AddScreen("\\\\.\\DISPLAY1", names("SimScreenLaptop"), PixelRect.FromSize(0, 0, 1920, 1080), PixelRect.FromSize(0, 0, 1920, 1032), true, 96);
        sim.AddWindow(names("SimWindowNotes"), "editor", PixelRect.FromSize(100, 80, 900, 700));
        sim.AddWindow(names("SimWindowBudget"), "hojas", PixelRect.FromSize(2200, 0, 1600, 1000), WindowShowState.Maximized,
            PixelRect.FromSize(1920, -180, 2560, 1392));
        sim.AddWindow(names("SimWindowPhotos"), "fotos", PixelRect.FromSize(300, 200, 800, 600), WindowShowState.Minimized,
            PixelRect.FromSize(-32000, -32000, 160, 28));
        sim.AddWindow(names("SimWindowTerminal"), "terminal", PixelRect.FromSize(960, 0, 960, 1032));
        var admin = sim.AddWindow(names("SimWindowAdmin"), "consola", PixelRect.FromSize(2400, 300, 1000, 600));
        sim.Protect(admin);
        sim.Foreground = sim._windows[0].Handle;
        return sim;
    }

    public ScreenInfo AddScreen(string id, string name, PixelRect bounds, PixelRect workArea, bool primary, int dpi = 96)
    {
        var screen = new ScreenInfo(0, id, name, bounds, workArea, primary, dpi);
        lock (_gate)
            _screens.Add(screen);
        return screen;
    }

    public void RemoveScreen(string id)
    {
        lock (_gate)
            _screens.RemoveAll(s => s.Id == id);
    }

    /// <param name="shown">Donde se ve si no es normal (la maximizada ocupa su pantalla; la minimizada, fuera).</param>
    public nint AddWindow(string title, string process, PixelRect normal, WindowShowState state = WindowShowState.Normal, PixelRect? shown = null)
    {
        lock (_gate)
        {
            var handle = (nint)(0x1000 + _windows.Count * 0x10);
            _windows.Add(new WindowItem(handle, title, process, shown ?? normal, normal, state));
            return handle;
        }
    }

    public void Close(nint handle)
    {
        lock (_gate)
            _windows.RemoveAll(w => w.Handle == handle);
    }

    /// <summary>Esa ventana es «de administrador»: moverla da <see cref="MoveOutcome.Denied"/>.</summary>
    public void Protect(nint handle)
    {
        lock (_gate)
            _protected.Add(handle);
    }

    /// <summary>Esa ventana no se deja mover: moverla da <see cref="MoveOutcome.Failed"/>.</summary>
    public void Stick(nint handle)
    {
        lock (_gate)
            _stuck.Add(handle);
    }

    public IReadOnlyList<ScreenInfo> GetScreens()
    {
        lock (_gate)
            return [.. _screens];
    }

    public IReadOnlyList<WindowItem> GetWindows()
    {
        lock (_gate)
            return [.. _windows];
    }

    public WindowItem? GetWindow(nint handle)
    {
        lock (_gate)
            return _windows.FirstOrDefault(w => w.Handle == handle);
    }

    public nint GetForegroundWindow() => Foreground;

    public MoveOutcome Move(WindowItem window, PixelRect normalBounds)
    {
        lock (_gate)
        {
            Moves.Add((window.Handle, normalBounds));
            var index = _windows.FindIndex(w => w.Handle == window.Handle);
            if (index < 0)
                return MoveOutcome.NoWindow;
            if (_protected.Contains(window.Handle))
                return MoveOutcome.Denied;
            if (_stuck.Contains(window.Handle))
                return MoveOutcome.Failed;
            var current = _windows[index];
            var shown = current.State switch
            {
                WindowShowState.Maximized => (ScreenLayout.ScreenOf(normalBounds, _screens)?.WorkArea) ?? normalBounds,
                WindowShowState.Minimized => current.Bounds,
                _ => normalBounds,
            };
            _windows[index] = current with { Bounds = shown, NormalBounds = normalBounds };
            return MoveOutcome.Moved;
        }
    }
}
