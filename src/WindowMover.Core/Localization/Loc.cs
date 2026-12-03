using System.Globalization;
using SocWindowMover.Hotkeys;

namespace SocWindowMover.Localization;

/// <summary>
/// Textos en español e inglés (constitución §7 y §8). Ningún texto visible va en el código ni en el
/// XAML: todo pasa por aquí. Si falta una clave en el idioma activo se usa el inglés, y nunca se
/// enseña la clave.
/// </summary>
public static class Loc
{
    public static string Language { get; private set; } =
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "es" ? "es" : "en";

    public static event Action? LanguageChanged;

    public static void Use(string language)
    {
        var lang = language == "es" ? "es" : "en";
        if (lang == Language)
            return;
        Language = lang;
        LanguageChanged?.Invoke();
    }

    public static string Get(string key)
    {
        var table = Language == "es" ? Spanish : English;
        return table.TryGetValue(key, out var value) ? value
            : English.TryGetValue(key, out var fallback) ? fallback
            : string.Empty;
    }

    public static string Format(string key, params object?[] args)
    {
        var text = Get(key);
        try
        {
            return string.Format(CultureInfo.CurrentCulture, text, args);
        }
        catch (FormatException)
        {
            return text;
        }
    }

    /// <summary>Un atajo como se enseña: <c>Ctrl+Alt+Mayús+→</c>; sin atajo, «Sin atajo».</summary>
    public static string Hotkey(Hotkey? hotkey)
    {
        if (hotkey is not { } h)
            return Get("HotkeyNone");
        var parts = new List<string>();
        if (h.Modifiers.HasFlag(KeyModifiers.Ctrl)) parts.Add(Get("ModCtrl"));
        if (h.Modifiers.HasFlag(KeyModifiers.Alt)) parts.Add(Get("ModAlt"));
        if (h.Modifiers.HasFlag(KeyModifiers.Shift)) parts.Add(Get("ModShift"));
        if (h.Modifiers.HasFlag(KeyModifiers.Win)) parts.Add(Get("ModWin"));
        var name = SocWindowMover.Hotkeys.Hotkey.KeyNames.TryGetValue(h.Key, out var n) ? n : h.Key.ToString(CultureInfo.InvariantCulture);
        var shown = Get("Key" + name);
        if (shown.Length == 0)
            shown = name.StartsWith("NumPad", StringComparison.Ordinal) ? Format("KeyNumPad", name[6..]) : name;
        parts.Add(shown);
        return string.Join("+", parts);
    }

    /// <summary>Lo que hace un atajo, para su fila en los ajustes.</summary>
    public static string Action(HotkeyAction action) =>
        SocWindowMover.Hotkeys.Hotkey.IsActionScreen(action, out var number)
            ? Format("HotkeyScreenN", number)
            : Get("Hotkey" + action);

    internal static IReadOnlyDictionary<string, string> EnglishTable => English;
    internal static IReadOnlyDictionary<string, string> SpanishTable => Spanish;

    private static readonly Dictionary<string, string> English = new()
    {
        ["AppTitle"] = "sOC Window Mover",
        ["AboutDescription"] = "Moves windows between screens with a click or a keyboard shortcut, and tells you which screen each window is on.",
        ["Publisher"] = "Socratic",
        ["Contact"] = "Contact",
        ["WriteAuthor"] = "Report an issue or an idea",
        ["ContactHint"] = "Suggestions, bugs and ideas: all of it gets read.",
        ["LanguageTitle"] = "Language",
        ["LanguageHint"] = "The language applies right away.",
        ["Privacy"] = "Privacy",
        ["PrivacyText"] = "Everything stays on this PC: the app only looks at the titles and positions of the open windows to list and move them, and keeps its settings in your user profile. It connects to nothing on the internet and uploads nothing. No account, no ads, no trackers, no analytics.",
        ["License"] = "License",
        ["LicenseText"] = "Free software under the MIT licence. It uses only Windows itself and .NET. See THIRD-PARTY-NOTICES.md.",
        ["LicenseLine"] = "MIT License · Copyright © 2026 Socratic",
        ["LegalTitle"] = "Legal notice",
        ["LegalText1"] = "This software is provided \"as is\", without warranty of any kind, express or implied.",
        ["LegalText2"] = "In no event shall the authors be liable for any claim, damages or other liability arising from the use of this software.",
        ["WarningText"] = "Moving a window does not close it or touch its contents, but a program in full screen or one that controls its own position may not let itself be moved.",
        ["Close"] = "Close",
        ["Cancel"] = "Cancel",
        ["Ok"] = "OK",
        ["Save"] = "Save",
        ["ErrorTitle"] = "It could not be done",
        ["UnexpectedErrorTitle"] = "Something went wrong",
        ["UnexpectedErrorText"] = "Something unexpected happened, but the app is still open. The details are in {0}; send them with the report if it happens again.",
        ["WhatsNewCurrent"] = "{0} (this version)",
        ["WhatsNewEmpty"] = "No release notes.",

        ["ActionRefresh"] = "Refresh the list",
        ["ActionIdentify"] = "Identify the screens",
        ["ActionSettings"] = "Shortcuts and options",
        ["ActionGuide"] = "Setup guide",
        ["ActionWhatsNew"] = "What's new",
        ["ActionAbout"] = "About",
        ["ActionPrevious"] = "To the previous screen",
        ["ActionNext"] = "To the next screen",
        ["MoveToScreen"] = "Move to screen {0}",

        ["WindowsTitle"] = "Windows",
        ["SearchHint"] = "Search for a window…",
        ["NoWindows"] = "There are no windows to move.",
        ["NoMatches"] = "No window matches \"{0}\".",
        ["WindowLine"] = "{0} · screen {1}",
        ["WindowLineState"] = "{0} · screen {1} · {2}",
        ["StateMaximized"] = "maximized",
        ["StateMinimized"] = "minimized",
        ["ScreensTitle"] = "Screens",
        ["ScreensCount"] = "{0} screens",
        ["ScreensOne"] = "1 screen",
        ["PickWindowHint"] = "Pick a window in the list to see which screen it is on and move it.",
        ["WindowOnScreen"] = "It is on screen {0}: {1}",
        ["WindowOnScreenMin"] = "It is minimized; it will come back on screen {0}: {1}",
        ["ScreenDetails"] = "{0}×{1} · {2} % scale",
        ["PrimaryTag"] = "main screen",
        ["HereTag"] = "It is here",
        ["MoveHint"] = "Click another screen on the map, or its number, to move it there.",
        ["ScreenGeneric"] = "Screen {0}",

        ["StatusMoved"] = "\"{0}\" moved to screen {1}.",
        ["StatusAlreadyThere"] = "\"{0}\" is already on screen {1}.",
        ["StatusReady"] = "Shortcuts on: {0} moves the active window to the next screen.",
        ["StatusHotkeysOff"] = "Keyboard shortcuts off (they can be set in Shortcuts and options).",

        ["ErrDenied"] = "Windows does not let this app move \"{0}\": it belongs to a program opened as administrator. Move it by hand, or open this app as administrator too.",
        ["ErrFailed"] = "\"{0}\" did not move: some programs do not let others move their windows, or are in full screen. Leave full screen or move it by hand.",
        ["ErrNoWindow"] = "That window is no longer there (it was closed). The list has been refreshed.",
        ["ErrNoActiveWindow"] = "There is no active window to move. Click the window first and press the shortcut again.",
        ["ErrNoSuchScreen"] = "There is no screen {0}: there are {1} now. Use a lower number, or Identify the screens to see them.",
        ["ErrOneScreen"] = "Only one screen is connected, so there is nowhere to move it. Connect another one or extend the desktop in Settings → Display.",
        ["ErrHotkeysBusy"] = "Another program already uses these shortcuts, so they will not work: {0}. Change them in Shortcuts and options.",
        ["ErrSaveSettings"] = "The settings could not be saved to {0}. Check there is free space and permission, and try again.",
        ["ErrStartup"] = "Starting with Windows could not be changed. Try again; if it keeps failing, check that the app can write to your user settings.",
        ["ErrOpen"] = "{0} could not be opened.",
        ["ErrHotkeyDuplicate"] = "\"{0}\" and \"{1}\" have the same shortcut. Change one of them.",
        ["ErrHotkeyInvalid"] = "That combination does not work as a shortcut: it needs Ctrl, Alt or Win plus another key.",
        ["HotkeyFailedTitle"] = "The window did not move",

        ["TrayOpen"] = "Open",
        ["TrayExit"] = "Exit",
        ["TrayTip"] = "sOC Window Mover: shortcuts on",
        ["TrayHintTitle"] = "Still running next to the clock",
        ["TrayHintText"] = "The keyboard shortcuts keep working. To close it completely: right-click its icon → Exit.",

        ["SettingsTitle"] = "Shortcuts and options",
        ["HotkeysTitle"] = "Keyboard shortcuts",
        ["HotkeysHint"] = "Click a box and press the combination (with Ctrl, Alt or Win). Backspace or Delete leaves it without a shortcut. They work in any app, on the window you are using.",
        ["HotkeyNextScreen"] = "Active window to the next screen",
        ["HotkeyPreviousScreen"] = "Active window to the previous screen",
        ["HotkeyOpenApp"] = "Open this app with the active window picked",
        ["HotkeyScreenN"] = "Active window to screen {0}",
        ["HotkeyNone"] = "No shortcut",
        ["HotkeyBusy"] = "Used by another program",
        ["ClearHotkey"] = "Remove the shortcut",
        ["RestoreDefaults"] = "Back to the defaults",
        ["OptionsTitle"] = "Options",
        ["OptProportional"] = "Adapt the size to the new screen (it takes up the same part of it)",
        ["OptOverlay"] = "Show the screen number when moving with the keyboard",
        ["OptStartup"] = "Start with Windows (next to the clock, without opening the window)",

        ["ModCtrl"] = "Ctrl",
        ["ModAlt"] = "Alt",
        ["ModShift"] = "Shift",
        ["ModWin"] = "Win",
        ["KeyLeft"] = "←",
        ["KeyRight"] = "→",
        ["KeyUp"] = "↑",
        ["KeyDown"] = "↓",
        ["KeySpace"] = "Space",
        ["KeyPageUp"] = "PgUp",
        ["KeyPageDown"] = "PgDn",
        ["KeyHome"] = "Home",
        ["KeyEnd"] = "End",
        ["KeyInsert"] = "Ins",
        ["KeyDelete"] = "Del",
        ["KeyEnter"] = "Enter",
        ["KeyBackspace"] = "Backspace",
        ["KeyTab"] = "Tab",
        ["KeyNumPad"] = "Num {0}",

        ["GuideTitle"] = "Setup guide",
        ["GuideStep"] = "Step {0} of {1}",
        ["GuideBack"] = "Back",
        ["GuideNext"] = "Next",
        ["GuideFinish"] = "Finish",
        ["GuideDone"] = "Done",
        ["GuidePending"] = "Pending",
        ["GuideOptional"] = "Optional",
        ["GuideScreensTitle"] = "Your screens",
        ["GuideScreensText"] = "The app moves windows between the screens of the extended desktop. If you only see one, connect the other one and choose \"Extend these displays\" in Settings → Display; there you can also place them as they sit on your desk, which is the order the app numbers them in (from left to right).",
        ["GuideScreensAction"] = "Open display settings",
        ["GuideMoveTitle"] = "Move with the mouse",
        ["GuideMoveText"] = "Pick a window in the list: it tells you which screen it is on and marks it on the map. Click another screen on the map (or its number) and the window goes there, maximized if it was maximized. \"Identify the screens\" shows each screen's number on the screen itself.",
        ["GuideMoveAction"] = "Identify the screens",
        ["GuideHotkeysTitle"] = "Keyboard shortcuts",
        ["GuideHotkeysText"] = "In any app, Ctrl+Alt+Shift+→ and ← send the window you are using to the next or previous screen, and Ctrl+Alt+Shift+1…9 to that screen. Ctrl+Alt+Shift+M opens this app with that window already picked. If another program uses one of them, change it here.",
        ["GuideHotkeysAction"] = "Change the shortcuts",
        ["GuideStartupTitle"] = "Start with Windows",
        ["GuideStartupText"] = "For the shortcuts to always work, the app has to be running. Closing the window leaves it next to the clock; with this it also starts on its own when you sign in, without opening the window.",
        ["GuideStartupAction"] = "Start with Windows",

        ["SimScreenLaptop"] = "Test laptop screen",
        ["SimScreenWide"] = "Test wide screen",
        ["SimWindowNotes"] = "Meeting notes — Text editor",
        ["SimWindowBudget"] = "2027 budget — Spreadsheet",
        ["SimWindowPhotos"] = "Trip photos",
        ["SimWindowTerminal"] = "Terminal",
        ["SimWindowAdmin"] = "Administrator console",
    };

    private static readonly Dictionary<string, string> Spanish = new()
    {
        ["AppTitle"] = "sOC Window Mover",
        ["AboutDescription"] = "Mueve ventanas entre pantallas con un clic o con un atajo de teclado, y dice en qué pantalla está cada una.",
        ["Publisher"] = "Socratic",
        ["Contact"] = "Contacto",
        ["WriteAuthor"] = "Contar un fallo o una idea",
        ["ContactHint"] = "Sugerencias, fallos e ideas: se lee todo.",
        ["LanguageTitle"] = "Idioma",
        ["LanguageHint"] = "El idioma se aplica al momento.",
        ["Privacy"] = "Privacidad",
        ["PrivacyText"] = "Todo se queda en este PC: la aplicación solo mira los títulos y la posición de las ventanas abiertas para listarlas y moverlas, y guarda sus ajustes en tu perfil. No se conecta a nada de internet ni sube nada. Sin cuenta, sin anuncios, sin rastreadores, sin analítica.",
        ["License"] = "Licencia",
        ["LicenseText"] = "Software libre con licencia MIT. Usa solo el propio Windows y .NET. Ver THIRD-PARTY-NOTICES.md.",
        ["LicenseLine"] = "Licencia MIT · Copyright © 2026 Socratic",
        ["LegalTitle"] = "Aviso legal",
        ["LegalText1"] = "Este software se ofrece «tal cual», sin garantía de ningún tipo, expresa ni implícita.",
        ["LegalText2"] = "En ningún caso los autores serán responsables de reclamaciones, daños u otras obligaciones derivadas del uso de este software.",
        ["WarningText"] = "Mover una ventana no la cierra ni toca lo que tiene dentro, pero un programa a pantalla completa o que decide él dónde se pone puede no dejarse mover.",
        ["Close"] = "Cerrar",
        ["Cancel"] = "Cancelar",
        ["Ok"] = "Aceptar",
        ["Save"] = "Guardar",
        ["ErrorTitle"] = "No se ha podido hacer",
        ["UnexpectedErrorTitle"] = "Algo ha fallado",
        ["UnexpectedErrorText"] = "Ha pasado algo inesperado, pero la aplicación sigue abierta. El detalle está en {0}; mándalo con el aviso si vuelve a pasar.",
        ["WhatsNewCurrent"] = "{0} (esta versión)",
        ["WhatsNewEmpty"] = "No hay notas de versión.",

        ["ActionRefresh"] = "Actualizar la lista",
        ["ActionIdentify"] = "Identificar las pantallas",
        ["ActionSettings"] = "Atajos y opciones",
        ["ActionGuide"] = "Guía de configuración",
        ["ActionWhatsNew"] = "Novedades",
        ["ActionAbout"] = "Acerca de",
        ["ActionPrevious"] = "A la pantalla anterior",
        ["ActionNext"] = "A la pantalla siguiente",
        ["MoveToScreen"] = "Llevar a la pantalla {0}",

        ["WindowsTitle"] = "Ventanas",
        ["SearchHint"] = "Buscar una ventana…",
        ["NoWindows"] = "No hay ventanas que mover.",
        ["NoMatches"] = "Ninguna ventana coincide con «{0}».",
        ["WindowLine"] = "{0} · pantalla {1}",
        ["WindowLineState"] = "{0} · pantalla {1} · {2}",
        ["StateMaximized"] = "maximizada",
        ["StateMinimized"] = "minimizada",
        ["ScreensTitle"] = "Pantallas",
        ["ScreensCount"] = "{0} pantallas",
        ["ScreensOne"] = "1 pantalla",
        ["PickWindowHint"] = "Elige una ventana de la lista para ver en qué pantalla está y moverla.",
        ["WindowOnScreen"] = "Está en la pantalla {0}: {1}",
        ["WindowOnScreenMin"] = "Está minimizada; volverá a salir en la pantalla {0}: {1}",
        ["ScreenDetails"] = "{0}×{1} · escala {2} %",
        ["PrimaryTag"] = "pantalla principal",
        ["HereTag"] = "Está aquí",
        ["MoveHint"] = "Pulsa otra pantalla en el mapa, o su número, para llevarla allí.",
        ["ScreenGeneric"] = "Pantalla {0}",

        ["StatusMoved"] = "«{0}» llevada a la pantalla {1}.",
        ["StatusAlreadyThere"] = "«{0}» ya está en la pantalla {1}.",
        ["StatusReady"] = "Atajos activos: {0} lleva la ventana activa a la pantalla siguiente.",
        ["StatusHotkeysOff"] = "Atajos de teclado apagados (se ponen en Atajos y opciones).",

        ["ErrDenied"] = "Windows no deja a esta aplicación mover «{0}»: es de un programa abierto como administrador. Muévela a mano, o abre también esta aplicación como administrador.",
        ["ErrFailed"] = "«{0}» no se ha movido: hay programas que no dejan que otros muevan sus ventanas, o están a pantalla completa. Quítale la pantalla completa o muévela a mano.",
        ["ErrNoWindow"] = "Esa ventana ya no está (se ha cerrado). La lista se ha actualizado.",
        ["ErrNoActiveWindow"] = "No hay ninguna ventana activa que mover. Pulsa antes en la ventana y vuelve a pulsar el atajo.",
        ["ErrNoSuchScreen"] = "No hay pantalla {0}: ahora hay {1}. Usa un número más bajo, o Identificar las pantallas para verlas.",
        ["ErrOneScreen"] = "Solo hay una pantalla conectada, así que no hay a dónde moverla. Conecta otra o amplía el escritorio en Configuración → Pantalla.",
        ["ErrHotkeysBusy"] = "Otro programa ya usa estos atajos, así que no funcionarán: {0}. Cámbialos en Atajos y opciones.",
        ["ErrSaveSettings"] = "No se han podido guardar los ajustes en {0}. Mira que haya sitio y permiso, y vuelve a intentarlo.",
        ["ErrStartup"] = "No se ha podido cambiar el arranque con Windows. Vuelve a intentarlo; si sigue fallando, mira que la aplicación pueda escribir en tu configuración de usuario.",
        ["ErrOpen"] = "No se ha podido abrir {0}.",
        ["ErrHotkeyDuplicate"] = "«{0}» y «{1}» tienen el mismo atajo. Cambia uno de los dos.",
        ["ErrHotkeyInvalid"] = "Esa combinación no vale como atajo: tiene que llevar Ctrl, Alt o Win y otra tecla.",
        ["HotkeyFailedTitle"] = "La ventana no se ha movido",

        ["TrayOpen"] = "Abrir",
        ["TrayExit"] = "Salir",
        ["TrayTip"] = "sOC Window Mover: atajos activos",
        ["TrayHintTitle"] = "Sigue junto al reloj",
        ["TrayHintText"] = "Los atajos de teclado siguen funcionando. Para cerrarla del todo: clic derecho en su icono → Salir.",

        ["SettingsTitle"] = "Atajos y opciones",
        ["HotkeysTitle"] = "Atajos de teclado",
        ["HotkeysHint"] = "Pulsa en una casilla y luego la combinación (con Ctrl, Alt o Win). Retroceso o Supr la dejan sin atajo. Funcionan en cualquier aplicación, sobre la ventana que estés usando.",
        ["HotkeyNextScreen"] = "Ventana activa a la pantalla siguiente",
        ["HotkeyPreviousScreen"] = "Ventana activa a la pantalla anterior",
        ["HotkeyOpenApp"] = "Abrir esta aplicación con la ventana activa elegida",
        ["HotkeyScreenN"] = "Ventana activa a la pantalla {0}",
        ["HotkeyNone"] = "Sin atajo",
        ["HotkeyBusy"] = "Lo usa otro programa",
        ["ClearHotkey"] = "Quitar el atajo",
        ["RestoreDefaults"] = "Volver a los de fábrica",
        ["OptionsTitle"] = "Opciones",
        ["OptProportional"] = "Adaptar el tamaño a la pantalla nueva (ocupa la misma parte de ella)",
        ["OptOverlay"] = "Enseñar el número de la pantalla al mover con el teclado",
        ["OptStartup"] = "Arrancar con Windows (junto al reloj, sin abrir la ventana)",

        ["ModCtrl"] = "Ctrl",
        ["ModAlt"] = "Alt",
        ["ModShift"] = "Mayús",
        ["ModWin"] = "Win",
        ["KeyLeft"] = "←",
        ["KeyRight"] = "→",
        ["KeyUp"] = "↑",
        ["KeyDown"] = "↓",
        ["KeySpace"] = "Espacio",
        ["KeyPageUp"] = "RePág",
        ["KeyPageDown"] = "AvPág",
        ["KeyHome"] = "Inicio",
        ["KeyEnd"] = "Fin",
        ["KeyInsert"] = "Insert",
        ["KeyDelete"] = "Supr",
        ["KeyEnter"] = "Intro",
        ["KeyBackspace"] = "Retroceso",
        ["KeyTab"] = "Tab",
        ["KeyNumPad"] = "Núm {0}",

        ["GuideTitle"] = "Guía de configuración",
        ["GuideStep"] = "Paso {0} de {1}",
        ["GuideBack"] = "Atrás",
        ["GuideNext"] = "Siguiente",
        ["GuideFinish"] = "Terminar",
        ["GuideDone"] = "Hecho",
        ["GuidePending"] = "Pendiente",
        ["GuideOptional"] = "Opcional",
        ["GuideScreensTitle"] = "Tus pantallas",
        ["GuideScreensText"] = "La aplicación mueve ventanas entre las pantallas del escritorio ampliado. Si solo ves una, conecta la otra y elige «Extender estas pantallas» en Configuración → Pantalla; allí también se colocan como están en la mesa, que es el orden en que la aplicación las numera (de izquierda a derecha).",
        ["GuideScreensAction"] = "Abrir la configuración de pantalla",
        ["GuideMoveTitle"] = "Mover con el ratón",
        ["GuideMoveText"] = "Elige una ventana de la lista: dice en qué pantalla está y la marca en el mapa. Pulsa otra pantalla en el mapa (o su número) y la ventana va allí, maximizada si lo estaba. «Identificar las pantallas» enseña el número de cada una en la propia pantalla.",
        ["GuideMoveAction"] = "Identificar las pantallas",
        ["GuideHotkeysTitle"] = "Atajos de teclado",
        ["GuideHotkeysText"] = "En cualquier aplicación, Ctrl+Alt+Mayús+→ y ← llevan la ventana que estés usando a la pantalla siguiente o anterior, y Ctrl+Alt+Mayús+1…9 a esa pantalla. Ctrl+Alt+Mayús+M abre esta aplicación con esa ventana ya elegida. Si otro programa usa alguno, cámbialo aquí.",
        ["GuideHotkeysAction"] = "Cambiar los atajos",
        ["GuideStartupTitle"] = "Arrancar con Windows",
        ["GuideStartupText"] = "Para que los atajos funcionen siempre, la aplicación tiene que estar abierta. Al cerrar la ventana se queda junto al reloj; con esto, además, arranca sola al iniciar sesión, sin abrir la ventana.",
        ["GuideStartupAction"] = "Arrancar con Windows",

        ["SimScreenLaptop"] = "Pantalla del portátil de prueba",
        ["SimScreenWide"] = "Pantalla ancha de prueba",
        ["SimWindowNotes"] = "Notas de la reunión — Editor de texto",
        ["SimWindowBudget"] = "Presupuesto 2027 — Hoja de cálculo",
        ["SimWindowPhotos"] = "Fotos del viaje",
        ["SimWindowTerminal"] = "Terminal",
        ["SimWindowAdmin"] = "Consola de administrador",
    };
}
