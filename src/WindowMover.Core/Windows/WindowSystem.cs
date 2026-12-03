using SocWindowMover.Screens;

namespace SocWindowMover.Windows;

public enum WindowShowState
{
    Normal,
    Maximized,
    Minimized,
}

/// <summary>
/// Una ventana de la lista. <see cref="Bounds"/> es donde está ahora; <see cref="NormalBounds"/>,
/// donde está (o estaría) sin maximizar ni minimizar, que es lo que se mueve.
/// </summary>
public sealed record WindowItem(
    nint Handle,
    string Title,
    string ProcessName,
    PixelRect Bounds,
    PixelRect NormalBounds,
    WindowShowState State)
{
    /// <summary>El rectángulo con el que se decide en qué pantalla está (una minimizada, por el de sin minimizar).</summary>
    public PixelRect LocatingBounds => State == WindowShowState.Minimized ? NormalBounds : Bounds;
}

public enum MoveOutcome
{
    /// <summary>Movida.</summary>
    Moved,

    /// <summary>Ya estaba en esa pantalla: no se toca.</summary>
    AlreadyThere,

    /// <summary>No hay ventana (se cerró, o no hay ninguna activa).</summary>
    NoWindow,

    /// <summary>No hay pantalla con ese número.</summary>
    NoSuchScreen,

    /// <summary>Solo hay una pantalla: no hay a dónde ir.</summary>
    OneScreen,

    /// <summary>Windows no deja moverla: es de un programa abierto como administrador.</summary>
    Denied,

    /// <summary>Se pidió y la ventana no se movió (o no deja que la muevan).</summary>
    Failed,
}

/// <summary>
/// Las pantallas y las ventanas del escritorio. La de verdad es la de Win32 (WindowMover.Engine);
/// el modo aislado y el banco de pruebas usan <see cref="SimulatedWindowSystem"/>.
/// </summary>
public interface IWindowSystem
{
    /// <summary>Las pantallas, sin numerar (<see cref="ScreenLayout.Order"/> les pone el número).</summary>
    IReadOnlyList<ScreenInfo> GetScreens();

    /// <summary>Las ventanas que se pueden mover, como las de Alt+Tab (sin las de esta aplicación), de la de delante a la de atrás.</summary>
    IReadOnlyList<WindowItem> GetWindows();

    /// <summary>Una ventana por su identificador, aunque no esté en la lista; null si ya no existe.</summary>
    WindowItem? GetWindow(nint handle);

    /// <summary>La ventana de primer plano (la que recibe el teclado), o 0.</summary>
    nint GetForegroundWindow();

    /// <summary>
    /// Pone la ventana con <paramref name="normalBounds"/> de tamaño sin maximizar y la deja como
    /// estaba (una maximizada se vuelve a maximizar, ya en su pantalla nueva; una minimizada sigue
    /// minimizada y al restaurarla sale allí).
    /// </summary>
    MoveOutcome Move(WindowItem window, PixelRect normalBounds);
}
