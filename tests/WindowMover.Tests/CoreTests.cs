using SocWindowMover.Screens;
using SocWindowMover.Windows;

namespace SocWindowMover.Tests;

public class PixelRectTests
{
    [Fact]
    public void Medidas_y_vacio()
    {
        var r = PixelRect.FromSize(10, 20, 300, 200);
        Assert.Equal(new PixelRect(10, 20, 310, 220), r);
        Assert.Equal(300, r.Width);
        Assert.Equal(200, r.Height);
        Assert.False(r.IsEmpty);
        Assert.True(new PixelRect(5, 5, 5, 50).IsEmpty);
        Assert.True(new PixelRect(5, 5, 50, 4).IsEmpty);
        Assert.Equal((160, 120), r.Center);
        Assert.Equal(PixelRect.FromSize(15, 10, 300, 200), r.Offset(5, -10));
        Assert.Equal("10,20 300×200", r.ToString());
    }

    [Fact]
    public void Solape_y_distancia()
    {
        var a = PixelRect.FromSize(0, 0, 100, 100);
        Assert.Equal(2500, a.OverlapArea(PixelRect.FromSize(50, 50, 100, 100)));
        Assert.Equal(0, a.OverlapArea(PixelRect.FromSize(100, 0, 10, 10)));   // solo se tocan
        Assert.Equal(0, a.OverlapArea(PixelRect.FromSize(-50, 200, 10, 10)));
        Assert.Equal(0, a.DistanceSquaredTo(50, 50));
        Assert.Equal(100, a.DistanceSquaredTo(-10, 50));
        Assert.Equal(121, a.DistanceSquaredTo(110, 50));    // la derecha no entra: 100 está fuera
        Assert.Equal(25 + 1, a.DistanceSquaredTo(-5, 100)); // abajo, igual
    }
}

public class ScreenLayoutTests
{
    private static ScreenInfo S(string id, int left, int top, int w = 1920, int h = 1080, bool primary = false) =>
        new(0, id, id, PixelRect.FromSize(left, top, w, h), PixelRect.FromSize(left, top, w, h - 48), primary);

    [Fact]
    public void Numera_de_izquierda_a_derecha_y_de_arriba_abajo()
    {
        var ordered = ScreenLayout.Order([S("C", 1920, 0), S("A", -1920, 0), S("B", 0, 0, primary: true), S("D", 1920, -1080), S("e", 1920, 0)]);
        Assert.Equal(["A", "B", "D", "C", "e"], ordered.Select(s => s.Id));
        Assert.Equal([1, 2, 3, 4, 5], ordered.Select(s => s.Number));
        Assert.Empty(ScreenLayout.Order([]));
    }

    [Fact]
    public void Pantalla_de_un_rectangulo()
    {
        var screens = ScreenLayout.Order([S("izq", 0, 0), S("der", 1920, 0)]);
        Assert.Equal("izq", ScreenLayout.ScreenOf(PixelRect.FromSize(100, 100, 400, 300), screens)!.Id);
        // A caballo: la que más parte tiene.
        Assert.Equal("der", ScreenLayout.ScreenOf(PixelRect.FromSize(1800, 100, 400, 300), screens)!.Id);
        // Fuera de todas: la más cercana a su centro.
        Assert.Equal("der", ScreenLayout.ScreenOf(PixelRect.FromSize(5000, 100, 100, 100), screens)!.Id);
        Assert.Equal("izq", ScreenLayout.ScreenOf(PixelRect.FromSize(-32000, -32000, 160, 28), screens)!.Id);
        Assert.Null(ScreenLayout.ScreenOf(PixelRect.FromSize(0, 0, 10, 10), []));
    }

    [Fact]
    public void Siguiente_y_anterior_dan_la_vuelta()
    {
        var screens = ScreenLayout.Order([S("a", 0, 0), S("b", 1920, 0), S("c", 3840, 0)]);
        Assert.Equal("b", ScreenLayout.Step(screens[0], 1, screens).Id);
        Assert.Equal("a", ScreenLayout.Step(screens[2], 1, screens).Id);
        Assert.Equal("c", ScreenLayout.Step(screens[0], -1, screens).Id);
        Assert.Equal("b", ScreenLayout.Step(screens[0], -5, screens).Id);
        Assert.Same(screens[1], ScreenLayout.Step(screens[1], 1, []));
        // Una pantalla que ya no está: se cuenta desde la primera.
        Assert.Equal("b", ScreenLayout.Step(S("x", 9, 9), 1, screens).Id);
    }

    [Fact]
    public void Union_de_todas()
    {
        Assert.Equal(new PixelRect(-1920, -180, 4480, 1260), ScreenLayout.Union([S("a", -1920, 0), S("b", 1920, -180, 2560, 1440)]));
        Assert.Equal(default, ScreenLayout.Union([]));
    }

    [Fact]
    public void Escala_en_tanto_por_ciento()
    {
        Assert.Equal(100, S("a", 0, 0).ScalePercent);
        Assert.Equal(150, (S("a", 0, 0) with { Dpi = 144 }).ScalePercent);
        Assert.Equal(125, (S("a", 0, 0) with { Dpi = 120 }).ScalePercent);
    }
}

public class PlacementTests
{
    private static readonly PixelRect Small = PixelRect.FromSize(0, 0, 1920, 1032);
    private static readonly PixelRect Big = PixelRect.FromSize(1920, -180, 2560, 1392);

    [Fact]
    public void Proporcional_ocupa_la_misma_parte()
    {
        // La mitad izquierda sigue siendo la mitad izquierda.
        var half = Placement.Relocate(PixelRect.FromSize(0, 0, 960, 1032), Small, Big, proportional: true);
        Assert.Equal(PixelRect.FromSize(1920, -180, 1280, 1392), half);
        var back = Placement.Relocate(half, Big, Small, proportional: true);
        Assert.Equal(PixelRect.FromSize(0, 0, 960, 1032), back);
    }

    [Fact]
    public void Sin_proporcion_conserva_tamano_y_sitio_relativo()
    {
        // Pegada a la derecha sigue pegada a la derecha.
        var right = Placement.Relocate(PixelRect.FromSize(1120, 100, 800, 600), Small, Big, proportional: false);
        Assert.Equal(800, right.Width);
        Assert.Equal(600, right.Height);
        Assert.Equal(Big.Right, right.Right);
        // Centrada sigue centrada.
        var centered = Placement.Relocate(PixelRect.FromSize(560, 216, 800, 600), Small, Big, proportional: false);
        Assert.Equal(Big.Left + (Big.Width - 800) / 2, centered.Left);
        // Más grande que el destino: se encoge y no se sale.
        var huge = Placement.Relocate(PixelRect.FromSize(1920, -180, 2560, 1392), Big, Small, proportional: false);
        Assert.Equal(Small, huge);
    }

    [Fact]
    public void Nunca_se_sale_del_area_de_trabajo()
    {
        var odd = Placement.Relocate(PixelRect.FromSize(-300, -300, 500, 400), Small, Big, proportional: true);
        Assert.True(odd.Left >= Big.Left && odd.Top >= Big.Top && odd.Right <= Big.Right && odd.Bottom <= Big.Bottom, odd.ToString());
        var fromNothing = Placement.Relocate(PixelRect.FromSize(10, 10, 100, 100), default, Small, proportional: true);
        Assert.Equal(PixelRect.FromSize(10, 10, 100, 100), fromNothing);
        var toNothing = PixelRect.FromSize(10, 10, 100, 100);
        Assert.Equal(toNothing, Placement.Relocate(toNothing, Small, default, proportional: false));
    }
}

public class WindowMoverServiceTests
{
    private static (SimulatedWindowSystem Sim, WindowMoverService Mover) Desktop(bool proportional = true)
    {
        var sim = SimulatedWindowSystem.CreateDefault(k => k);
        return (sim, new WindowMoverService(sim, () => proportional));
    }

    private static nint Handle(SimulatedWindowSystem sim, string process) => sim.GetWindows().Single(w => w.ProcessName == process).Handle;

    [Fact]
    public void El_escritorio_simulado_se_numera_bien()
    {
        var (sim, mover) = Desktop();
        var screens = mover.Screens();
        Assert.Equal(["\\\\.\\DISPLAY1", "\\\\.\\DISPLAY2"], screens.Select(s => s.Id));
        Assert.True(screens[0].IsPrimary);
        Assert.Equal(150, screens[1].ScalePercent);
        Assert.Equal(5, sim.GetWindows().Count);
        Assert.Equal(1, mover.ScreenOf(sim.GetWindow(Handle(sim, "editor"))!)!.Number);
        Assert.Equal(2, mover.ScreenOf(sim.GetWindow(Handle(sim, "hojas"))!)!.Number);
        // La minimizada está fuera de la pantalla, pero cuenta donde volverá a salir.
        Assert.Equal(1, mover.ScreenOf(sim.GetWindow(Handle(sim, "fotos"))!)!.Number);
        Assert.Equal(sim.GetWindows()[0].Handle, sim.GetForegroundWindow());
    }

    [Fact]
    public void Mover_una_normal_a_otra_pantalla_y_volver()
    {
        var (sim, mover) = Desktop();
        var h = Handle(sim, "editor");
        var r = mover.MoveTo(h, 2);
        Assert.Equal(MoveOutcome.Moved, r.Outcome);
        Assert.True(r.Succeeded);
        Assert.Equal(1, r.From!.Number);
        Assert.Equal(2, r.To!.Number);
        Assert.Equal(2, mover.ScreenOf(r.Window!)!.Number);
        Assert.Equal(MoveOutcome.AlreadyThere, mover.MoveTo(h, 2).Outcome);
        Assert.True(mover.MoveTo(h, 2).Succeeded);
        var back = mover.MoveBy(h, +1);   // con dos pantallas, la siguiente de la 2 es la 1
        Assert.Equal(1, back.To!.Number);
        Assert.Equal(PixelRect.FromSize(100, 80, 900, 700), sim.GetWindow(h)!.Bounds);
    }

    [Fact]
    public void La_maximizada_sigue_maximizada_y_la_minimizada_minimizada()
    {
        var (sim, mover) = Desktop();
        var max = Handle(sim, "hojas");
        Assert.Equal(MoveOutcome.Moved, mover.MoveBy(max, -1).Outcome);
        var after = sim.GetWindow(max)!;
        Assert.Equal(WindowShowState.Maximized, after.State);
        Assert.Equal(mover.Screens()[0].WorkArea, after.Bounds);

        var min = Handle(sim, "fotos");
        var before = sim.GetWindow(min)!.Bounds;
        Assert.Equal(MoveOutcome.Moved, mover.MoveTo(min, 2).Outcome);
        var moved = sim.GetWindow(min)!;
        Assert.Equal(WindowShowState.Minimized, moved.State);
        Assert.Equal(before, moved.Bounds);
        Assert.Equal(2, mover.ScreenOf(moved)!.Number);
    }

    [Fact]
    public void Maximizada_con_el_rectangulo_normal_en_otra_pantalla()
    {
        var sim = new SimulatedWindowSystem();
        sim.AddScreen("A", "A", PixelRect.FromSize(0, 0, 1000, 1000), PixelRect.FromSize(0, 0, 1000, 1000), true);
        sim.AddScreen("B", "B", PixelRect.FromSize(1000, 0, 2000, 1000), PixelRect.FromSize(1000, 0, 2000, 1000), false);
        sim.AddScreen("C", "C", PixelRect.FromSize(3000, 0, 1000, 1000), PixelRect.FromSize(3000, 0, 1000, 1000), false);
        // Maximizada en B pero con el rectángulo normal en A (se arrastró maximizada).
        var h = sim.AddWindow("w", "p", PixelRect.FromSize(0, 0, 500, 1000), WindowShowState.Maximized, PixelRect.FromSize(1000, 0, 2000, 1000));
        var mover = new WindowMoverService(sim, () => true);
        Assert.Equal(MoveOutcome.Moved, mover.MoveTo(h, 3).Outcome);
        // Se toma el rectángulo de A: la mitad de A es la mitad de C.
        Assert.Equal(PixelRect.FromSize(3000, 0, 500, 1000), sim.Moves[^1].Bounds);
        // Y con el normal en la misma pantalla que la maximizada, desde su área de trabajo.
        var h2 = sim.AddWindow("w2", "p", PixelRect.FromSize(1000, 0, 1000, 1000), WindowShowState.Maximized, PixelRect.FromSize(1000, 0, 2000, 1000));
        Assert.Equal(MoveOutcome.Moved, mover.MoveTo(h2, 1).Outcome);
        Assert.Equal(PixelRect.FromSize(0, 0, 500, 1000), sim.Moves[^1].Bounds);
    }

    [Fact]
    public void Los_que_no_salen()
    {
        var (sim, mover) = Desktop();
        Assert.Equal(MoveOutcome.NoWindow, mover.MoveTo(0x999, 1).Outcome);
        Assert.Equal(MoveOutcome.NoWindow, mover.MoveBy(0x999, 1).Outcome);
        var h = Handle(sim, "editor");
        var none = mover.MoveTo(h, 7);
        Assert.Equal(MoveOutcome.NoSuchScreen, none.Outcome);
        Assert.Equal(7, none.Requested);
        Assert.False(none.Succeeded);

        Assert.Equal(MoveOutcome.Denied, mover.MoveTo(Handle(sim, "consola"), 1).Outcome);
        sim.Stick(h);
        Assert.Equal(MoveOutcome.Failed, mover.MoveTo(h, 2).Outcome);

        sim.RemoveScreen("\\\\.\\DISPLAY2");
        Assert.Equal(MoveOutcome.OneScreen, mover.MoveBy(h, 1).Outcome);
        sim.RemoveScreen("\\\\.\\DISPLAY1");
        Assert.Equal(MoveOutcome.OneScreen, mover.MoveBy(h, 1).Outcome);
        Assert.Null(mover.ScreenOf(sim.GetWindow(h)!));
    }

    [Fact]
    public void Una_ventana_que_se_cierra_entre_medias()
    {
        var sim = new SimulatedWindowSystem();
        sim.AddScreen("A", "A", PixelRect.FromSize(0, 0, 100, 100), PixelRect.FromSize(0, 0, 100, 100), true);
        var h = sim.AddWindow("w", "p", PixelRect.FromSize(0, 0, 50, 50));
        var item = sim.GetWindow(h)!;
        sim.Close(h);
        Assert.Null(sim.GetWindow(h));
        Assert.Equal(MoveOutcome.NoWindow, sim.Move(item, PixelRect.FromSize(0, 0, 10, 10)));
    }

    [Fact]
    public void Sin_proporcion_usa_el_ajuste()
    {
        var (sim, mover) = Desktop(proportional: false);
        var h = Handle(sim, "editor");
        mover.MoveTo(h, 2);
        Assert.Equal(900, sim.GetWindow(h)!.Bounds.Width);
    }

    [Fact]
    public void El_sistema_restringido_solo_ve_las_permitidas()
    {
        var sim = SimulatedWindowSystem.CreateDefault(k => k);
        var editor = Handle(sim, "editor");
        var terminal = Handle(sim, "terminal");
        var only = new RestrictedWindowSystem(sim, h => h == terminal);
        Assert.Equal(2, only.GetScreens().Count);
        Assert.Equal([terminal], only.GetWindows().Select(w => w.Handle));
        Assert.Null(only.GetWindow(editor));
        Assert.NotNull(only.GetWindow(terminal));
        Assert.Equal(0, only.GetForegroundWindow());   // la de delante es el editor
        sim.Foreground = terminal;
        Assert.Equal(terminal, only.GetForegroundWindow());
        sim.Foreground = 0;
        Assert.Equal(0, only.GetForegroundWindow());
        Assert.Equal(MoveOutcome.NoWindow, only.Move(sim.GetWindow(editor)!, PixelRect.FromSize(0, 0, 10, 10)));
        Assert.Empty(sim.Moves);
        Assert.Equal(MoveOutcome.Moved, only.Move(sim.GetWindow(terminal)!, PixelRect.FromSize(0, 0, 10, 10)));
        var mover = new WindowMoverService(only, () => true);
        Assert.Equal(MoveOutcome.NoWindow, mover.MoveTo(editor, 2).Outcome);
    }
}
