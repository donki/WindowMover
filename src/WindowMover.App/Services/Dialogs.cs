using System.Diagnostics;
using System.Windows;

namespace SocWindowMover.App.Services;

/// <summary>
/// La puerta por la que la aplicación sale de sí misma: ventanas modales y abrir direcciones o
/// pantallas de Configuración. Se pueden cambiar por dobles que contestan sin enseñar nada (como en
/// sOC Scanner y sOC RC Manager).
/// </summary>
public static class Dialogs
{
    public static Func<Window, bool?> ShowModal { get; set; } = w => w.ShowDialog();

    /// <summary>Abre una dirección o una pantalla de Configuración con Windows.</summary>
    public static Action<ProcessStartInfo> Start { get; set; } = psi => Process.Start(psi)?.Dispose();
}
