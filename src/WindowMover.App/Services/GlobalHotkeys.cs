using System.Runtime.InteropServices;
using System.Windows.Interop;
using SocWindowMover.Hotkeys;
using SocWindowMover.Settings;

namespace SocWindowMover.App.Services;

/// <summary>
/// Los atajos de teclado globales con <c>RegisterHotKey</c> sobre una ventana de mensajes propia:
/// funcionan con cualquier aplicación delante y no le quitan el foco. Si otro programa ya tiene una
/// combinación, Windows no la da: se apunta en <see cref="Busy"/> y la aplicación lo dice.
/// </summary>
public sealed class GlobalHotkeys : IDisposable
{
    private const int WmHotkey = 0x0312;
    private const int ModNoRepeat = 0x4000;

    private readonly HwndSource _source;
    private readonly Dictionary<int, HotkeyAction> _registered = [];
    private readonly List<HotkeyAction> _busy = [];

    public event Action<HotkeyAction>? Pressed;

    public GlobalHotkeys()
    {
        _source = new HwndSource(new HwndSourceParameters("sOCWindowMoverHotkeys") { Width = 0, Height = 0, WindowStyle = 0 });
        _source.AddHook(Hook);
    }

    /// <summary>Las acciones cuyo atajo tiene otro programa (no funcionan).</summary>
    public IReadOnlyList<HotkeyAction> Busy => _busy;

    /// <summary>Cuántos atajos funcionan ahora.</summary>
    public int ActiveCount => _registered.Count;

    /// <summary>Suelta los que hubiera y coge los de <paramref name="map"/>.</summary>
    public void Apply(IReadOnlyDictionary<HotkeyAction, Hotkey?> map)
    {
        UnregisterAll();
        _busy.Clear();
        var id = 1;
        foreach (var (action, hotkey) in map.OrderBy(p => p.Key))
        {
            if (hotkey is not { IsValid: true } h)
                continue;
            if (RegisterHotKey(_source.Handle, id, (uint)h.Modifiers | ModNoRepeat, (uint)h.Key))
                _registered[id++] = action;
            else
            {
                _busy.Add(action);
                AppLog.Write($"atajo {h} ({action}) cogido por otro programa (error {Marshal.GetLastWin32Error()})");
            }
        }
    }

    private IntPtr Hook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey && _registered.TryGetValue(wParam.ToInt32(), out var action))
        {
            handled = true;
            Pressed?.Invoke(action);
        }
        return IntPtr.Zero;
    }

    private void UnregisterAll()
    {
        foreach (var id in _registered.Keys)
            UnregisterHotKey(_source.Handle, id);
        _registered.Clear();
    }

    public void Dispose()
    {
        UnregisterAll();
        _source.Dispose();
    }

    [DllImport("user32.dll", SetLastError = true)] private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hwnd, int id);
}
