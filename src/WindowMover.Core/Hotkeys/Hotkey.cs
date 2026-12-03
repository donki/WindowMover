using System.Globalization;

namespace SocWindowMover.Hotkeys;

/// <summary>Las teclas de control, con los valores de <c>RegisterHotKey</c> (MOD_ALT, MOD_CONTROL…).</summary>
[Flags]
public enum KeyModifiers
{
    None = 0,
    Alt = 0x1,
    Ctrl = 0x2,
    Shift = 0x4,
    Win = 0x8,
}

/// <summary>Lo que hace cada atajo.</summary>
public enum HotkeyAction
{
    NextScreen,
    PreviousScreen,
    OpenApp,
    Screen1,
    Screen2,
    Screen3,
    Screen4,
    Screen5,
    Screen6,
    Screen7,
    Screen8,
    Screen9,
}

/// <summary>
/// Una combinación de teclas: teclas de control y una tecla (su código virtual de Windows). Se
/// guarda en los ajustes como texto invariable (<c>Ctrl+Alt+Shift+Right</c>) y se enseña traducida
/// (<see cref="HotkeyText"/>).
/// </summary>
public readonly record struct Hotkey(KeyModifiers Modifiers, int Key)
{
    public const int MaxScreens = 9;

    private static readonly Dictionary<int, string> Names = BuildNames();
    private static readonly Dictionary<string, int> Codes =
        Names.ToDictionary(p => p.Value, p => p.Key, StringComparer.OrdinalIgnoreCase);

    /// <summary>Las teclas que se admiten como tecla principal, con su nombre en los ajustes.</summary>
    public static IReadOnlyDictionary<int, string> KeyNames => Names;

    public static bool IsActionScreen(HotkeyAction action, out int number)
    {
        number = action >= HotkeyAction.Screen1 ? action - HotkeyAction.Screen1 + 1 : 0;
        return number > 0;
    }

    public static HotkeyAction ScreenAction(int number) => HotkeyAction.Screen1 + (number - 1);

    /// <summary>Los de fábrica: Ctrl+Alt+Mayús con las flechas, los números y la M, que Windows no usa.</summary>
    public static IReadOnlyDictionary<HotkeyAction, Hotkey> Defaults { get; } = BuildDefaults();

    private static Dictionary<HotkeyAction, Hotkey> BuildDefaults()
    {
        const KeyModifiers mods = KeyModifiers.Ctrl | KeyModifiers.Alt | KeyModifiers.Shift;
        var map = new Dictionary<HotkeyAction, Hotkey>
        {
            [HotkeyAction.NextScreen] = new(mods, 0x27),      // VK_RIGHT
            [HotkeyAction.PreviousScreen] = new(mods, 0x25),  // VK_LEFT
            [HotkeyAction.OpenApp] = new(mods, 'M'),
        };
        for (var n = 1; n <= MaxScreens; n++)
            map[ScreenAction(n)] = new(mods, '0' + n);
        return map;
    }

    /// <summary>¿Vale como atajo global? Hace falta Ctrl, Alt o Win (Mayús sola no) y una tecla de la lista.</summary>
    public bool IsValid => (Modifiers & (KeyModifiers.Ctrl | KeyModifiers.Alt | KeyModifiers.Win)) != 0 && Names.ContainsKey(Key);

    /// <summary>El texto de los ajustes: <c>Ctrl+Alt+Shift+Right</c>.</summary>
    public override string ToString()
    {
        var parts = new List<string>();
        if (Modifiers.HasFlag(KeyModifiers.Ctrl)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(KeyModifiers.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(KeyModifiers.Shift)) parts.Add("Shift");
        if (Modifiers.HasFlag(KeyModifiers.Win)) parts.Add("Win");
        parts.Add(Names.TryGetValue(Key, out var name) ? name : "0x" + Key.ToString("X2", CultureInfo.InvariantCulture));
        return string.Join("+", parts);
    }

    /// <summary>Lee <c>Ctrl+Alt+Shift+Right</c> (sin distinguir mayúsculas; «Control» y «Mayús» también valen).</summary>
    public static bool TryParse(string? text, out Hotkey hotkey)
    {
        hotkey = default;
        if (string.IsNullOrWhiteSpace(text))
            return false;
        var mods = KeyModifiers.None;
        int? key = null;
        foreach (var raw in text.Split('+', StringSplitOptions.TrimEntries))
        {
            if (raw.Length == 0)
                return false;
            switch (raw.ToLowerInvariant())
            {
                case "ctrl" or "control":
                    mods |= KeyModifiers.Ctrl;
                    continue;
                case "alt":
                    mods |= KeyModifiers.Alt;
                    continue;
                case "shift" or "mayús" or "mayus":
                    mods |= KeyModifiers.Shift;
                    continue;
                case "win" or "windows":
                    mods |= KeyModifiers.Win;
                    continue;
            }
            if (key is not null || !Codes.TryGetValue(raw, out var code))
                return false;
            key = code;
        }
        if (key is null)
            return false;
        hotkey = new Hotkey(mods, key.Value);
        return hotkey.IsValid;
    }

    private static Dictionary<int, string> BuildNames()
    {
        var names = new Dictionary<int, string>();
        for (var c = 'A'; c <= 'Z'; c++)
            names[c] = c.ToString();
        for (var d = 0; d <= 9; d++)
            names['0' + d] = d.ToString(CultureInfo.InvariantCulture);
        for (var f = 1; f <= 24; f++)
            names[0x70 + f - 1] = "F" + f.ToString(CultureInfo.InvariantCulture);
        for (var n = 0; n <= 9; n++)
            names[0x60 + n] = "NumPad" + n.ToString(CultureInfo.InvariantCulture);
        names[0x25] = "Left";
        names[0x26] = "Up";
        names[0x27] = "Right";
        names[0x28] = "Down";
        names[0x21] = "PageUp";
        names[0x22] = "PageDown";
        names[0x23] = "End";
        names[0x24] = "Home";
        names[0x2D] = "Insert";
        names[0x2E] = "Delete";
        names[0x20] = "Space";
        names[0x0D] = "Enter";
        names[0x08] = "Backspace";
        names[0x09] = "Tab";
        names[0x6A] = "Multiply";
        names[0x6B] = "Add";
        names[0x6D] = "Subtract";
        names[0x6E] = "Decimal";
        names[0x6F] = "Divide";
        names[0xBA] = "Semicolon";
        names[0xBB] = "Plus";
        names[0xBC] = "Comma";
        names[0xBD] = "Minus";
        names[0xBE] = "Period";
        return names;
    }
}

/// <summary>
/// Los atajos de todas las acciones, comprobados: cada acción con su combinación o sin ninguna, y
/// sin dos acciones con la misma.
/// </summary>
public static class HotkeyMap
{
    /// <summary>
    /// Lee el mapa de los ajustes (acción → texto). Una acción que no está toma la de fábrica; una
    /// con texto vacío queda sin atajo; una con texto que no se entiende, también (y se apunta en
    /// <paramref name="invalid"/>).
    /// </summary>
    public static Dictionary<HotkeyAction, Hotkey?> Read(IReadOnlyDictionary<string, string>? stored, List<HotkeyAction>? invalid = null)
    {
        var result = new Dictionary<HotkeyAction, Hotkey?>();
        foreach (var action in Enum.GetValues<HotkeyAction>())
        {
            if (stored is null || !stored.TryGetValue(action.ToString(), out var text))
                result[action] = Hotkey.Defaults[action];
            else if (string.IsNullOrWhiteSpace(text))
                result[action] = null;
            else if (Hotkey.TryParse(text, out var hotkey))
                result[action] = hotkey;
            else
            {
                result[action] = null;
                invalid?.Add(action);
            }
        }
        return result;
    }

    /// <summary>Lo que se guarda: solo lo que no es de fábrica (así un cambio futuro de fábrica llega a quien no tocó nada).</summary>
    public static Dictionary<string, string> Write(IReadOnlyDictionary<HotkeyAction, Hotkey?> map)
    {
        var stored = new Dictionary<string, string>();
        foreach (var (action, hotkey) in map)
        {
            if (hotkey == Hotkey.Defaults[action])
                continue;
            stored[action.ToString()] = hotkey?.ToString() ?? string.Empty;
        }
        return stored;
    }

    /// <summary>Las acciones que comparten combinación con otra (la primera de cada pareja no entra).</summary>
    public static IReadOnlyList<HotkeyAction> Duplicates(IReadOnlyDictionary<HotkeyAction, Hotkey?> map)
    {
        var seen = new Dictionary<Hotkey, HotkeyAction>();
        var duplicates = new List<HotkeyAction>();
        foreach (var action in Enum.GetValues<HotkeyAction>())
        {
            if (!map.TryGetValue(action, out var hotkey) || hotkey is null)
                continue;
            if (seen.ContainsKey(hotkey.Value))
                duplicates.Add(action);
            else
                seen[hotkey.Value] = action;
        }
        return duplicates;
    }
}
