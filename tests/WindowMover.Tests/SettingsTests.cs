using System.Text.RegularExpressions;
using SocWindowMover.Hotkeys;
using SocWindowMover.Localization;
using SocWindowMover.Settings;

namespace SocWindowMover.Tests;

public class HotkeyTests
{
    private const KeyModifiers Cas = KeyModifiers.Ctrl | KeyModifiers.Alt | KeyModifiers.Shift;

    [Fact]
    public void Los_de_fabrica()
    {
        Assert.Equal(12, Hotkey.Defaults.Count);
        Assert.Equal(new Hotkey(Cas, 0x27), Hotkey.Defaults[HotkeyAction.NextScreen]);
        Assert.Equal(new Hotkey(Cas, 0x25), Hotkey.Defaults[HotkeyAction.PreviousScreen]);
        Assert.Equal(new Hotkey(Cas, 'M'), Hotkey.Defaults[HotkeyAction.OpenApp]);
        Assert.Equal(new Hotkey(Cas, '9'), Hotkey.Defaults[HotkeyAction.Screen9]);
        Assert.All(Hotkey.Defaults.Values, h => Assert.True(h.IsValid));
        Assert.Empty(HotkeyMap.Duplicates(Hotkey.Defaults.ToDictionary(p => p.Key, p => (Hotkey?)p.Value)));
    }

    [Fact]
    public void Acciones_de_pantalla()
    {
        Assert.True(Hotkey.IsActionScreen(HotkeyAction.Screen3, out var n));
        Assert.Equal(3, n);
        Assert.False(Hotkey.IsActionScreen(HotkeyAction.OpenApp, out n));
        Assert.Equal(0, n);
        Assert.Equal(HotkeyAction.Screen1, Hotkey.ScreenAction(1));
        Assert.Equal(HotkeyAction.Screen9, Hotkey.ScreenAction(9));
    }

    [Theory]
    [InlineData("Ctrl+Alt+Shift+Right", "Ctrl+Alt+Shift+Right")]
    [InlineData("control + mayús + f5", "Ctrl+Shift+F5")]
    [InlineData("Win+Mayus+NumPad3", "Shift+Win+NumPad3")]
    [InlineData("windows+Alt+Space", "Alt+Win+Space")]
    [InlineData("Alt+F24", "Alt+F24")]
    [InlineData("Ctrl+Period", "Ctrl+Period")]
    public void Lee_y_escribe(string text, string expected)
    {
        Assert.True(Hotkey.TryParse(text, out var h));
        Assert.Equal(expected, h.ToString());
        Assert.True(Hotkey.TryParse(h.ToString(), out var again));
        Assert.Equal(h, again);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("Ctrl+")]
    [InlineData("Ctrl+Alt")]
    [InlineData("Ctrl+A+B")]
    [InlineData("Ctrl+Escape")]
    [InlineData("Shift+A")]
    [InlineData("A")]
    public void No_lee_lo_que_no_vale(string? text) => Assert.False(Hotkey.TryParse(text, out _));

    [Fact]
    public void Una_tecla_sin_nombre_se_escribe_en_hexadecimal()
    {
        var h = new Hotkey(KeyModifiers.Ctrl, 0xFF);
        Assert.False(h.IsValid);
        Assert.Equal("Ctrl+0xFF", h.ToString());
        Assert.Contains(0x27, Hotkey.KeyNames.Keys);
    }

    [Fact]
    public void El_mapa_guarda_solo_lo_cambiado()
    {
        var map = HotkeyMap.Read(null);
        Assert.Equal(Hotkey.Defaults[HotkeyAction.NextScreen], map[HotkeyAction.NextScreen]);
        Assert.Empty(HotkeyMap.Write(map));

        map[HotkeyAction.NextScreen] = new Hotkey(KeyModifiers.Ctrl | KeyModifiers.Alt, 0x70);
        map[HotkeyAction.Screen9] = null;
        var stored = HotkeyMap.Write(map);
        Assert.Equal(2, stored.Count);
        Assert.Equal("Ctrl+Alt+F1", stored["NextScreen"]);
        Assert.Equal(string.Empty, stored["Screen9"]);

        var invalid = new List<HotkeyAction>();
        stored["OpenApp"] = "esto no";
        var back = HotkeyMap.Read(stored, invalid);
        Assert.Equal(map[HotkeyAction.NextScreen], back[HotkeyAction.NextScreen]);
        Assert.Null(back[HotkeyAction.Screen9]);
        Assert.Null(back[HotkeyAction.OpenApp]);
        Assert.Equal([HotkeyAction.OpenApp], invalid);
        Assert.Equal(Hotkey.Defaults[HotkeyAction.Screen1], back[HotkeyAction.Screen1]);
    }

    [Fact]
    public void Duplicados()
    {
        var map = HotkeyMap.Read(null);
        map[HotkeyAction.Screen2] = map[HotkeyAction.NextScreen];
        map[HotkeyAction.Screen5] = map[HotkeyAction.NextScreen];
        map[HotkeyAction.Screen3] = null;
        map.Remove(HotkeyAction.Screen4);
        Assert.Equal([HotkeyAction.Screen2, HotkeyAction.Screen5], HotkeyMap.Duplicates(map));
    }
}

public sealed class SettingsTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("wm-settings-").FullName;
    private readonly string _oldPath = MoverSettings.FilePath;
    private readonly string _oldLog = AppLog.Folder;

    public SettingsTests()
    {
        MoverSettings.FilePath = Path.Combine(_dir, "sub", "settings.json");
        AppLog.Folder = _dir;
    }

    public void Dispose()
    {
        MoverSettings.FilePath = _oldPath;
        AppLog.Folder = _oldLog;
        try { Directory.Delete(_dir, true); } catch { }
    }

    [Fact]
    public void Sin_fichero_los_de_fabrica()
    {
        var s = MoverSettings.Load();
        Assert.Null(s.Language);
        Assert.True(s.Proportional);
        Assert.True(s.ShowOverlay);
        Assert.False(s.GuideShown);
        Assert.Empty(s.Hotkeys);
    }

    [Fact]
    public void Guarda_y_lee()
    {
        var s = new MoverSettings { Language = "en", Proportional = false, ShowOverlay = false, GuideShown = true, LastSeenVersion = "1.2.3.4", TrayHintShown = true };
        var map = s.ReadHotkeys();
        map[HotkeyAction.OpenApp] = new Hotkey(KeyModifiers.Win | KeyModifiers.Alt, 'W');
        s.WriteHotkeys(map);
        Assert.True(s.Save());
        Assert.False(File.Exists(MoverSettings.FilePath + ".tmp"));
        var back = MoverSettings.Load();
        Assert.Equal("en", back.Language);
        Assert.False(back.Proportional);
        Assert.False(back.ShowOverlay);
        Assert.True(back.TrayHintShown);
        Assert.Equal("1.2.3.4", back.LastSeenVersion);
        Assert.Equal("Alt+Win+W", back.Hotkeys["OpenApp"]);
        Assert.Equal(map[HotkeyAction.OpenApp], back.ReadHotkeys()[HotkeyAction.OpenApp]);
    }

    [Fact]
    public void Un_fichero_roto_no_tumba_la_aplicacion()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(MoverSettings.FilePath)!);
        File.WriteAllText(MoverSettings.FilePath, "{ esto no es json");
        var s = MoverSettings.Load();
        Assert.True(s.Proportional);
        Assert.Contains("ajustes ilegibles", File.ReadAllText(AppLog.FilePath));
        File.WriteAllText(MoverSettings.FilePath, "null");
        Assert.NotNull(MoverSettings.Load());
    }

    [Fact]
    public void Si_no_se_puede_guardar_se_dice()
    {
        // La carpeta de los ajustes es un fichero: no se puede crear.
        File.WriteAllText(Path.Combine(_dir, "sub"), "x");
        Assert.False(new MoverSettings().Save());
        Assert.Contains("no se pudieron guardar", File.ReadAllText(AppLog.FilePath));
    }

    [Fact]
    public void El_registro_se_rota_al_pasar_de_un_mega()
    {
        Directory.CreateDirectory(AppLog.Folder);
        File.WriteAllText(AppLog.FilePath, new string('x', 1024 * 1024 + 10));
        AppLog.Write("nuevo");
        Assert.True(File.Exists(Path.Combine(_dir, "errors.old.log")));
        Assert.EndsWith("nuevo" + Environment.NewLine, File.ReadAllText(AppLog.FilePath));
        // Una carpeta imposible no lanza nada.
        AppLog.Folder = Path.Combine(_dir, "errors.log", "x");
        AppLog.Write("se pierde");
    }
}

public class WhatsNewTests
{
    private static MemoryStream Json(string text) => new(System.Text.Encoding.UTF8.GetBytes(text));

    [Fact]
    public void El_incrustado_empieza_por_la_version_actual_y_tiene_los_dos_idiomas()
    {
        var es = WhatsNew.Load("es");
        var en = WhatsNew.Load("en");
        Assert.NotEmpty(es);
        Assert.True(es.Count <= WhatsNew.MaxVersions);
        Assert.True(WhatsNew.SameVersion(es[0].Version, WhatsNew.CurrentVersion()), $"{es[0].Version} / {WhatsNew.CurrentVersion()}");
        Assert.Equal(es.Count, en.Count);
        for (var i = 0; i < es.Count; i++)
        {
            Assert.NotNull(es[i].Date);
            Assert.NotEmpty(es[i].Items);
            Assert.Equal(es[i].Items.Count, en[i].Items.Count);
        }
    }

    [Fact]
    public void Lee_con_respaldo_en_ingles_y_como_mucho_cinco()
    {
        var text = "[" + string.Join(",", Enumerable.Range(1, 7).Select(i => $$"""{ "version": "1.0.0.{{i}}", "date": "2026-01-0{{i}}", "en": ["a{{i}}", ""] }""")) + """,{ "version": "x", "date": "mal" }]""";
        var list = WhatsNew.Load("es", Json(text));
        Assert.Equal(5, list.Count);
        Assert.Equal(["a1"], list[0].Items);
        Assert.Equal(new DateTime(2026, 1, 1), list[0].Date);
        var bad = WhatsNew.Load("es", Json("""[{ "version": "1", "date": "mal" }]"""));
        Assert.Null(bad[0].Date);
        Assert.Empty(bad[0].Items);
        Assert.Empty(WhatsNew.Load("es", Json("no es json")));
    }

    [Fact]
    public void Versiones_iguales()
    {
        Assert.True(WhatsNew.SameVersion("2026.10.12.0", "2026.10.12.00"));
        Assert.False(WhatsNew.SameVersion("2026.10.12.0", "2026.10.12.1"));
        Assert.True(WhatsNew.SameVersion("beta", "beta"));
        Assert.False(WhatsNew.SameVersion(null, "1.0"));
        Assert.False(WhatsNew.SameVersion("1.0", null));
    }

    [Fact]
    public void Que_sale_al_arrancar()
    {
        Assert.Equal((true, false), WhatsNew.OnStartup(new MoverSettings(), "1.0.0.0"));
        Assert.Equal((false, false), WhatsNew.OnStartup(new MoverSettings { GuideShown = true }, "1.0.0.0"));
        Assert.Equal((false, false), WhatsNew.OnStartup(new MoverSettings { GuideShown = true, LastSeenVersion = "1.0.0.0" }, "1.0.0.0"));
        Assert.Equal((false, true), WhatsNew.OnStartup(new MoverSettings { GuideShown = true, LastSeenVersion = "0.9.0.0" }, "1.0.0.0"));
        Assert.Matches(@"^\d+\.\d+\.\d+\.\d+$", WhatsNew.CurrentVersion());
    }
}

[Collection("app")]
public class LocTests
{
    [Fact]
    public void Las_mismas_claves_en_los_dos_idiomas_y_sin_huecos()
    {
        Assert.Equal(Loc.EnglishTable.Keys.Order(), Loc.SpanishTable.Keys.Order());
        foreach (var (key, en) in Loc.EnglishTable)
        {
            var es = Loc.SpanishTable[key];
            Assert.False(string.IsNullOrWhiteSpace(en), key);
            Assert.False(string.IsNullOrWhiteSpace(es), key);
            // Los mismos huecos {0}, {1}… en los dos.
            Assert.Equal(Holes(en), Holes(es));
        }
    }

    private static string Holes(string text) => string.Join(",", Regex.Matches(text, @"\{(\d+)").Select(m => m.Groups[1].Value).Distinct().Order());

    [Fact]
    public void Cambia_de_idioma_y_avisa()
    {
        var before = Loc.Language;
        var changes = 0;
        void Count() => changes++;
        Loc.LanguageChanged += Count;
        try
        {
            Loc.Use("en");
            Loc.Use("es");
            Loc.Use("es");
            Assert.Equal("es", Loc.Language);
            Assert.Equal(Loc.SpanishTable["AppTitle"], Loc.Get("AppTitle"));
            Loc.Use("fr");   // otro idioma: inglés
            Assert.Equal("en", Loc.Language);
            Assert.True(changes >= 2);
            Assert.Equal(string.Empty, Loc.Get("NoExisteEstaClave"));
        }
        finally
        {
            Loc.LanguageChanged -= Count;
            Loc.Use(before);
        }
    }

    [Fact]
    public void Un_formato_roto_devuelve_el_texto()
    {
        Assert.Equal(string.Empty, Loc.Format("NoExiste", 1));
        Assert.Equal(Loc.Get("StatusMoved"), Loc.Format("StatusMoved"));
    }

    [Fact]
    public void Atajos_y_acciones_en_su_idioma()
    {
        var before = Loc.Language;
        try
        {
            Loc.Use("es");
            Assert.Equal(Loc.Get("HotkeyNone"), Loc.Hotkey(null));
            var text = Loc.Hotkey(Hotkey.Defaults[HotkeyAction.NextScreen]);
            Assert.Contains(Loc.Get("ModCtrl"), text);
            Assert.Contains(Loc.Get("ModShift"), text);
            Assert.EndsWith(Loc.Get("KeyRight"), text);
            Assert.Contains(Loc.Get("ModWin"), Loc.Hotkey(new Hotkey(KeyModifiers.Win | KeyModifiers.Alt, 0x63)));
            Assert.EndsWith("Q", Loc.Hotkey(new Hotkey(KeyModifiers.Alt, 'Q')));
            Assert.EndsWith("255", Loc.Hotkey(new Hotkey(KeyModifiers.Alt, 0xFF)));
            Assert.Contains("3", Loc.Action(HotkeyAction.Screen3));
            Assert.Equal(Loc.Get("HotkeyOpenApp"), Loc.Action(HotkeyAction.OpenApp));
            foreach (var action in Enum.GetValues<HotkeyAction>())
                Assert.False(string.IsNullOrWhiteSpace(Loc.Action(action)), action.ToString());
            foreach (var name in Hotkey.KeyNames.Values)
                Assert.False(string.IsNullOrWhiteSpace(Loc.Hotkey(new Hotkey(KeyModifiers.Ctrl, Hotkey.KeyNames.First(p => p.Value == name).Key))));
        }
        finally
        {
            Loc.Use(before);
        }
    }
}
