using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using SocWindowMover.App.Services;
using SocWindowMover.Engine;
using SocWindowMover.Hotkeys;
using SocWindowMover.Localization;
using SocWindowMover.Settings;
using SocWindowMover.Windows;

namespace SocWindowMover.App;

/// <summary>
/// Arranque: gestor de excepciones → modo aislado → ajustes → instancia única → icono junto al reloj
/// y atajos → ventana (salvo con <c>--tray</c>, al arrancar con Windows), con la guía la primera vez y
/// las novedades al cambiar de versión.
/// </summary>
public partial class App : Application
{
    private bool _showingError;
    private TrayIcon? _tray;

    public static App? Instance { get; private set; }
    public static MoverSettings Settings { get; internal set; } = new();
    public static MainWindow? MainView { get; internal set; }
    public static WindowMoverService Mover { get; internal set; } =
        new(new SimulatedWindowSystem(), () => Settings.Proportional);
    public static GlobalHotkeys? Hotkeys { get; private set; }

    /// <summary>Se está saliendo de verdad (desde el menú del reloj): cerrar la ventana ya no la esconde.</summary>
    public static bool Exiting { get; private set; }

    /// <summary>Se está rehaciendo la ventana principal (cambio de idioma): cerrarla no es salir.</summary>
    public static bool Rebuilding { get; private set; }

    /// <summary>
    /// El banco de pruebas crea la <see cref="App"/> para tener sus estilos sin arrancarla: WPF llama a
    /// <see cref="OnStartup"/> en cuanto corre el Dispatcher aunque nadie llame a <c>Run()</c>.
    /// </summary>
    public static bool SkipStartup { get; set; }

    /// <summary>Lo que se hace a cada ventana principal antes de enseñarla (el banco la saca de la pantalla).</summary>
    internal static Action<Window>? BeforeShow { get; set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (SkipStartup)
            return;
        Start(e.Args);
    }

    internal void Start(string[] args)
    {
        Instance = this;
        GuardAgainstCrashes();
        Sandbox.Apply();
        Settings = MoverSettings.Load();
        if (Settings.Language is { } lang)
            Loc.Use(lang);
        ThemeManager.Apply();
        TextScale.Register();

        if (Sandbox.IsOn && !Sandbox.RealWindows)
        {
            Mover = new WindowMoverService(SimulatedWindowSystem.CreateDefault(Loc.Get), () => Settings.Proportional);
        }
        else
        {
            if (!Sandbox.IsOn && !SingleInstance.Claim())
            {
                Shutdown();
                return;
            }
            IWindowSystem system = new Win32WindowSystem();
            if (Sandbox.RealWindows)
                system = new RestrictedWindowSystem(system, h => Sandbox.AllowedProcesses.Contains(Win32WindowSystem.ProcessIdOf(h)));
            Mover = new WindowMoverService(system, () => Settings.Proportional);
            _tray = new TrayIcon(BuildTrayMenu, () => ShowMain());
            Hotkeys = new GlobalHotkeys();
            Hotkeys.Pressed += OnHotkey;
            ApplyHotkeys();
            StartupRegistration.Refresh();
        }
        Loc.LanguageChanged += OnLanguageChanged;

        var toTray = args.Contains("--tray") && !Sandbox.IsOn;
        if (toTray)
        {
            if (Hotkeys?.Busy.Count > 0)
                _tray?.Notify(Loc.Get("ErrorTitle"), BusyText(), warning: true);
            return;
        }
        ShowMain();
        MainView!.Dispatcher.BeginInvoke(ShowFirstRunWindows, DispatcherPriority.ApplicationIdle);
    }

    /// <summary>La guía sale sola la primera vez; las novedades al cambiar de versión (§6.7, §6.10); y si algún atajo está cogido, se dice.</summary>
    internal void ShowFirstRunWindows()
    {
        var current = WhatsNew.CurrentVersion();
        var (guide, news) = WhatsNew.OnStartup(Settings, current);
        Settings.GuideShown = true;
        Settings.LastSeenVersion = current;
        Settings.Save();
        if (MainView is null)
            return;
        if (guide)
            Dialogs.ShowModal(new GuideWindow { Owner = MainView });
        else if (news)
            Dialogs.ShowModal(new WhatsNewWindow { Owner = MainView });
        if (Hotkeys?.Busy.Count > 0)
            PromptWindow.Alert(MainView, Loc.Get("ErrorTitle"), BusyText());
    }

    public void ShowMain(nint select = 0)
    {
        if (MainView is null)
        {
            MainView = new MainWindow();
            MainView.Closed += (_, _) =>
            {
                if (Rebuilding)
                    return;
                MainView = null;
                // En modo aislado no hay icono junto al reloj: cerrar la ventana es salir.
                if (Sandbox.IsOn && !Sandbox.RealWindows && !SkipStartup)
                    Shutdown();
            };
            BeforeShow?.Invoke(MainView);
        }
        MainView.Show();
        if (MainView.WindowState == WindowState.Minimized)
            MainView.WindowState = WindowState.Normal;
        if (select != 0)
            MainView.Select(select);
        else
            MainView.Refresh();
        if (!Sandbox.IsOn)
            MainView.Activate();
    }

    /// <summary>La primera vez que se cierra la ventana, el globo del reloj dice que la aplicación sigue ahí.</summary>
    internal void ShowTrayHintOnce()
    {
        if (Settings.TrayHintShown)
            return;
        Settings.TrayHintShown = true;
        Settings.Save();
        _tray?.Notify(Loc.Get("TrayHintTitle"), Loc.Get("TrayHintText"));
    }

    /// <summary>Los textos del XAML se fijan al construir: la ventana se cierra y se abre ya traducida, en el mismo sitio.</summary>
    internal void OnLanguageChanged()
    {
        Settings.Language = Loc.Language;
        Settings.Save();
        _tray?.SetTip(Loc.Get("TrayTip"));
        if (MainView is not { IsVisible: true } old)
            return;
        var bounds = new Rect(old.Left, old.Top, old.Width, old.Height);
        var state = old.WindowState;
        Rebuilding = true;
        try
        {
            old.Close();
            MainView = null;
            ShowMain();
            MainView!.Left = bounds.Left;
            MainView.Top = bounds.Top;
            MainView.Width = bounds.Width;
            MainView.Height = bounds.Height;
            MainView.WindowState = state;
        }
        finally
        {
            Rebuilding = false;
        }
    }

    // ------------------------------------------------------------------ atajos

    /// <summary>Coge los atajos de los ajustes (los que tenga otro programa quedan en <see cref="GlobalHotkeys.Busy"/>).</summary>
    public static void ApplyHotkeys()
    {
        Hotkeys?.Apply(Settings.ReadHotkeys());
        Instance?._tray?.SetTip(Loc.Get("TrayTip"));
        MainView?.SetStatus(HotkeyStatus());
    }

    /// <summary>Suelta los atajos (mientras se eligen en los ajustes, para que lleguen a la casilla).</summary>
    public static void SuspendHotkeys() => Hotkeys?.Apply(new Dictionary<HotkeyAction, Hotkey?>());

    public static string HotkeyStatus()
    {
        if (Hotkeys is null || Hotkeys.ActiveCount == 0)
            return Sandbox.IsOn ? string.Empty : Loc.Get("StatusHotkeysOff");
        var next = Settings.ReadHotkeys()[HotkeyAction.NextScreen];
        return next is null || Hotkeys.Busy.Contains(HotkeyAction.NextScreen) ? string.Empty : Loc.Format("StatusReady", Loc.Hotkey(next));
    }

    public static string BusyText() =>
        Loc.Format("ErrHotkeysBusy", string.Join(", ", (Hotkeys?.Busy ?? []).Select(a => Loc.Hotkey(Settings.ReadHotkeys()[a]))));

    internal void OnHotkey(HotkeyAction action)
    {
        var target = Mover.System.GetForegroundWindow();
        if (action == HotkeyAction.OpenApp)
        {
            ShowMain(target);
            return;
        }
        // Con esta aplicación delante (no sale en la lista), el atajo mueve la ventana elegida en ella.
        if (target == 0 && MainView is { IsActive: true })
            target = MainView.WindowList.SelectedItem is WindowRow row ? row.Handle : 0;
        if (target == 0)
        {
            _tray?.Notify(Loc.Get("HotkeyFailedTitle"), Loc.Get("ErrNoActiveWindow"), warning: true);
            return;
        }
        var result = action switch
        {
            HotkeyAction.NextScreen => Mover.MoveBy(target, +1),
            HotkeyAction.PreviousScreen => Mover.MoveBy(target, -1),
            _ when Hotkey.IsActionScreen(action, out var n) => Mover.MoveTo(target, n),
            _ => new MoveResult(MoveOutcome.NoWindow),
        };
        var (ok, text) = Describe(result);
        if (ok)
        {
            if (Settings.ShowOverlay && result.To is { } to)
                OverlayWindow.Moved(to, result.Window?.Title ?? string.Empty);
            if (MainView is { IsVisible: true } main)
            {
                main.Refresh();
                main.SetStatus(text);
            }
        }
        else
        {
            _tray?.Notify(Loc.Get("HotkeyFailedTitle"), text, warning: true);
        }
    }

    /// <summary>Qué decir de un movimiento: si fue bien y el texto (con la razón y qué hacer si no).</summary>
    public static (bool Ok, string Text) Describe(MoveResult r)
    {
        var title = r.Window?.Title ?? string.Empty;
        return r.Outcome switch
        {
            MoveOutcome.Moved => (true, Loc.Format("StatusMoved", title, r.To?.Number)),
            MoveOutcome.AlreadyThere => (true, Loc.Format("StatusAlreadyThere", title, r.To?.Number)),
            MoveOutcome.NoWindow => (false, Loc.Get("ErrNoWindow")),
            MoveOutcome.NoSuchScreen => (false, Loc.Format("ErrNoSuchScreen", r.Requested, Mover.Screens().Count)),
            MoveOutcome.OneScreen => (false, Loc.Get("ErrOneScreen")),
            MoveOutcome.Denied => (false, Loc.Format("ErrDenied", title)),
            _ => (false, Loc.Format("ErrFailed", title)),
        };
    }

    // ------------------------------------------------------------------ ventanas y menú del reloj

    public void ShowSettings(Window? owner)
    {
        SuspendHotkeys();
        try
        {
            Dialogs.ShowModal(new SettingsWindow { Owner = owner is { IsVisible: true } ? owner : null });
        }
        finally
        {
            ApplyHotkeys();
        }
    }

    internal ContextMenu BuildTrayMenu()
    {
        var menu = new ContextMenu { Style = (Style)FindResource("TrayMenu") };
        menu.Items.Add(TrayIcon.Item(Loc.Get("TrayOpen"), "", () => ShowMain(), id: "TrayOpen"));
        menu.Items.Add(TrayIcon.Item(Loc.Get("ActionIdentify"), "", () => OverlayWindow.Identify(Mover.Screens()), id: "TrayIdentify"));
        menu.Items.Add(TrayIcon.Item(Loc.Get("ActionSettings"), "", () => ShowSettings(MainView)));
        menu.Items.Add(TrayIcon.Item(Loc.Get("ActionGuide"), "", () => { ShowMain(); Dialogs.ShowModal(new GuideWindow { Owner = MainView }); }));
        menu.Items.Add(TrayIcon.Item(Loc.Get("ActionAbout"), "", () => { ShowMain(); Dialogs.ShowModal(new AboutWindow { Owner = MainView }); }));
        menu.Items.Add(TrayIcon.Separator());
        menu.Items.Add(TrayIcon.Item(Loc.Get("TrayExit"), "", ExitApp, danger: true, id: "TrayExit"));
        return menu;
    }

    public void ExitApp()
    {
        Exiting = true;
        Hotkeys?.Dispose();
        Hotkeys = null;
        _tray?.Dispose();
        _tray = null;
        foreach (Window w in Windows.Cast<Window>().ToList())
            w.Close();
        Shutdown();
    }

    // ------------------------------------------------------------------ errores

    public void Alert(string title, string text)
    {
        if (_showingError)
            return;
        _showingError = true;
        try
        {
            PromptWindow.Alert(MainView is { IsVisible: true } w ? w : null, title, text);
        }
        catch (Exception ex)
        {
            AppLog.Write($"no se pudo enseñar el aviso: {ex}");
        }
        finally
        {
            _showingError = false;
        }
    }

    /// <summary>
    /// Gestor global de excepciones (General §6.12): un error inesperado se apunta con su traza y se
    /// avisa en el idioma del usuario, y la aplicación sigue abierta.
    /// </summary>
    private void GuardAgainstCrashes()
    {
        DispatcherUnhandledException += (_, ex) =>
        {
            AppLog.Write($"error no controlado: {ex.Exception}");
            ex.Handled = true;
            Alert(Loc.Get("UnexpectedErrorTitle"), Loc.Format("UnexpectedErrorText", AppLog.FilePath));
        };
        TaskScheduler.UnobservedTaskException += (_, ex) =>
        {
            AppLog.Write($"error no controlado en tarea: {ex.Exception}");
            ex.SetObserved();
        };
        AppDomain.CurrentDomain.UnhandledException += (_, ex) => AppLog.Write($"error fatal: {ex.ExceptionObject}");
    }
}
