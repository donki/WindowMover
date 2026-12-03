using System.Text.Json;
using System.Text.Json.Serialization;
using SocWindowMover.Hotkeys;

namespace SocWindowMover.Settings;

/// <summary>
/// Ajustes de la aplicación en <c>%AppData%\sOCWindowMover\settings.json</c>. Un fichero que no se
/// puede leer no tumba la aplicación: se empieza con los de fábrica y se apunta en el registro.
/// </summary>
public sealed class MoverSettings
{
    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static string FilePath { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "sOCWindowMover", "settings.json");

    /// <summary>«es» o «en»; null, el del sistema.</summary>
    public string? Language { get; set; }

    public bool GuideShown { get; set; }

    public string? LastSeenVersion { get; set; }

    /// <summary>La ventana ocupa la misma parte de la pantalla nueva (si no, conserva su tamaño en píxeles).</summary>
    public bool Proportional { get; set; } = true;

    /// <summary>Al mover con un atajo, el número de la pantalla sale grande en ella un momento.</summary>
    public bool ShowOverlay { get; set; } = true;

    /// <summary>Ya se avisó de que, al cerrar la ventana, la aplicación sigue junto al reloj.</summary>
    public bool TrayHintShown { get; set; }

    /// <summary>Los atajos que no son los de fábrica (acción → <c>Ctrl+Alt+Right</c>; vacío = sin atajo).</summary>
    public Dictionary<string, string> Hotkeys { get; set; } = [];

    /// <summary>Los atajos de cada acción (los de fábrica donde no se cambió).</summary>
    public Dictionary<HotkeyAction, Hotkey?> ReadHotkeys() => HotkeyMap.Read(Hotkeys);

    public void WriteHotkeys(IReadOnlyDictionary<HotkeyAction, Hotkey?> map) => Hotkeys = HotkeyMap.Write(map);

    public static MoverSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<MoverSettings>(File.ReadAllText(FilePath), Json) ?? new MoverSettings();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            AppLog.Write($"ajustes ilegibles, se usan los de fábrica: {ex.Message}");
        }
        return new MoverSettings();
    }

    /// <summary>Guarda (primero en un temporal: un corte a medias no deja el fichero roto). False si no se pudo.</summary>
    public bool Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            var temp = FilePath + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(this, Json));
            File.Move(temp, FilePath, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            AppLog.Write($"no se pudieron guardar los ajustes: {ex.Message}");
            return false;
        }
    }
}
