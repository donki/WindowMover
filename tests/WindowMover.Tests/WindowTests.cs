using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using SocWindowMover.App;
using SocWindowMover.App.Services;
using SocWindowMover.Hotkeys;
using SocWindowMover.Localization;
using SocWindowMover.Settings;
using SocWindowMover.Windows;
using AppMain = SocWindowMover.App.App;

namespace SocWindowMover.Tests;

/// <summary>Las ventanas de la aplicación en el hilo de interfaz de las pruebas, contra el escritorio simulado.</summary>
[Collection("app")]
public class MainWindowTests
{
    private static MainWindow Open()
    {
        Ui.Run(() => AppMain.Instance!.ShowMain());
        Ui.Settle();
        return Ui.Run(() => AppMain.MainView!);
    }

    private static List<WindowRow> Rows(MainWindow w) => Ui.Run(() => ((IEnumerable<WindowRow>)w.WindowList.ItemsSource).ToList());

    private static void Pick(MainWindow w, string processLine)
    {
        Ui.Run(() => w.WindowList.SelectedItem = ((IEnumerable<WindowRow>)w.WindowList.ItemsSource).First(r => r.Line.Contains(processLine)));
        Ui.Settle();
    }

    [Fact]
    public void Arranca_con_la_lista_y_el_mapa()
    {
        var sim = Ui.Reset();
        var w = Open();
        var rows = Rows(w);
        Assert.Equal(5, rows.Count);
        Assert.Equal("5", Ui.Run(() => w.WindowCount.Text));
        Assert.Equal(Loc.Format("ScreensCount", 2), Ui.Run(() => w.ScreenCount.Text));
        Assert.Contains(Loc.Get("StateMaximized"), rows.Single(r => r.Line.Contains("hojas")).Line);
        Assert.Contains(Loc.Get("StateMinimized"), rows.Single(r => r.Line.Contains("fotos")).Line);
        Assert.Equal(Loc.Get("PickWindowHint"), Ui.Run(() => w.OnScreenText.Text));
        // Sin ventana elegida no se puede mover.
        Assert.False(Ui.Run(() => w.NextButton.IsEnabled));
        Ui.Run(() => w.Width = 1040);
        Ui.Settle();
        Assert.Equal(2, Ui.Run(() => w.MapCanvas.Children.OfType<Button>().Count()));
        Assert.Equal(string.Empty, AppMain.HotkeyStatus());   // modo aislado: sin atajos ni aviso
        Assert.NotEqual(0, sim.Foreground);
    }

    [Fact]
    public void Elegir_dice_en_que_pantalla_esta_y_la_marca()
    {
        Ui.Reset();
        var w = Open();
        Pick(w, "editor");
        Assert.Equal(Loc.Format("WindowOnScreen", 1, Loc.Get("SimScreenLaptop")), Ui.Run(() => w.OnScreenText.Text));
        Assert.Contains("1920", Ui.Run(() => w.DetailsText.Text));
        Assert.Contains(Loc.Get("PrimaryTag"), Ui.Run(() => w.DetailsText.Text));
        Assert.Equal(Loc.Get("MoveHint"), Ui.Run(() => w.HintText.Text));
        var numbers = Ui.Run(() => w.NumberButtons.Children.OfType<Button>().Select(b => (b.Content as string, b.IsEnabled)).ToList());
        Assert.Equal([("1", false), ("2", true)], numbers);
        // El mapa: la pantalla 1 marcada y sin poder pulsarla; la ventana dibujada encima.
        var tiles = Ui.Run(() => w.MapCanvas.Children.OfType<Button>().Select(b => b.IsEnabled).ToList());
        Assert.Equal([false, true], tiles);
        Assert.Single(Ui.Run(() => w.MapCanvas.Children.OfType<Border>().ToList()));
        Pick(w, "fotos");
        Assert.Equal(Loc.Format("WindowOnScreenMin", 1, Loc.Get("SimScreenLaptop")), Ui.Run(() => w.OnScreenText.Text));
        Pick(w, "hojas");
        Assert.Contains("150", Ui.Run(() => w.DetailsText.Text));
    }

    [Fact]
    public void Mover_con_el_numero_con_el_mapa_y_con_las_flechas()
    {
        var sim = Ui.Reset();
        var w = Open();
        Pick(w, "editor");
        var editor = sim.GetWindows().Single(x => x.ProcessName == "editor").Handle;

        Ui.Run(() => Ui.Click(w.NumberButtons.Children.OfType<Button>().Last()));
        Assert.Equal(2, AppMain.Mover.ScreenOf(sim.GetWindow(editor)!)!.Number);
        Assert.Contains(Loc.Get("SimWindowNotes"), Ui.Run(() => w.StatusText.Text));
        Assert.Equal(Loc.Format("WindowOnScreen", 2, Loc.Get("SimScreenWide")), Ui.Run(() => w.OnScreenText.Text));

        Ui.Run(() => Ui.Click(w.MapCanvas.Children.OfType<Button>().First()));
        Assert.Equal(1, AppMain.Mover.ScreenOf(sim.GetWindow(editor)!)!.Number);

        Ui.Run(() => Ui.Click(w.NextButton));
        Assert.Equal(2, AppMain.Mover.ScreenOf(sim.GetWindow(editor)!)!.Number);
        Ui.Run(() => Ui.Click(w.PreviousButton));
        Assert.Equal(1, AppMain.Mover.ScreenOf(sim.GetWindow(editor)!)!.Number);
        Assert.Equal(4, sim.Moves.Count);
    }

    [Fact]
    public void Si_no_se_puede_mover_lo_dice_en_un_aviso()
    {
        var sim = Ui.Reset();
        var w = Open();
        Pick(w, "consola");
        string? said = null;
        Ui.Answer(x => { said = Ui.AllText(x); return false; });
        Ui.Run(() => Ui.Click(w.PreviousButton));
        Assert.Contains(Loc.Get("SimWindowAdmin"), said);
        Assert.Contains(Loc.Get("ErrDenied").Split('«')[0], said);
        Assert.Equal(0, Ui.PendingAnswers);

        // Se cierra mientras está elegida: «ya no está».
        Pick(w, "terminal");
        sim.Close(sim.GetWindows().Single(x => x.ProcessName == "terminal").Handle);
        Ui.Answer(x => { said = Ui.AllText(x); return false; });
        Ui.Run(() => Ui.Click(w.NextButton));
        Assert.Contains(Loc.Get("ErrNoWindow"), said);
        Assert.Equal(4, Rows(w).Count);
    }

    [Fact]
    public void Buscar_por_titulo_o_programa()
    {
        Ui.Reset();
        var w = Open();
        Ui.Run(() => w.SearchBox.Text = "TERMINAL");
        Assert.Single(Rows(w));
        Assert.Equal(Visibility.Collapsed, Ui.Run(() => w.SearchPlaceholder.Visibility));
        Ui.Run(() => w.SearchBox.Text = Loc.Get("SimWindowNotes")[..5]);
        Assert.Single(Rows(w));
        Ui.Run(() => w.SearchBox.Text = "nada de nada");
        Assert.Empty(Rows(w));
        Assert.Equal(Loc.Format("NoMatches", "nada de nada"), Ui.Run(() => w.EmptyText.Text));
        Assert.Equal(Visibility.Visible, Ui.Run(() => w.EmptyText.Visibility));
        // Elegir una ventana (el atajo de abrir) quita el filtro.
        var editor = AppMain.Mover.System.GetWindows().Single(x => x.ProcessName == "editor").Handle;
        Ui.Run(() => AppMain.Instance!.ShowMain(editor));
        Assert.Equal(string.Empty, Ui.Run(() => w.SearchBox.Text));
        Assert.Equal(editor, Ui.Run(() => ((WindowRow)w.WindowList.SelectedItem).Handle));
    }

    [Fact]
    public void Sin_ventanas_y_con_una_sola_pantalla()
    {
        var sim = Ui.Reset();
        foreach (var x in sim.GetWindows().Skip(1))
            sim.Close(x.Handle);
        sim.RemoveScreen("\\\\.\\DISPLAY2");
        var w = Open();
        Assert.Equal(Loc.Get("ScreensOne"), Ui.Run(() => w.ScreenCount.Text));
        Pick(w, "editor");
        Assert.Equal(Loc.Get("ErrOneScreen"), Ui.Run(() => w.HintText.Text));
        Assert.False(Ui.Run(() => w.NextButton.IsEnabled));
        sim.Close(sim.GetWindows()[0].Handle);
        Ui.Run(() => Ui.Click(w.RefreshButton));
        Assert.Equal(Loc.Get("NoWindows"), Ui.Run(() => w.EmptyText.Text));
        Assert.Equal(Loc.Get("PickWindowHint"), Ui.Run(() => w.OnScreenText.Text));
        // Sin pantallas, el mapa queda vacío.
        sim.RemoveScreen("\\\\.\\DISPLAY1");
        Ui.Run(() => w.Refresh());
        Assert.Empty(Ui.Run(() => w.MapCanvas.Children.Cast<UIElement>().ToList()));
    }

    [Fact]
    public void Los_botones_de_arriba()
    {
        Ui.Reset();
        var w = Open();
        Ui.Run(() => Ui.Click(w.IdentifyButton));   // en modo aislado no sale nada en pantalla
        Ui.Answer<GuideWindow>(g => g.Close());
        Ui.Run(() => Ui.Click(w.GuideButton));
        Ui.Answer<AboutWindow>(a => a.Close());
        Ui.Run(() => Ui.Click(w.AboutButton));
        Ui.Answer<SettingsWindow>(s => s.Close());
        Ui.Run(() => Ui.Click(w.SettingsButton));
        Assert.Equal(0, Ui.PendingAnswers);
        Assert.Null(Ui.LastError);
    }

    [Fact]
    public void Cerrar_en_modo_aislado_la_cierra_de_verdad()
    {
        Ui.Reset();
        var w = Open();
        Ui.Run(() => w.Close());
        Assert.Null(AppMain.MainView);
    }
}

[Collection("app")]
public class AppTests
{
    [Fact]
    public void Describe_cada_resultado()
    {
        Ui.Reset();
        var screens = AppMain.Mover.Screens();
        var win = new WindowItem(1, "Doc", "p", default, default, WindowShowState.Normal);
        Assert.Equal((true, Loc.Format("StatusMoved", "Doc", 2)), AppMain.Describe(new MoveResult(MoveOutcome.Moved, win, screens[0], screens[1])));
        Assert.Equal((true, Loc.Format("StatusAlreadyThere", "Doc", 1)), AppMain.Describe(new MoveResult(MoveOutcome.AlreadyThere, win, screens[0], screens[0])));
        Assert.Equal((false, Loc.Get("ErrNoWindow")), AppMain.Describe(new MoveResult(MoveOutcome.NoWindow)));
        Assert.Equal((false, Loc.Format("ErrNoSuchScreen", 4, 2)), AppMain.Describe(new MoveResult(MoveOutcome.NoSuchScreen, win, Requested: 4)));
        Assert.Equal((false, Loc.Get("ErrOneScreen")), AppMain.Describe(new MoveResult(MoveOutcome.OneScreen, win)));
        Assert.Equal((false, Loc.Format("ErrDenied", "Doc")), AppMain.Describe(new MoveResult(MoveOutcome.Denied, win)));
        Assert.Equal((false, Loc.Format("ErrFailed", "Doc")), AppMain.Describe(new MoveResult(MoveOutcome.Failed, win)));
        Assert.Equal(Loc.Format("ErrHotkeysBusy", string.Empty), AppMain.BusyText());
    }

    [Fact]
    public void Los_atajos_mueven_la_ventana_activa()
    {
        var sim = Ui.Reset();
        var editor = sim.GetWindows().Single(x => x.ProcessName == "editor").Handle;
        sim.Foreground = editor;
        Ui.Run(() => AppMain.Instance!.ShowMain());
        Ui.Run(() => AppMain.Instance!.OnHotkey(HotkeyAction.NextScreen));
        Assert.Equal(2, AppMain.Mover.ScreenOf(sim.GetWindow(editor)!)!.Number);
        Assert.Contains(Loc.Get("SimWindowNotes"), Ui.Run(() => AppMain.MainView!.StatusText.Text));
        Ui.Run(() => AppMain.Instance!.OnHotkey(HotkeyAction.PreviousScreen));
        Assert.Equal(1, AppMain.Mover.ScreenOf(sim.GetWindow(editor)!)!.Number);
        Ui.Run(() => AppMain.Instance!.OnHotkey(HotkeyAction.Screen2));
        Assert.Equal(2, AppMain.Mover.ScreenOf(sim.GetWindow(editor)!)!.Number);
        // Sin aviso en pantalla, igual.
        AppMain.Settings.ShowOverlay = false;
        Ui.Run(() => AppMain.Instance!.OnHotkey(HotkeyAction.Screen1));
        Assert.Equal(1, AppMain.Mover.ScreenOf(sim.GetWindow(editor)!)!.Number);
        // Una pantalla que no hay, y sin ventana activa: no se mueve nada (el aviso va al reloj).
        var moves = sim.Moves.Count;
        Ui.Run(() => AppMain.Instance!.OnHotkey(HotkeyAction.Screen7));
        sim.Foreground = 0;
        Ui.Run(() => AppMain.Instance!.OnHotkey(HotkeyAction.NextScreen));
        Assert.Equal(moves, sim.Moves.Count);
        // Abrir la aplicación con la ventana activa elegida.
        sim.Foreground = editor;
        Ui.Run(() => AppMain.MainView!.Close());
        Ui.Run(() => AppMain.Instance!.OnHotkey(HotkeyAction.OpenApp));
        Assert.Equal(editor, Ui.Run(() => ((WindowRow)AppMain.MainView!.WindowList.SelectedItem).Handle));
    }

    [Fact]
    public void Con_la_ventana_cerrada_el_atajo_mueve_igual()
    {
        var sim = Ui.Reset();
        var editor = sim.GetWindows().Single(x => x.ProcessName == "editor").Handle;
        sim.Foreground = editor;
        Ui.Run(() => AppMain.Instance!.OnHotkey(HotkeyAction.NextScreen));
        Assert.Equal(2, AppMain.Mover.ScreenOf(sim.GetWindow(editor)!)!.Number);
    }

    [Fact]
    public void La_guia_la_primera_vez_y_las_novedades_al_cambiar_de_version()
    {
        Ui.Reset(new MoverSettings { Language = "es" });
        Ui.Run(() => AppMain.Instance!.ShowMain());
        Ui.Answer<GuideWindow>(g => g.Close());
        Ui.Run(() => AppMain.Instance!.ShowFirstRunWindows());
        Assert.True(AppMain.Settings.GuideShown);
        Assert.Equal(WhatsNew.CurrentVersion(), AppMain.Settings.LastSeenVersion);

        AppMain.Settings.LastSeenVersion = "2000.1.1.0";
        Ui.Answer<WhatsNewWindow>(n => n.Close());
        Ui.Run(() => AppMain.Instance!.ShowFirstRunWindows());
        Assert.Equal(0, Ui.PendingAnswers);
        Assert.IsType<WhatsNewWindow>(Ui.Modals[^1]);

        // Ya visto todo: no sale nada; sin ventana principal, tampoco.
        var count = Ui.Modals.Count;
        Ui.Run(() => AppMain.Instance!.ShowFirstRunWindows());
        Ui.Run(() => AppMain.MainView!.Close());
        Ui.Run(() => AppMain.Instance!.ShowFirstRunWindows());
        Assert.Equal(count, Ui.Modals.Count);
    }

    [Fact]
    public void El_aviso_de_la_bandeja_sale_una_vez()
    {
        Ui.Reset();
        Assert.False(AppMain.Settings.TrayHintShown);
        Ui.Run(() => AppMain.Instance!.ShowTrayHintOnce());
        Assert.True(AppMain.Settings.TrayHintShown);
        Ui.Run(() => AppMain.Instance!.ShowTrayHintOnce());
        Assert.True(MoverSettings.Load().TrayHintShown);
    }

    [Fact]
    public void Cambiar_de_idioma_rehace_la_ventana_en_su_sitio()
    {
        Ui.Reset();
        Ui.Run(() => AppMain.Instance!.ShowMain());
        var old = Ui.Run(() => AppMain.MainView!);
        Ui.Run(() => { old.Width = 900; old.Left = -31000; });
        Ui.Run(() => Loc.Use("en"));
        var now = Ui.Run(() => AppMain.MainView!);
        Assert.NotSame(old, now);
        Assert.Equal(900, Ui.Run(() => now.Width));
        Assert.Equal(-31000, Ui.Run(() => now.Left));
        Assert.Equal("en", AppMain.Settings.Language);
        Assert.Equal(Loc.EnglishTable["AppTitle"], Ui.Run(() => now.Title));
        Assert.Equal("en", MoverSettings.Load().Language);
        // Con la ventana cerrada solo se guarda.
        Ui.Run(() => now.Close());
        Ui.Run(() => Loc.Use("es"));
        Assert.Null(AppMain.MainView);
        Assert.Equal("es", AppMain.Settings.Language);
    }

    [Fact]
    public void El_menu_del_reloj()
    {
        Ui.Reset();
        var menu = Ui.Run(() => AppMain.Instance!.BuildTrayMenu());
        var items = Ui.Run(() => menu.Items.OfType<MenuItem>().ToList());
        Assert.Equal(6, items.Count);
        Assert.Equal(Loc.Get("TrayOpen"), Ui.Run(() => items[0].Header));
        Ui.Run(() => items[0].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)));
        Assert.True(Ui.Run(() => AppMain.MainView!.IsVisible));
        Ui.Run(() => items[1].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)));
        Ui.Answer<SettingsWindow>(s => s.Close());
        Ui.Run(() => items[2].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)));
        Ui.Answer<GuideWindow>(s => s.Close());
        Ui.Run(() => items[3].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)));
        Ui.Answer<AboutWindow>(s => s.Close());
        Ui.Run(() => items[4].RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)));
        Assert.Equal(0, Ui.PendingAnswers);
        Assert.Single(Ui.Run(() => menu.Items.OfType<Separator>().ToList()));
    }

    [Fact]
    public void Los_avisos_de_error()
    {
        Ui.Reset();
        string? said = null;
        Ui.Answer(w => { said = Ui.AllText(w); return false; });
        Ui.Run(() => AppMain.Instance!.Alert("Título", "Algo pasó"));
        Assert.Equal("Algo pasó", said);
        // Un error que se escapa en la interfaz no la tumba: se apunta y se avisa.
        Ui.Answer(w => { said = Ui.AllText(w); return false; });
        Ui.Run(() => Ui.Dispatcher.BeginInvoke(new Action(() => throw new InvalidOperationException("prueba de error"))));
        Ui.Settle();
        Ui.Settle();
        Assert.Contains(AppLog.FilePath, said);
        Assert.Contains("prueba de error", File.ReadAllText(AppLog.FilePath));
    }

    [Fact]
    public void Confirmar_si_y_no()
    {
        Ui.Reset();
        Ui.AnswerOk();
        Assert.True(Ui.Run(() => PromptWindow.Confirm(null, "t", "¿Seguro?", danger: false)));
        Ui.Answer(w => { Ui.Click(Ui.Find<ButtonBase>(w, "CancelButton")); return true; });
        Assert.False(Ui.Run(() => PromptWindow.Confirm(null, "t", "¿Borrar?", danger: true)));
        Ui.Answer(w =>
        {
            w.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(w)!, 0, Key.Escape) { RoutedEvent = UIElement.KeyDownEvent });
            return true;
        });
        Assert.False(Ui.Run(() => PromptWindow.Confirm(null, "t", "¿Esc?", danger: false)));
    }

    [Fact]
    public void Arranque_y_ajustes_del_modo_aislado()
    {
        Ui.Reset();
        Assert.True(Sandbox.IsOn);
        Assert.False(Sandbox.RealWindows);
        Assert.Equal(Ui.SandboxFolder, Sandbox.Folder);
        Assert.False(StartupRegistration.IsOn);
        Assert.True(StartupRegistration.Set(true));
        StartupRegistration.Refresh();
        Assert.Equal([12, 34], Sandbox.ParseProcesses(" 12, x,34,, -5 ").Order());
        Assert.Empty(Sandbox.ParseProcesses(null));
        Assert.Null(AppMain.Hotkeys);
        AppMain.ApplyHotkeys();
        AppMain.SuspendHotkeys();
        Assert.Equal(Loc.SpanishTable["AppTitle"], new TExtension("AppTitle").ProvideValue(null!));
        Assert.Equal(string.Empty, new TExtension().Key);
    }

    [Fact]
    public void El_tema_claro_y_oscuro()
    {
        Ui.Reset();
        Ui.Run(ThemeManager.Apply);
        var dark = ThemeManager.IsDark;
        var bg = Ui.Run(() => ((System.Windows.Media.SolidColorBrush)System.Windows.Application.Current.Resources["PageBackground"]).Color.ToString());
        Assert.Equal(dark ? "#FF141318" : "#FFF8F9FA", bg);
    }
}
