using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SocWindowMover.App.Services;
using SocWindowMover.Hotkeys;
using SocWindowMover.Localization;
using SocWindowMover.Settings;

namespace SocWindowMover.App;

/// <summary>
/// Atajos y opciones. Cada atajo se elige pulsando la combinación en su casilla (mientras esta ventana
/// está abierta los atajos globales se sueltan, para que lleguen aquí). Al guardar se comprueba que no
/// haya dos iguales y se vuelven a coger; los que tenga otro programa se marcan y se avisa.
/// </summary>
public sealed class SettingsWindow : Window
{
    private readonly Dictionary<HotkeyAction, Hotkey?> _map;
    private readonly Dictionary<HotkeyAction, TextBox> _boxes = [];
    private readonly Dictionary<HotkeyAction, TextBlock> _states = [];
    private readonly CheckBox _proportional;
    private readonly CheckBox _overlay;
    private readonly CheckBox _startup;

    public SettingsWindow()
    {
        Title = Loc.Get("SettingsTitle");
        Width = 640;
        Height = 680;
        MinWidth = 520;
        MinHeight = 420;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = (Brush)FindResource("PageBackground");
        SourceInitialized += (_, _) => ThemeManager.ApplyToWindow(this);
        _map = App.Settings.ReadHotkeys();

        // Atajos
        var hotkeys = new StackPanel();
        hotkeys.Children.Add(new TextBlock { Text = Loc.Get("HotkeysTitle"), Style = (Style)FindResource("CardTitle") });
        hotkeys.Children.Add(new TextBlock { Text = Loc.Get("HotkeysHint"), Style = (Style)FindResource("HintText"), Margin = new Thickness(0, 6, 0, 10) });
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(190) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var row = 0;
        foreach (var action in Enum.GetValues<HotkeyAction>())
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var label = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 4, 10, 4) };
            label.Children.Add(new TextBlock { Text = Loc.Action(action), Style = (Style)FindResource("BodyText") });
            var state = new TextBlock { Style = (Style)FindResource("HintText"), Foreground = (Brush)FindResource("Warning"), Visibility = Visibility.Collapsed };
            label.Children.Add(state);
            _states[action] = state;
            Grid.SetRow(label, row);
            grid.Children.Add(label);

            var box = new TextBox
            {
                Style = (Style)FindResource("Field"),
                IsReadOnly = true,
                IsReadOnlyCaretVisible = false,
                Cursor = Cursors.Hand,
                Margin = new Thickness(0, 4, 4, 4),
            };
            AutomationProperties.SetAutomationId(box, "Hotkey" + action);
            AutomationProperties.SetName(box, Loc.Action(action));
            box.PreviewKeyDown += (_, e) => Capture(action, e);
            _boxes[action] = box;
            Grid.SetRow(box, row);
            Grid.SetColumn(box, 1);
            grid.Children.Add(box);

            var clear = new Button { Style = (Style)FindResource("GhostIconButton"), Content = "", ToolTip = Loc.Get("ClearHotkey") };
            AutomationProperties.SetAutomationId(clear, "Clear" + action);
            AutomationProperties.SetName(clear, Loc.Get("ClearHotkey"));
            clear.Click += (_, _) => Set(action, null);
            Grid.SetRow(clear, row);
            Grid.SetColumn(clear, 2);
            grid.Children.Add(clear);
            row++;
        }
        hotkeys.Children.Add(grid);
        var defaults = new Button { Style = (Style)FindResource("OutlineButton"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 0, 0) };
        defaults.Content = IconText("", Loc.Get("RestoreDefaults"));
        AutomationProperties.SetAutomationId(defaults, "RestoreDefaultsButton");
        AutomationProperties.SetName(defaults, Loc.Get("RestoreDefaults"));
        defaults.Click += (_, _) =>
        {
            foreach (var (action, hotkey) in Hotkey.Defaults)
                Set(action, hotkey);
        };
        hotkeys.Children.Add(defaults);

        // Opciones
        var options = new StackPanel();
        options.Children.Add(new TextBlock { Text = Loc.Get("OptionsTitle"), Style = (Style)FindResource("CardTitle") });
        _proportional = Check("OptProportional", App.Settings.Proportional);
        _overlay = Check("OptOverlay", App.Settings.ShowOverlay);
        _startup = Check("OptStartup", StartupRegistration.IsOn);
        options.Children.Add(_proportional);
        options.Children.Add(_overlay);
        options.Children.Add(_startup);

        var content = new StackPanel { Margin = new Thickness(0, 0, 10, 0) };
        content.Children.Add(new Border { Style = (Style)FindResource("Card"), Padding = new Thickness(20, 16, 20, 18), Margin = new Thickness(0, 0, 0, 12), Child = hotkeys });
        content.Children.Add(new Border { Style = (Style)FindResource("Card"), Padding = new Thickness(20, 16, 20, 18), Child = options });

        // Botones fijos abajo
        var cancel = new Button { Style = (Style)FindResource("GhostIconButton"), Content = "", ToolTip = Loc.Get("Cancel"), IsCancel = true };
        AutomationProperties.SetAutomationId(cancel, "CancelButton");
        AutomationProperties.SetName(cancel, Loc.Get("Cancel"));
        var save = new Button { Style = (Style)FindResource("IconButton"), Content = "", ToolTip = Loc.Get("Save"), IsDefault = false };
        AutomationProperties.SetAutomationId(save, "SaveButton");
        AutomationProperties.SetName(save, Loc.Get("Save"));
        save.Click += (_, _) => Save();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        buttons.Children.Add(cancel);
        buttons.Children.Add(save);

        var root = new DockPanel { Margin = new Thickness(16) };
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(buttons);
        root.Children.Add(new ScrollViewer { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = root;

        foreach (var action in _map.Keys.ToList())
            Set(action, _map[action]);
        ShowBusy(App.Hotkeys?.Busy ?? []);
    }

    private CheckBox Check(string key, bool value)
    {
        var box = new CheckBox { Style = (Style)FindResource("Check"), IsChecked = value, Content = new TextBlock { Text = Loc.Get(key), TextWrapping = TextWrapping.Wrap } };
        AutomationProperties.SetAutomationId(box, key);
        AutomationProperties.SetName(box, Loc.Get(key));
        return box;
    }

    private StackPanel IconText(string glyph, string text) => new()
    {
        Orientation = Orientation.Horizontal,
        Children =
        {
            new TextBlock { Text = glyph, FontFamily = (FontFamily)FindResource("IconFont"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) },
            new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center },
        },
    };

    private void Set(HotkeyAction action, Hotkey? hotkey)
    {
        _map[action] = hotkey;
        _boxes[action].Text = Loc.Hotkey(hotkey);
        _states[action].Visibility = Visibility.Collapsed;
    }

    /// <summary>La combinación pulsada en la casilla: Retroceso o Supr solos la dejan sin atajo; Tab y Esc siguen siendo de la ventana.</summary>
    private void Capture(HotkeyAction action, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var mods = ReadModifiers();

        if (mods == KeyModifiers.None && key is Key.Tab or Key.Escape)
            return;
        e.Handled = true;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
            return;
        if (mods == KeyModifiers.None && key is Key.Back or Key.Delete)
        {
            Set(action, null);
            return;
        }
        var hotkey = new Hotkey(mods, KeyInterop.VirtualKeyFromKey(key));
        if (!hotkey.IsValid)
        {
            _states[action].Text = Loc.Get("ErrHotkeyInvalid");
            _states[action].Visibility = Visibility.Visible;
            return;
        }
        Set(action, hotkey);
    }

    /// <summary>Las teclas de control pulsadas ahora (el banco de pruebas pone las suyas).</summary>
    internal static Func<KeyModifiers> ReadModifiers { get; set; } = () =>
    {
        var mods = KeyModifiers.None;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) mods |= KeyModifiers.Ctrl;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) mods |= KeyModifiers.Alt;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) mods |= KeyModifiers.Shift;
        if (Keyboard.IsKeyDown(Key.LWin) || Keyboard.IsKeyDown(Key.RWin)) mods |= KeyModifiers.Win;
        return mods;
    };

    private void ShowBusy(IEnumerable<HotkeyAction> busy)
    {
        foreach (var action in busy)
        {
            _states[action].Text = Loc.Get("HotkeyBusy");
            _states[action].Visibility = Visibility.Visible;
        }
    }

    private void Save()
    {
        var duplicates = HotkeyMap.Duplicates(_map);
        if (duplicates.Count > 0)
        {
            var second = duplicates[0];
            var first = _map.First(p => p.Value == _map[second] && p.Key != second).Key;
            PromptWindow.Alert(this, Loc.Get("ErrorTitle"), Loc.Format("ErrHotkeyDuplicate", Loc.Action(first), Loc.Action(second)));
            return;
        }

        var s = App.Settings;
        s.WriteHotkeys(_map);
        s.Proportional = _proportional.IsChecked == true;
        s.ShowOverlay = _overlay.IsChecked == true;
        if (!s.Save())
        {
            PromptWindow.Alert(this, Loc.Get("ErrorTitle"), Loc.Format("ErrSaveSettings", MoverSettings.FilePath));
            return;
        }
        if ((_startup.IsChecked == true) != StartupRegistration.IsOn && !StartupRegistration.Set(_startup.IsChecked == true))
            PromptWindow.Alert(this, Loc.Get("ErrorTitle"), Loc.Get("ErrStartup"));

        // Se cogen ya para saber si alguno lo tiene otro programa; al cerrar se vuelven a coger igual.
        App.ApplyHotkeys();
        var busy = App.Hotkeys?.Busy.ToList() ?? [];
        App.SuspendHotkeys();
        if (busy.Count > 0)
        {
            ShowBusy(busy);
            PromptWindow.Alert(this, Loc.Get("ErrorTitle"),
                Loc.Format("ErrHotkeysBusy", string.Join(", ", busy.Select(a => Loc.Hotkey(_map[a])))));
            return;
        }
        DialogResult = true;
    }
}
