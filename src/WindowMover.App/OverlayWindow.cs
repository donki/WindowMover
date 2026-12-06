using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using SocWindowMover.Screens;

namespace SocWindowMover.App;

/// <summary>
/// El número de una pantalla, grande y en el centro de ella, un par de segundos: al identificar las
/// pantallas (uno en cada una) y al mover con un atajo (en la de destino). No se activa, no recibe
/// clics y no sale en la barra de tareas ni en Alt+Tab.
/// </summary>
public sealed class OverlayWindow : Window
{
    private static readonly List<OverlayWindow> Open = [];
    private readonly ScreenInfo _screen;
    private readonly Size _size = new(360, 230);

    private OverlayWindow(ScreenInfo screen, string line1, string line2, TimeSpan duration)
    {
        _screen = screen;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Focusable = false;
        IsHitTestVisible = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = -32000;
        Top = -32000;
        Width = _size.Width;
        Height = _size.Height;

        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(20, 10, 20, 14) };
        stack.Children.Add(new TextBlock
        {
            Text = screen.Number.ToString(System.Globalization.CultureInfo.InvariantCulture),
            FontSize = 110,
            FontWeight = FontWeights.SemiBold,
            Foreground = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, -14, 0, -6),
        });
        foreach (var (text, size) in new[] { (line1, 16.0), (line2, 13.0) })
        {
            if (string.IsNullOrWhiteSpace(text))
                continue;
            stack.Children.Add(new TextBlock
            {
                Text = text,
                FontSize = size,
                Foreground = Brushes.White,
                Opacity = size < 16 ? 0.85 : 1,
                TextTrimming = TextTrimming.CharacterEllipsis,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 2, 0, 0),
            });
        }
        Content = new Border
        {
            Background = (Brush)FindResource("Primary"),
            Opacity = 0.94,
            CornerRadius = new CornerRadius(22),
            Child = stack,
        };

        SourceInitialized += (_, _) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            var ex = GetWindowLong(hwnd, -20);
            SetWindowLong(hwnd, -20, ex | 0x08000000 /* NOACTIVATE */ | 0x20 /* TRANSPARENT */ | 0x80 /* TOOLWINDOW */);
        };
        ContentRendered += (_, _) => Place();
        var timer = new DispatcherTimer { Interval = duration };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            Close();
        };
        Loaded += (_, _) => timer.Start();
        Closed += (_, _) => Open.Remove(this);
    }

    /// <summary>En el centro de su pantalla, en píxeles físicos (dos veces: al cambiar de escala WPF se reajusta).</summary>
    private void Place()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        var scale = _screen.Dpi / 96.0;
        var w = (int)(_size.Width * scale);
        var h = (int)(_size.Height * scale);
        var (cx, cy) = _screen.Bounds.Center;
        for (var i = 0; i < 2; i++)
            SetWindowPos(hwnd, new IntPtr(-1) /* TOPMOST */, cx - w / 2, cy - h / 2, w, h, 0x0010 /* NOACTIVATE */);
    }

    /// <summary>Uno en cada pantalla con su número, su nombre y su resolución.</summary>
    public static void Identify(IReadOnlyList<ScreenInfo> screens)
    {
        CloseAll();
        foreach (var s in screens)
            Show(new OverlayWindow(s, MainWindow.ScreenName(s), MainWindow.ScreenDetails(s), TimeSpan.FromSeconds(2.5)));
    }

    /// <summary>En la pantalla a la que ha ido la ventana, con su título.</summary>
    public static void Moved(ScreenInfo screen, string title)
    {
        CloseAll();
        Show(new OverlayWindow(screen, title, MainWindow.ScreenName(screen), TimeSpan.FromSeconds(1.2)));
    }

    private static void Show(OverlayWindow w)
    {
        if (Services.Sandbox.IsOn && !Services.Sandbox.RealWindows)
            return;
        Open.Add(w);
        w.Show();
    }

    private static void CloseAll()
    {
        foreach (var w in Open.ToList())
            w.Close();
    }

    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hwnd, int index, int value);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
}
