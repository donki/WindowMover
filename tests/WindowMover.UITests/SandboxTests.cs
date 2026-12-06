using FlaUI.Core.AutomationElements;
using FlaUI.Core.Tools;

namespace SocWindowMover.UITests;

/// <summary>La tanda mínima (General §8.7) contra el escritorio simulado: no se toca ninguna ventana de verdad.</summary>
[Collection("escritorio")]
public class SandboxTests
{
    [Fact]
    public void Arranca_lista_las_ventanas_y_mueve_con_el_mapa()
    {
        using var app = WmApp.Launch();
        var list = app.ById(app.Main, "WindowList");
        var items = Retry.WhileEmpty(() => list.FindAllChildren(app.Cf.ByControlType(FlaUI.Core.Definitions.ControlType.ListItem)), WmApp.Timeout).Result;
        Assert.Equal(5, items.Length);
        app.Capture(app.Main, "lista");

        items[0].Patterns.SelectionItem.Pattern.Select();
        var onScreen = app.ById(app.Main, "OnScreenText");
        Retry.WhileFalse(() => onScreen.Name.Contains('1'), WmApp.Timeout, throwOnTimeout: true);
        Assert.False(app.ById(app.Main, "Screen1").IsEnabled);
        WmApp.Press(app.ById(app.Main, "MapScreen2"));
        Retry.WhileFalse(() => onScreen.Name.Contains('2'), WmApp.Timeout, throwOnTimeout: true, timeoutMessage: "no se mueve a la 2");
        Assert.False(string.IsNullOrEmpty(app.ById(app.Main, "StatusText").Name));
        WmApp.Press(app.ById(app.Main, "PreviousButton"));
        Retry.WhileFalse(() => onScreen.Name.Contains('1'), WmApp.Timeout, throwOnTimeout: true, timeoutMessage: "no vuelve a la 1");
        app.Capture(app.Main, "movida");

        // Una de administrador no se deja: aviso con la razón.
        items = list.FindAllChildren(app.Cf.ByControlType(FlaUI.Core.Definitions.ControlType.ListItem));
        items[^1].Patterns.SelectionItem.Pattern.Select();
        WmApp.PressNoWait(app.ById(app.Main, "Screen1"));
        var alert = app.WaitModal();
        app.Capture(alert, "aviso");
        WmApp.Press(app.ById(alert, "OkButton"));
        app.WaitNoModal();
    }

    [Fact]
    public void Buscar_ajustes_guia_y_acerca_de()
    {
        using var app = WmApp.Launch();
        var search = app.ById(app.Main, "SearchBox");
        search.Patterns.Value.Pattern.SetValue("zzz");
        var list = app.ById(app.Main, "WindowList");
        Retry.WhileTrue(() => list.FindAllChildren().Length > 0, WmApp.Timeout, throwOnTimeout: true);
        search.Patterns.Value.Pattern.SetValue(string.Empty);

        WmApp.PressNoWait(app.ById(app.Main, "SettingsButton"));
        var settings = app.WaitModal();
        Assert.NotNull(app.ById(settings, "HotkeyNextScreen"));
        app.Capture(settings, "ajustes");
        WmApp.Press(app.ById(settings, "CancelButton"));
        app.WaitNoModal();

        WmApp.PressNoWait(app.ById(app.Main, "GuideButton"));
        var guide = app.WaitModal();
        for (var i = 0; i < 3; i++)
            WmApp.Press(app.ById(guide, "GuideNextButton"));
        app.Capture(guide, "guia");
        WmApp.Press(app.ById(guide, "GuideNextButton"));
        app.WaitNoModal();

        WmApp.PressNoWait(app.ById(app.Main, "AboutButton"));
        var about = app.WaitModal();
        app.Capture(about, "acerca");
        WmApp.Press(app.ById(about, "CloseButton"));
        app.WaitNoModal();
    }

    [Fact]
    public void Cambiar_de_idioma_rehace_la_ventana()
    {
        using var app = WmApp.Launch();
        // Se mira el nombre de un botón: el título de la aplicación es el mismo en los dos idiomas.
        var spanish = app.ById(app.Main, "RefreshButton").Name;
        WmApp.PressNoWait(app.ById(app.Main, "AboutButton"));
        var about = app.WaitModal();
        WmApp.PressNoWait(app.ById(about, "EnglishButton"));
        Retry.WhileFalse(() => app.Settings().Contains("\"en\""), WmApp.Timeout, throwOnTimeout: true, timeoutMessage: "no guarda el inglés");
        var main = Retry.WhileNull(() =>
        {
            try { var m = app.CurrentMain(); return app.ById(m, "RefreshButton").Name != spanish ? m : null; }
            catch (Exception) { return null; }
        }, WmApp.Timeout, throwOnTimeout: true, timeoutMessage: "la ventana no se traduce").Result!;
        var aboutEn = app.WaitModal(main);
        app.Capture(aboutEn, "acerca-en");
        WmApp.Press(app.ById(aboutEn, "CloseButton"));
        app.WaitNoModal(main);
        app.Capture(main, "ingles");
    }

    [Fact]
    public void Tema_oscuro()
    {
        using var app = WmApp.Launch(env: new Dictionary<string, string> { ["SOC_SANDBOX_THEME"] = "dark" });
        Thread.Sleep(500);
        var png = app.Capture(app.Main, "oscuro");
        var c = WmApp.PixelAt(png, 30, 120);
        Assert.True(c.GetBrightness() < 0.25, $"El fondo no es oscuro: {c}");
        using var light = WmApp.Launch(env: new Dictionary<string, string> { ["SOC_SANDBOX_THEME"] = "light" });
        Thread.Sleep(500);
        var lightPng = light.Capture(light.Main, "claro");
        Assert.True(WmApp.PixelAt(lightPng, 30, 120).GetBrightness() > 0.75, "El fondo no es claro");
    }

    [Fact]
    public void La_guia_sale_sola_la_primera_vez()
    {
        using var app = WmApp.Launch("""{ "Language": "es" }""");
        var guide = app.WaitModal();
        Assert.NotNull(app.ById(guide, "GuideStateText"));
        WmApp.Press(app.ById(guide, "CloseButton"));
        app.WaitNoModal();
        Retry.WhileFalse(() => app.Settings().Contains("\"GuideShown\": true"), WmApp.Timeout, throwOnTimeout: true);
    }
}
