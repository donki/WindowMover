using System.Windows;
using SocWindowMover.Engine;
using SocWindowMover.Screens;
using SocWindowMover.Windows;

namespace SocWindowMover.Tests;

/// <summary>Solo con <c>SOC_WM_INTEGRATION=1</c>: tocan las pantallas y ventanas de verdad (General §8.6).</summary>
public sealed class IntegrationFactAttribute : FactAttribute
{
    public const string Variable = "SOC_WM_INTEGRATION";

    public IntegrationFactAttribute()
    {
        if (Environment.GetEnvironmentVariable(Variable) != "1")
            Skip = $"Integración con Win32: {Variable}=1";
    }
}

/// <summary>
/// El motor de Win32 con el escritorio de verdad, moviendo solo una ventana que abre la prueba en su
/// propio proceso (el sistema restringido no deja tocar ninguna otra). Saca una ventana y la activa al
/// maximizarla: se lanza con el cerrojo del escritorio cogido.
/// </summary>
[Collection("app")]
public class Win32IntegrationTests
{
    private static Window OpenTarget(string title) => Ui.Run(() =>
    {
        var w = new Window
        {
            Title = title,
            Width = 420,
            Height = 300,
            WindowStartupLocation = WindowStartupLocation.Manual,
            ShowActivated = false,
        };
        w.Show();
        return w;
    });

    private static nint HandleOf(Window w) => Ui.Run(() => new System.Windows.Interop.WindowInteropHelper(w).Handle);

    [IntegrationFact]
    public void Las_pantallas_de_verdad()
    {
        var screens = ScreenLayout.Order(new Win32WindowSystem().GetScreens());
        Assert.NotEmpty(screens);
        Assert.Single(screens, s => s.IsPrimary);
        Assert.Equal(screens.Count, screens.Select(s => s.Id).Distinct().Count());
        Assert.All(screens, s =>
        {
            Assert.StartsWith("\\\\.\\DISPLAY", s.Id);
            Assert.True(s.Dpi >= 96);
            Assert.True(s.Bounds.OverlapArea(s.WorkArea) == (long)s.WorkArea.Width * s.WorkArea.Height, s.Id);
        });
    }

    [IntegrationFact]
    public void Lista_y_mueve_solo_la_ventana_de_la_prueba()
    {
        Ui.Reset();
        var target = OpenTarget("sOC Window Mover — ventana de prueba " + Guid.NewGuid().ToString("N")[..6]);
        var handle = HandleOf(target);
        try
        {
            // La aplicación no ve sus propias ventanas.
            Assert.DoesNotContain(new Win32WindowSystem().GetWindows(), w => w.Handle == handle);
            var real = new Win32WindowSystem(excludeProcess: -1);
            Assert.Contains(real.GetWindows(), w => w.Handle == handle);
            var system = new RestrictedWindowSystem(real, h => h == handle);
            Assert.Equal([handle], system.GetWindows().Select(w => w.Handle));
            var item = system.GetWindow(handle)!;
            Assert.Equal(WindowShowState.Normal, item.State);
            Assert.StartsWith("sOC Window Mover", item.Title);
            Assert.Equal("testhost", item.ProcessName);
            _ = real.GetForegroundWindow();

            var mover = new WindowMoverService(system, () => true);
            var screens = mover.Screens();
            var from = mover.ScreenOf(item)!;
            var to = screens.FirstOrDefault(s => s.Id != from.Id);
            if (to is null)
            {
                Assert.Equal(MoveOutcome.AlreadyThere, mover.MoveTo(handle, from.Number).Outcome);
                return;
            }

            // Normal.
            var r = mover.MoveTo(handle, to.Number);
            Assert.Equal(MoveOutcome.Moved, r.Outcome);
            Assert.Equal(to.Id, mover.ScreenOf(system.GetWindow(handle)!)!.Id);

            // Maximizada: sigue maximizada, ya en la otra.
            Ui.Run(() => target.WindowState = WindowState.Maximized);
            Assert.Equal(WindowShowState.Maximized, system.GetWindow(handle)!.State);
            Assert.Equal(MoveOutcome.Moved, mover.MoveTo(handle, from.Number).Outcome);
            var max = system.GetWindow(handle)!;
            Assert.Equal(WindowShowState.Maximized, max.State);
            Assert.Equal(from.Id, mover.ScreenOf(max)!.Id);

            // Minimizada: sigue minimizada y vuelve a salir en la otra.
            Ui.Run(() => target.WindowState = WindowState.Normal);
            Ui.Run(() => target.WindowState = WindowState.Minimized);
            Assert.Equal(WindowShowState.Minimized, system.GetWindow(handle)!.State);
            Assert.Equal(MoveOutcome.Moved, mover.MoveTo(handle, to.Number).Outcome);
            var min = system.GetWindow(handle)!;
            Assert.Equal(WindowShowState.Minimized, min.State);
            Assert.Equal(to.Id, mover.ScreenOf(min)!.Id);
            Ui.Run(() => target.WindowState = WindowState.Normal);
            Assert.Equal(to.Id, mover.ScreenOf(system.GetWindow(handle)!)!.Id);
        }
        finally
        {
            Ui.Run(target.Close);
        }
        // Cerrada: ya no existe.
        Assert.Null(new Win32WindowSystem(excludeProcess: -1).GetWindow(handle));
        Assert.Null(new Win32WindowSystem().GetWindow(0));
        var gone = new WindowItem(handle, "x", "x", default, default, WindowShowState.Normal);
        Assert.Equal(MoveOutcome.NoWindow, new Win32WindowSystem(excludeProcess: -1).Move(gone, PixelRect.FromSize(0, 0, 100, 100)));
        Assert.Equal(0, Win32WindowSystem.ProcessIdOf(handle));
    }

    [IntegrationFact]
    public void Minimizada_desde_maximizada_vuelve_maximizada_en_la_otra()
    {
        Ui.Reset();
        var target = OpenTarget("sOC Window Mover — max y min");
        var handle = HandleOf(target);
        try
        {
            var system = new RestrictedWindowSystem(new Win32WindowSystem(excludeProcess: -1), h => h == handle);
            var mover = new WindowMoverService(system, () => true);
            var from = mover.ScreenOf(system.GetWindow(handle)!)!;
            if (mover.Screens().FirstOrDefault(s => s.Id != from.Id) is not { } to)
                return;
            Ui.Run(() => target.WindowState = WindowState.Maximized);
            Ui.Run(() => target.WindowState = WindowState.Minimized);
            Assert.Equal(MoveOutcome.Moved, mover.MoveTo(handle, to.Number).Outcome);
            Assert.Equal(WindowShowState.Minimized, system.GetWindow(handle)!.State);
            ShowWindow(handle, 9 /* SW_RESTORE */);
            Ui.Settle();
            var back = system.GetWindow(handle)!;
            Assert.Equal(WindowShowState.Maximized, back.State);
            Assert.Equal(to.Id, mover.ScreenOf(back)!.Id);
        }
        finally
        {
            Ui.Run(target.Close);
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool ShowWindow(nint hwnd, int cmd);

    [IntegrationFact]
    public void Una_ventana_que_no_se_deja_mover()
    {
        Ui.Reset();
        // Si Windows dice que sí pero la ventana no cambia de sitio, es «no se pudo», no «movida».
        var target = OpenTarget("sOC Window Mover — fija");
        var handle = HandleOf(target);
        try
        {
            var real = new Win32WindowSystem(excludeProcess: -1);
            var item = real.GetWindow(handle)!;
            Assert.Equal(MoveOutcome.Failed, real.Move(item, item.NormalBounds));
            Assert.Equal(Environment.ProcessId, Win32WindowSystem.ProcessIdOf(handle));
        }
        finally
        {
            Ui.Run(target.Close);
        }
    }
}
