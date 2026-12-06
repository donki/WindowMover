using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using SocWindowMover.App;
using SocWindowMover.Hotkeys;
using SocWindowMover.Localization;
using SocWindowMover.Settings;
using AppMain = SocWindowMover.App.App;

namespace SocWindowMover.Tests;

[Collection("app")]
public sealed class SettingsWindowTests : IDisposable
{
    private const KeyModifiers Cas = KeyModifiers.Ctrl | KeyModifiers.Alt | KeyModifiers.Shift;

    public SettingsWindowTests() => Ui.Reset();

    public void Dispose() => SettingsWindow.ReadModifiers = () => KeyModifiers.None;

    private static SettingsWindow Open() => Ui.Run(() => Ui.Show(new SettingsWindow()));

    private static void Press(SettingsWindow w, HotkeyAction action, KeyModifiers mods, Key key)
    {
        SettingsWindow.ReadModifiers = () => mods;
        Ui.Run(() =>
        {
            var box = Ui.Find<TextBox>(w, "Hotkey" + action);
            box.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(box)!, 0, key) { RoutedEvent = UIElement.PreviewKeyDownEvent });
        });
    }

    private static string Box(SettingsWindow w, HotkeyAction action) => Ui.Run(() => Ui.Find<TextBox>(w, "Hotkey" + action).Text);

    [Fact]
    public void Ensena_los_atajos_y_las_opciones()
    {
        var w = Open();
        Assert.Equal(Loc.Hotkey(Hotkey.Defaults[HotkeyAction.NextScreen]), Box(w, HotkeyAction.NextScreen));
        Assert.True(Ui.Run(() => Ui.Find<CheckBox>(w, "OptProportional").IsChecked));
        Assert.False(Ui.Run(() => Ui.Find<CheckBox>(w, "OptStartup").IsChecked));
        Assert.Contains(Loc.Action(HotkeyAction.Screen9), Ui.AllText(w));
    }

    [Fact]
    public void Elegir_borrar_y_volver_a_los_de_fabrica()
    {
        var w = Open();
        Press(w, HotkeyAction.NextScreen, KeyModifiers.Ctrl | KeyModifiers.Win, Key.F9);
        Assert.Equal(Loc.Hotkey(new Hotkey(KeyModifiers.Ctrl | KeyModifiers.Win, 0x78)), Box(w, HotkeyAction.NextScreen));
        // Solo una tecla de control: se espera a la tecla.
        Press(w, HotkeyAction.NextScreen, KeyModifiers.Ctrl, Key.LeftCtrl);
        Assert.Equal(Loc.Hotkey(new Hotkey(KeyModifiers.Ctrl | KeyModifiers.Win, 0x78)), Box(w, HotkeyAction.NextScreen));
        // Sin Ctrl, Alt ni Win no vale y se dice.
        Press(w, HotkeyAction.NextScreen, KeyModifiers.Shift, Key.F9);
        Assert.Contains(Loc.Get("ErrHotkeyInvalid"), Ui.AllText(w));
        // Tab y Esc solos son de la ventana.
        Press(w, HotkeyAction.NextScreen, KeyModifiers.None, Key.Tab);
        // Retroceso lo deja sin atajo; el botón de quitar, también.
        Press(w, HotkeyAction.PreviousScreen, KeyModifiers.None, Key.Back);
        Assert.Equal(Loc.Get("HotkeyNone"), Box(w, HotkeyAction.PreviousScreen));
        Ui.Run(() => Ui.Click(Ui.Find<ButtonBase>(w, "ClearOpenApp")));
        Assert.Equal(Loc.Get("HotkeyNone"), Box(w, HotkeyAction.OpenApp));
        // Alt+tecla llega como Key.System.
        SettingsWindow.ReadModifiers = () => KeyModifiers.Alt;
        Ui.Run(() =>
        {
            var box = Ui.Find<TextBox>(w, "HotkeyScreen1");
            var e = new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(box)!, 0, Key.System) { RoutedEvent = UIElement.PreviewKeyDownEvent };
            typeof(KeyEventArgs).GetField("_realKey", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(e, Key.Q);
            box.RaiseEvent(e);
        });

        Ui.Run(() => Ui.Click(Ui.Find<ButtonBase>(w, "RestoreDefaultsButton")));
        Assert.Equal(Loc.Hotkey(Hotkey.Defaults[HotkeyAction.NextScreen]), Box(w, HotkeyAction.NextScreen));
        Assert.Equal(Loc.Hotkey(Hotkey.Defaults[HotkeyAction.OpenApp]), Box(w, HotkeyAction.OpenApp));
    }

    [Fact]
    public void Guardar_comprueba_los_repetidos_y_guarda()
    {
        var w = Open();
        Press(w, HotkeyAction.Screen2, Cas, Key.Right);
        string? said = null;
        Ui.Answer(x => { said = Ui.AllText(x); return false; });
        Ui.Run(() => Ui.Click(Ui.Find<ButtonBase>(w, "SaveButton")));
        Assert.Equal(Loc.Format("ErrHotkeyDuplicate", Loc.Action(HotkeyAction.NextScreen), Loc.Action(HotkeyAction.Screen2)), said);
        Assert.True(Ui.Run(() => w.IsVisible));

        Press(w, HotkeyAction.Screen2, Cas, Key.F2);
        Ui.Run(() =>
        {
            Ui.Find<CheckBox>(w, "OptProportional").IsChecked = false;
            Ui.Find<CheckBox>(w, "OptOverlay").IsChecked = false;
            Ui.Find<CheckBox>(w, "OptStartup").IsChecked = true;
        });
        // Como diálogo, para que «guardar» lo cierre.
        Ui.Run(() => w.Close());
        var dialog = Ui.Run(() => new SettingsWindow());
        Ui.Answer<SettingsWindow>(s =>
        {
            Ui.Find<CheckBox>(s, "OptProportional").IsChecked = false;
            Ui.Find<CheckBox>(s, "OptOverlay").IsChecked = false;
            Ui.Find<CheckBox>(s, "OptStartup").IsChecked = true;
            Ui.Click(Ui.Find<ButtonBase>(s, "SaveButton"));
        });
        Assert.True(Ui.Run(() => SocWindowMover.App.Services.Dialogs.ShowModal(dialog)));
        Assert.False(AppMain.Settings.Proportional);
        Assert.False(AppMain.Settings.ShowOverlay);
        var saved = MoverSettings.Load();
        Assert.False(saved.Proportional);
    }

    [Fact]
    public void Si_no_se_puede_guardar_se_avisa()
    {
        var w = Open();
        var bad = Path.Combine(Ui.SandboxFolder, "bloqueo");
        File.WriteAllText(bad, "x");
        MoverSettings.FilePath = Path.Combine(bad, "settings.json");
        string? said = null;
        Ui.Answer(x => { said = Ui.AllText(x); return false; });
        Ui.Run(() => Ui.Click(Ui.Find<ButtonBase>(w, "SaveButton")));
        Assert.Equal(Loc.Format("ErrSaveSettings", MoverSettings.FilePath), said);
    }

    [Fact]
    public void Abrirla_desde_la_aplicacion_suelta_y_vuelve_a_coger_los_atajos()
    {
        Ui.Run(() => AppMain.Instance!.ShowMain());
        Ui.Answer<SettingsWindow>(s => Ui.Click(Ui.Find<ButtonBase>(s, "CancelButton")));
        Ui.Run(() => AppMain.Instance!.ShowSettings(AppMain.MainView));
        Ui.Answer<SettingsWindow>(s => s.Close());
        Ui.Run(() => AppMain.Instance!.ShowSettings(null));
        Assert.Equal(0, Ui.PendingAnswers);
    }
}

[Collection("app")]
public class GuideWindowTests
{
    [Fact]
    public void Cuatro_pasos_con_su_estado_y_su_boton()
    {
        Ui.Reset();
        var g = Ui.Run(() => Ui.Show(new GuideWindow()));
        Assert.Equal(Loc.Format("GuideStep", 1, 4), Ui.Run(() => Ui.All<TextBlock>(g).First().Text));
        Assert.Equal(Loc.Get("GuideDone"), Ui.Run(() => Ui.Find<TextBlock>(g, "GuideStateText").Text));   // dos pantallas
        Assert.False(Ui.Run(() => Ui.Find<ButtonBase>(g, "GuideBackButton").IsEnabled));

        // Paso 1: abre Configuración → Pantalla.
        Ui.Run(() => Ui.Click(Ui.Find<ButtonBase>(g, "GuideActionButton")));
        Assert.Equal("ms-settings:display", Assert.Single(Ui.Started).FileName);
        Ui.StartFails = true;
        string? said = null;
        Ui.Answer(x => { said = Ui.AllText(x); return false; });
        Ui.Run(() => Ui.Click(Ui.Find<ButtonBase>(g, "GuideActionButton")));
        Assert.Equal(Loc.Format("ErrOpen", "ms-settings:display"), said);

        // Paso 2: identificar (opcional).
        Ui.Run(() => Ui.Click(Ui.Find<ButtonBase>(g, "GuideNextButton")));
        Assert.Equal(Loc.Get("GuideOptional"), Ui.Run(() => Ui.Find<TextBlock>(g, "GuideStateText").Text));
        Ui.Run(() => Ui.Click(Ui.Find<ButtonBase>(g, "GuideActionButton")));

        // Paso 3: los atajos (en modo aislado no hay: opcional) abre los ajustes.
        Ui.Run(() => Ui.Click(Ui.Find<ButtonBase>(g, "GuideNextButton")));
        Ui.Answer<SettingsWindow>(s => s.Close());
        Ui.Run(() => Ui.Click(Ui.Find<ButtonBase>(g, "GuideActionButton")));
        Assert.Equal(0, Ui.PendingAnswers);

        // Paso 4: arrancar con Windows; el último botón termina.
        Ui.Run(() => Ui.Click(Ui.Find<ButtonBase>(g, "GuideNextButton")));
        Ui.Run(() => Ui.Click(Ui.Find<ButtonBase>(g, "GuideActionButton")));
        Assert.Equal(Loc.Get("GuideFinish"), Ui.Run(() => Ui.Find<ButtonBase>(g, "GuideNextButton").ToolTip));
        Ui.Run(() => Ui.Click(Ui.Find<ButtonBase>(g, "GuideBackButton")));
        Assert.Equal(Loc.Format("GuideStep", 3, 4), Ui.Run(() => Ui.All<TextBlock>(g).First().Text));
        Ui.Run(() => Ui.Click(Ui.Find<ButtonBase>(g, "GuideNextButton")));
        Ui.Run(() => Ui.Click(Ui.Find<ButtonBase>(g, "GuideNextButton")));
        Assert.False(Ui.Run(() => g.IsVisible));

        var g2 = Ui.Run(() => Ui.Show(new GuideWindow()));
        Ui.Run(() => Ui.Click(Ui.Find<ButtonBase>(g2, "CloseButton")));
        Assert.False(Ui.Run(() => g2.IsVisible));
    }

    [Fact]
    public void Con_una_pantalla_el_primer_paso_queda_pendiente()
    {
        var sim = Ui.Reset();
        sim.RemoveScreen("\\\\.\\DISPLAY2");
        var g = Ui.Run(() => Ui.Show(new GuideWindow()));
        Assert.Equal(Loc.Get("GuidePending"), Ui.Run(() => Ui.Find<TextBlock>(g, "GuideStateText").Text));
        Ui.Run(() => g.Close());
    }
}

[Collection("app")]
public class OtherWindowTests
{
    [Fact]
    public void Novedades_de_la_version_actual()
    {
        Ui.Reset();
        AppMain.Settings.LastSeenVersion = "2000.1.1.0";
        var n = Ui.Run(() => Ui.Show(new WhatsNewWindow()));
        var text = Ui.AllText(n);
        Assert.Contains(Loc.Format("WhatsNewCurrent", WhatsNew.Load("es")[0].Version), text);
        Assert.Contains(WhatsNew.Load("es")[0].Items[0], text);
        Assert.Equal(WhatsNew.CurrentVersion(), AppMain.Settings.LastSeenVersion);
        Ui.Run(() => Ui.Click(Ui.Find<ButtonBase>(n, "CloseButton")));
        Assert.False(Ui.Run(() => n.IsVisible));
    }

    [Fact]
    public void Acerca_de_version_contacto_novedades_e_idioma()
    {
        Ui.Reset();
        Ui.Run(() => AppMain.Instance!.ShowMain());
        var a = Ui.Run(() => Ui.Show(new AboutWindow()));
        Assert.Equal("v" + WhatsNew.CurrentVersion(), Ui.Run(() => a.VersionLabel.Text));
        Ui.Run(() => Ui.Click(a.ContactButton));
        Assert.Contains("github.com", Assert.Single(Ui.Started).FileName);
        Ui.StartFails = true;
        string? said = null;
        Ui.Answer(x => { said = Ui.AllText(x); return false; });
        Ui.Run(() => Ui.Click(a.ContactButton));
        Assert.Contains("github.com", said);
        Ui.Answer<WhatsNewWindow>(x => x.Close());
        Ui.Run(() => Ui.Click(a.NewsButton));

        // El mismo idioma no hace nada; el otro la reabre traducida (y la principal también).
        Ui.Run(() => Ui.Click(a.SpanishButton));
        Assert.True(Ui.Run(() => a.IsVisible));
        Ui.Answer<AboutWindow>(x => { Assert.Equal("en", Loc.Language); x.Close(); });
        Ui.Run(() => Ui.Click(a.EnglishButton));
        Ui.Settle();
        Ui.Settle();
        Assert.Equal("en", Loc.Language);
        Assert.Equal(0, Ui.PendingAnswers);
        Assert.Equal(Loc.EnglishTable["AppTitle"], Ui.Run(() => AppMain.MainView!.Title));
        var b = Ui.Run(() => Ui.Show(new AboutWindow()));
        Ui.Run(() => Ui.Click(b.CloseButton));
        Ui.Run(() => Loc.Use("es"));
    }

    [Fact]
    public void Los_avisos_en_pantalla_no_salen_en_modo_aislado()
    {
        Ui.Reset();
        var screens = AppMain.Mover.Screens();
        Ui.Run(() => OverlayWindow.Identify(screens));
        Ui.Run(() => OverlayWindow.Moved(screens[1], "Doc"));
        Assert.DoesNotContain(Ui.Run(() => System.Windows.Application.Current.Windows.Cast<Window>().ToList()), w => w is OverlayWindow && w.IsVisible);
    }
}
