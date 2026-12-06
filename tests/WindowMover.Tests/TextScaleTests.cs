using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using SocWindowMover.App;
using SocWindowMover.App.Services;
using AppMain = SocWindowMover.App.App;

namespace SocWindowMover.Tests;

/// <summary>Letra grande de Windows (General 6.5): WPF no la sigue sola y la aplicación amplía cada ventana.</summary>
[Collection("app")]
public sealed class TextScaleTests : IDisposable
{
    private static readonly Rect Screen = new(0, 0, 1920, 1040);

    public TextScaleTests() => Ui.Reset();

    public void Dispose() => Ui.Run(() => TextScale.Use(1));

    [Fact]
    public void El_factor_sale_del_porcentaje_de_Windows()
    {
        Assert.Equal(1, TextScale.FromPercent(null));
        Assert.Equal(1, TextScale.FromPercent(100));
        Assert.Equal(1, TextScale.FromPercent("150"));
        Assert.Equal(1.5, TextScale.FromPercent(150));
        Assert.Equal(2.25, TextScale.FromPercent(300));
        Assert.InRange(TextScale.Read(), 1, 2.25);
    }

    [Fact]
    public void La_ventana_y_su_contenido_crecen_lo_mismo_sin_salirse_de_la_pantalla()
    {
        Ui.Run(() =>
        {
            var w = new Window { Width = 400, Height = 300, MinWidth = 200, MinHeight = 100, Content = new Grid(), WindowStartupLocation = WindowStartupLocation.CenterScreen };
            TextScale.Apply(w, 1.5, Screen);
            Assert.Equal(1.5, Assert.IsType<ScaleTransform>(((Grid)w.Content).LayoutTransform).ScaleX);
            Assert.Equal((600, 450, 300, 150), (w.Width, w.Height, w.MinWidth, w.MinHeight));
            Assert.Equal((660, 295), (w.Left, w.Top));
            TextScale.Apply(w, 1.5, Screen);   // una sola vez
            Assert.Equal(600, w.Width);

            // La principal (1040×660) al 150 %.
            var big = new Window { Width = 1040, Height = 660, Content = new Grid(), Left = 50, Top = 50 };
            TextScale.Apply(big, 1.5, Screen);
            Assert.Equal((1560, 990), (big.Width, big.Height));

            var owner = new Window { Left = 100, Top = 100, Width = 800, Height = 600 };
            new WindowInteropHelper(owner).EnsureHandle();
            var prompt = new Window { Owner = owner, Width = 300, SizeToContent = SizeToContent.Height, Content = new Grid(), WindowStartupLocation = WindowStartupLocation.CenterOwner };
            TextScale.Apply(prompt, 2, Screen);
            Assert.Equal(600, prompt.Width);
            Assert.True(double.IsNaN(prompt.Height));

            var maximized = new Window { Width = 400, Height = 300, Content = new Grid(), WindowState = WindowState.Maximized };
            TextScale.Apply(maximized, 1.5, Screen);
            Assert.Equal(600, maximized.Width);

            var empty = new Window { Width = 400 };
            TextScale.Apply(empty, 1.5, Screen);
            Assert.Equal(400, empty.Width);
            owner.Close();
        });
    }

    [Fact]
    public void Al_cargarse_una_ventana_se_amplia_solo_con_letra_grande()
    {
        Ui.Run(() =>
        {
            var w = new Window { Width = 400, Height = 300, Content = new Grid() };
            TextScale.Use(1);
            TextScale.OnLoaded(w, null);
            Assert.Equal(400, w.Width);
            TextScale.Use(1.25);
            TextScale.OnLoaded(new Grid(), null);
            TextScale.OnLoaded(w, null);
            Assert.Equal(500, Math.Round(w.Width));
            Assert.Equal(1.25, ((ScaleTransform)Application.Current.Resources["TextScaleTransform"]).ScaleX);
        });
    }

    [Fact]
    public void El_menu_del_reloj_toma_la_ampliacion()
    {
        Ui.Run(() =>
        {
            Size Measure()
            {
                var menu = AppMain.Instance!.BuildTrayMenu();
                menu.ApplyTemplate();
                menu.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                return menu.DesiredSize;
            }
            TextScale.Use(1);
            var normal = Measure();
            TextScale.Use(1.5);
            var large = Measure();
            Assert.InRange(large.Width / normal.Width, 1.45, 1.55);
            Assert.InRange(large.Height / normal.Height, 1.45, 1.55);
        });
    }

    [Fact]
    public void La_principal_al_150_no_corta_nada()
    {
        Ui.Run(() =>
        {
            AppMain.Instance!.ShowMain();
            var w = AppMain.MainView!;
            TextScale.Apply(w, 1.5, Screen);
            w.UpdateLayout();
            // Lo de abajo (botones de mover) entra entero en la tarjeta de pantallas.
            var bar = w.MoveBar;
            var bottom = bar.TranslatePoint(new Point(0, bar.ActualHeight), (UIElement)w.Content).Y;
            Assert.True(bottom <= ((FrameworkElement)w.Content).ActualHeight, $"la barra de mover se sale: {bottom}");
            Assert.True(w.MapHost.ActualHeight > 60, $"el mapa se queda sin sitio: {w.MapHost.ActualHeight}");
        });
    }
}
