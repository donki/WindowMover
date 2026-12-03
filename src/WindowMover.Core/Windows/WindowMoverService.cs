using SocWindowMover.Screens;

namespace SocWindowMover.Windows;

/// <summary>Lo que pasó al mover: el resultado, la ventana y las pantallas de antes y de después.</summary>
/// <param name="Requested">El número de pantalla pedido (en <see cref="MoveOutcome.NoSuchScreen"/>, el que no existe).</param>
public sealed record MoveResult(MoveOutcome Outcome, WindowItem? Window = null, ScreenInfo? From = null, ScreenInfo? To = null, int Requested = 0)
{
    public bool Succeeded => Outcome is MoveOutcome.Moved or MoveOutcome.AlreadyThere;
}

/// <summary>
/// Mover ventanas entre pantallas: a una pantalla concreta o a la siguiente o la anterior. Lo usan
/// igual la ventana (lista y mapa) y los atajos de teclado.
/// </summary>
public sealed class WindowMoverService(IWindowSystem system, Func<bool> proportional)
{
    public IWindowSystem System { get; } = system;

    /// <summary>Las pantallas, numeradas como las enseña la aplicación.</summary>
    public IReadOnlyList<ScreenInfo> Screens() => ScreenLayout.Order(System.GetScreens());

    /// <summary>La pantalla en la que está la ventana, numerada; null si no hay pantallas.</summary>
    public ScreenInfo? ScreenOf(WindowItem window, IReadOnlyList<ScreenInfo>? screens = null) =>
        ScreenLayout.ScreenOf(window.LocatingBounds, screens ?? Screens());

    /// <summary>Lleva la ventana a la pantalla <paramref name="number"/> (1, 2…).</summary>
    public MoveResult MoveTo(nint handle, int number)
    {
        var screens = Screens();
        if (System.GetWindow(handle) is not { } window)
            return new MoveResult(MoveOutcome.NoWindow);
        var target = screens.FirstOrDefault(s => s.Number == number);
        if (target is null)
            return new MoveResult(MoveOutcome.NoSuchScreen, window, ScreenOf(window, screens), Requested: number);
        return MoveCore(window, target, screens);
    }

    /// <summary>Lleva la ventana a la pantalla siguiente (+1) o anterior (−1), dando la vuelta.</summary>
    public MoveResult MoveBy(nint handle, int delta)
    {
        var screens = Screens();
        if (System.GetWindow(handle) is not { } window)
            return new MoveResult(MoveOutcome.NoWindow);
        var from = ScreenOf(window, screens);
        if (from is null || screens.Count < 2)
            return new MoveResult(MoveOutcome.OneScreen, window, from, from);
        return MoveCore(window, ScreenLayout.Step(from, delta, screens), screens);
    }

    private MoveResult MoveCore(WindowItem window, ScreenInfo target, IReadOnlyList<ScreenInfo> screens)
    {
        var from = ScreenOf(window, screens) ?? target;
        if (from.Id == target.Id)
            return new MoveResult(MoveOutcome.AlreadyThere, window, from, target);

        // Se calcula con el rectángulo sin maximizar: es el que la ventana recuerda y el que vuelve a
        // tener al restaurarla. Si ese rectángulo estaba en otra pantalla que la ventana maximizada
        // (pasa al arrastrar una maximizada), se toma como si estuviera en la de origen.
        var normal = window.NormalBounds;
        var normalScreen = ScreenLayout.ScreenOf(normal, screens) ?? from;
        var source = normalScreen.Id == from.Id ? from.WorkArea : normalScreen.WorkArea;
        var bounds = Placement.Relocate(normal, source, target.WorkArea, proportional());

        var outcome = System.Move(window, bounds);
        var after = System.GetWindow(window.Handle) ?? window;
        return new MoveResult(outcome, after, from, target);
    }
}
