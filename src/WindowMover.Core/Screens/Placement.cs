namespace SocWindowMover.Screens;

/// <summary>
/// Dónde cae una ventana al pasarla de una pantalla a otra. Se trabaja sobre el área de trabajo
/// (la pantalla sin la barra de tareas) para que nunca quede debajo de ella.
/// </summary>
public static class Placement
{
    /// <summary>
    /// El rectángulo de <paramref name="window"/> en <paramref name="to"/>, viniendo de
    /// <paramref name="from"/>.
    /// <list type="bullet">
    /// <item>Proporcional: la ventana ocupa la misma parte de la pantalla (la mitad izquierda sigue
    /// siendo la mitad izquierda en una pantalla más grande o más pequeña).</item>
    /// <item>Sin proporción: conserva su tamaño en píxeles y el sitio relativo (pegada a la derecha
    /// sigue pegada a la derecha; centrada, centrada).</item>
    /// </list>
    /// En los dos casos, si no cabe se encoge hasta caber y nunca se sale del área de trabajo.
    /// </summary>
    public static PixelRect Relocate(PixelRect window, PixelRect from, PixelRect to, bool proportional)
    {
        if (to.IsEmpty)
            return window;
        if (from.IsEmpty)
            from = to;

        int width, height, left, top;
        if (proportional)
        {
            var sx = (double)to.Width / from.Width;
            var sy = (double)to.Height / from.Height;
            width = (int)Math.Round(window.Width * sx);
            height = (int)Math.Round(window.Height * sy);
            left = to.Left + (int)Math.Round((window.Left - from.Left) * sx);
            top = to.Top + (int)Math.Round((window.Top - from.Top) * sy);
        }
        else
        {
            width = window.Width;
            height = window.Height;
            left = to.Left + (int)Math.Round(Fraction(window.Left - from.Left, from.Width - window.Width) * Math.Max(0, to.Width - width));
            top = to.Top + (int)Math.Round(Fraction(window.Top - from.Top, from.Height - window.Height) * Math.Max(0, to.Height - height));
        }

        width = Math.Clamp(width, 1, to.Width);
        height = Math.Clamp(height, 1, to.Height);
        left = Math.Clamp(left, to.Left, to.Right - width);
        top = Math.Clamp(top, to.Top, to.Bottom - height);
        return PixelRect.FromSize(left, top, width, height);
    }

    /// <summary>Qué parte del hueco libre queda a la izquierda (0 pegada, 1 al otro lado); 0 si no hay hueco.</summary>
    private static double Fraction(int offset, int room) =>
        room <= 0 ? 0 : Math.Clamp((double)offset / room, 0, 1);
}
