using SocWindowMover.Screens;

namespace SocWindowMover.Windows;

/// <summary>
/// Un sistema de ventanas que solo ve (y solo mueve) las ventanas que deja pasar
/// <paramref name="allowed"/>: las pantallas son las de verdad, pero cualquier otra ventana no
/// existe para la aplicación. Es lo que usa la prueba de primer arranque (modo aislado con ventanas
/// reales, solo Debug) para no tocar nunca una ventana que no haya abierto la propia prueba.
/// </summary>
public sealed class RestrictedWindowSystem(IWindowSystem inner, Func<nint, bool> allowed) : IWindowSystem
{
    public IReadOnlyList<ScreenInfo> GetScreens() => inner.GetScreens();

    public IReadOnlyList<WindowItem> GetWindows() => [.. inner.GetWindows().Where(w => allowed(w.Handle))];

    public WindowItem? GetWindow(nint handle) => allowed(handle) ? inner.GetWindow(handle) : null;

    public nint GetForegroundWindow()
    {
        var handle = inner.GetForegroundWindow();
        return handle != 0 && allowed(handle) ? handle : 0;
    }

    public MoveOutcome Move(WindowItem window, PixelRect normalBounds) =>
        allowed(window.Handle) ? inner.Move(window, normalBounds) : MoveOutcome.NoWindow;
}
