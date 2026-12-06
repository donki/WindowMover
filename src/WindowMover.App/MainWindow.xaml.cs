using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using SocWindowMover.App.Services;
using SocWindowMover.Localization;
using SocWindowMover.Screens;
using SocWindowMover.Windows;

namespace SocWindowMover.App;

/// <summary>Una fila de la lista de ventanas.</summary>
public sealed record WindowRow(nint Handle, string Title, string Line, int Screen);

/// <summary>
/// La ventana principal: lista de ventanas, mapa de pantallas y en qué pantalla está la elegida.
/// </summary>
public partial class MainWindow : Window
{
    private IReadOnlyList<ScreenInfo> _screens = [];
    private IReadOnlyList<WindowItem> _windows = [];
    private nint _selected;
    private bool _refreshing;

    public MainWindow()
    {
        InitializeComponent();
        LogoImage.Source = new BitmapImage(new Uri("pack://application:,,,/sOCWindowMover;component/Assets/logo.png"));
        SourceInitialized += (_, _) =>
        {
            ThemeManager.ApplyToWindow(this);
            if (PresentationSource.FromVisual(this) is HwndSource src)
                src.AddHook(WndProc);
        };
        Activated += (_, _) => Refresh();
        Closing += OnClosing;
        Refresh();
        StatusText.Text = App.HotkeyStatus();
    }

    /// <summary>Otra instancia pide que se enseñe esta (instancia única, General §8.3).</summary>
    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if ((uint)msg == SingleInstance.ShowMessage)
        {
            App.Instance?.ShowMain();
            SingleInstance.NotifyShown();
            handled = true;
        }
        return IntPtr.Zero;
    }

    /// <summary>Cerrar la ventana no cierra la aplicación: sigue junto al reloj con los atajos.</summary>
    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (App.Exiting || App.Rebuilding || (Sandbox.IsOn && !Sandbox.RealWindows))
            return;
        e.Cancel = true;
        Hide();
        App.Instance?.ShowTrayHintOnce();
    }

    // ------------------------------------------------------------------ textos de pantalla

    public static string ScreenName(ScreenInfo s) =>
        string.IsNullOrWhiteSpace(s.Name) ? Loc.Format("ScreenGeneric", s.Number) : s.Name;

    public static string ScreenDetails(ScreenInfo s)
    {
        var text = Loc.Format("ScreenDetails", s.Bounds.Width, s.Bounds.Height, s.ScalePercent);
        return s.IsPrimary ? text + " · " + Loc.Get("PrimaryTag") : text;
    }

    // ------------------------------------------------------------------ lista

    /// <summary>Vuelve a leer pantallas y ventanas, conservando la elegida si sigue abierta.</summary>
    public void Refresh()
    {
        if (_refreshing)
            return;
        _refreshing = true;
        try
        {
            _screens = App.Mover.Screens();
            _windows = App.Mover.System.GetWindows();
            ScreenCount.Text = _screens.Count == 1 ? Loc.Get("ScreensOne") : Loc.Format("ScreensCount", _screens.Count);

            var filter = SearchBox.Text.Trim();
            var rows = new List<WindowRow>();
            foreach (var w in _windows)
            {
                if (filter.Length > 0
                    && !w.Title.Contains(filter, StringComparison.CurrentCultureIgnoreCase)
                    && !w.ProcessName.Contains(filter, StringComparison.CurrentCultureIgnoreCase))
                    continue;
                var screen = App.Mover.ScreenOf(w, _screens)?.Number ?? 0;
                var line = w.State switch
                {
                    WindowShowState.Maximized => Loc.Format("WindowLineState", w.ProcessName, screen, Loc.Get("StateMaximized")),
                    WindowShowState.Minimized => Loc.Format("WindowLineState", w.ProcessName, screen, Loc.Get("StateMinimized")),
                    _ => Loc.Format("WindowLine", w.ProcessName, screen),
                };
                rows.Add(new WindowRow(w.Handle, w.Title, line, screen));
            }
            WindowList.ItemsSource = rows;
            WindowList.SelectedItem = rows.FirstOrDefault(r => r.Handle == _selected);
            if (WindowList.SelectedItem is null && _windows.All(w => w.Handle != _selected))
                _selected = 0;
            WindowCount.Text = rows.Count.ToString(CultureInfo.CurrentCulture);
            EmptyText.Text = _windows.Count == 0 ? Loc.Get("NoWindows") : rows.Count == 0 ? Loc.Format("NoMatches", filter) : string.Empty;
            EmptyText.Visibility = EmptyText.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            SearchPlaceholder.Visibility = SearchBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        finally
        {
            _refreshing = false;
        }
        ShowSelection();
    }

    /// <summary>Elige una ventana (al abrir con el atajo, la que estaba activa).</summary>
    public void Select(nint handle)
    {
        _selected = handle;
        if (handle != 0 && SearchBox.Text.Length > 0)
            SearchBox.Text = string.Empty;
        Refresh();
        if (WindowList.SelectedItem is { } item)
            WindowList.ScrollIntoView(item);
    }

    private void OnWindowSelected(object sender, SelectionChangedEventArgs e)
    {
        if (_refreshing)
            return;
        if (WindowList.SelectedItem is WindowRow row)
            _selected = row.Handle;
        ShowSelection();
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e) => Refresh();

    private WindowItem? SelectedWindow => _windows.FirstOrDefault(w => w.Handle == _selected);

    // ------------------------------------------------------------------ en qué pantalla está

    private void ShowSelection()
    {
        var window = SelectedWindow;
        var screen = window is null ? null : App.Mover.ScreenOf(window, _screens);
        if (window is null || screen is null)
        {
            SelectedTitle.Text = string.Empty;
            OnScreenText.Text = Loc.Get("PickWindowHint");
            DetailsText.Text = string.Empty;
            HintText.Text = string.Empty;
        }
        else
        {
            SelectedTitle.Text = window.Title;
            OnScreenText.Text = Loc.Format(window.State == WindowShowState.Minimized ? "WindowOnScreenMin" : "WindowOnScreen", screen.Number, ScreenName(screen));
            DetailsText.Text = ScreenDetails(screen);
            HintText.Text = _screens.Count > 1 ? Loc.Get("MoveHint") : Loc.Get("ErrOneScreen");
        }
        AutomationProperties.SetName(OnScreenText, OnScreenText.Text);

        var canMove = window is not null && _screens.Count > 1;
        PreviousButton.IsEnabled = canMove;
        NextButton.IsEnabled = canMove;
        NumberButtons.Children.Clear();
        foreach (var s in _screens)
        {
            var b = new Button
            {
                Style = (Style)FindResource("NumberButton"),
                Content = s.Number.ToString(CultureInfo.CurrentCulture),
                ToolTip = Loc.Format("MoveToScreen", s.Number),
                IsEnabled = canMove && s.Id != screen?.Id,
            };
            AutomationProperties.SetAutomationId(b, "Screen" + s.Number);
            AutomationProperties.SetName(b, Loc.Format("MoveToScreen", s.Number));
            var number = s.Number;
            b.Click += (_, _) => MoveTo(number);
            NumberButtons.Children.Add(b);
        }
        DrawMap(window, screen);
    }

    // ------------------------------------------------------------------ mapa

    private void OnMapSizeChanged(object sender, SizeChangedEventArgs e) => DrawMap(SelectedWindow, SelectedWindow is { } w ? App.Mover.ScreenOf(w, _screens) : null);

    /// <summary>Las pantallas a escala, como están colocadas en Configuración → Pantalla; la de la ventana, marcada.</summary>
    private void DrawMap(WindowItem? window, ScreenInfo? current)
    {
        MapCanvas.Children.Clear();
        if (_screens.Count == 0 || MapHost.ActualWidth < 20 || MapHost.ActualHeight < 20)
            return;
        var union = ScreenLayout.Union(_screens);
        const double gap = 6;
        var scale = Math.Min((MapHost.ActualWidth - 2 * gap) / union.Width, (MapHost.ActualHeight - 2 * gap) / union.Height);
        var offsetX = (MapHost.ActualWidth - union.Width * scale) / 2;
        var offsetY = (MapHost.ActualHeight - union.Height * scale) / 2;
        Rect ToMap(PixelRect r) => new(
            offsetX + (r.Left - union.Left) * scale,
            offsetY + (r.Top - union.Top) * scale,
            Math.Max(1, r.Width * scale),
            Math.Max(1, r.Height * scale));

        foreach (var s in _screens)
        {
            var box = ToMap(s.Bounds);
            box.Inflate(-gap / 2, -gap / 2);
            var here = current?.Id == s.Id;
            var number = s.Number;
            var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(6) };
            stack.Children.Add(new TextBlock
            {
                Text = s.Number.ToString(CultureInfo.CurrentCulture),
                FontSize = Math.Clamp(box.Height * 0.32, 18, 64),
                FontWeight = FontWeights.SemiBold,
                Foreground = (Brush)FindResource(here ? "PrimaryText" : "TextPrimary"),
                HorizontalAlignment = HorizontalAlignment.Center,
            });
            if (box.Height > 90)
            {
                stack.Children.Add(MapText(ScreenName(s), 12, "TextPrimary"));
                stack.Children.Add(MapText(ScreenDetails(s), 11, "TextSecondary"));
            }
            if (here && box.Height > 60)
                stack.Children.Add(MapText(Loc.Get("HereTag"), 12, "PrimaryText", bold: true));

            var tile = new Button
            {
                Style = (Style)FindResource("ScreenTile"),
                Width = box.Width,
                Height = box.Height,
                Content = stack,
                Background = (Brush)FindResource(here ? "SelectionSurface" : "PageBackground"),
                BorderBrush = (Brush)FindResource(here ? "Primary" : "Separator"),
                ToolTip = Loc.Format("MoveToScreen", s.Number),
                IsEnabled = window is not null && !here,
            };
            AutomationProperties.SetAutomationId(tile, "MapScreen" + s.Number);
            AutomationProperties.SetName(tile, Loc.Format("MoveToScreen", s.Number));
            tile.Click += (_, _) => MoveTo(number);
            Canvas.SetLeft(tile, box.Left);
            Canvas.SetTop(tile, box.Top);
            MapCanvas.Children.Add(tile);
        }

        // La ventana elegida, dibujada donde está (o donde volverá a salir si está minimizada).
        if (window is not null && current is not null)
        {
            var rect = window.State == WindowShowState.Maximized ? current.WorkArea : window.LocatingBounds;
            var box = ToMap(rect);
            var mark = new Border
            {
                Width = box.Width,
                Height = box.Height,
                BorderBrush = (Brush)FindResource("Primary"),
                BorderThickness = new Thickness(2),
                CornerRadius = new CornerRadius(4),
                Background = new SolidColorBrush(((SolidColorBrush)FindResource("Primary")).Color) { Opacity = 0.18 },
                IsHitTestVisible = false,
            };
            Canvas.SetLeft(mark, box.Left);
            Canvas.SetTop(mark, box.Top);
            MapCanvas.Children.Add(mark);
        }
    }

    private TextBlock MapText(string text, double size, string brush, bool bold = false) => new()
    {
        Text = text,
        FontSize = size,
        FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
        Foreground = (Brush)FindResource(brush),
        TextTrimming = TextTrimming.CharacterEllipsis,
        HorizontalAlignment = HorizontalAlignment.Center,
        Margin = new Thickness(0, 2, 0, 0),
    };

    // ------------------------------------------------------------------ mover

    private void MoveTo(int number) => Report(App.Mover.MoveTo(_selected, number));

    private void OnPreviousClick(object sender, RoutedEventArgs e) => Report(App.Mover.MoveBy(_selected, -1));

    private void OnNextClick(object sender, RoutedEventArgs e) => Report(App.Mover.MoveBy(_selected, +1));

    /// <summary>Lo que ha pasado: en la línea de estado si ha ido bien; si no, en un aviso con la razón y qué hacer (General §6.9).</summary>
    private void Report(MoveResult result)
    {
        Refresh();
        var (ok, text) = App.Describe(result);
        if (ok)
            StatusText.Text = text;
        else
            PromptWindow.Alert(this, Loc.Get("ErrorTitle"), text);
    }

    /// <summary>Lo que se ve en la línea de abajo (tras un atajo, por ejemplo).</summary>
    public void SetStatus(string text) => StatusText.Text = text;

    // ------------------------------------------------------------------ botones

    private void OnRefreshClick(object sender, RoutedEventArgs e) => Refresh();

    private void OnIdentifyClick(object sender, RoutedEventArgs e) => OverlayWindow.Identify(App.Mover.Screens());

    private void OnSettingsClick(object sender, RoutedEventArgs e) => App.Instance?.ShowSettings(this);

    private void OnGuideClick(object sender, RoutedEventArgs e) => Dialogs.ShowModal(new GuideWindow { Owner = this });

    private void OnAboutClick(object sender, RoutedEventArgs e) => Dialogs.ShowModal(new AboutWindow { Owner = this });
}
