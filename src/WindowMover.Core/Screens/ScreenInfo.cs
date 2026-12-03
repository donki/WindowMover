namespace SocWindowMover.Screens;

/// <summary>
/// Una pantalla tal como la ve la aplicación. <see cref="Number"/> es el de la aplicación (de
/// izquierda a derecha y de arriba abajo, empezando en 1), el que enseñan el mapa, «Identificar» y
/// los atajos «Pantalla N». <see cref="Id"/> es el nombre que le da Windows (<c>\\.\DISPLAY2</c>).
/// </summary>
public sealed record ScreenInfo(
    int Number,
    string Id,
    string Name,
    PixelRect Bounds,
    PixelRect WorkArea,
    bool IsPrimary,
    int Dpi = 96)
{
    /// <summary>Escala de Windows en tanto por ciento (96 ppp = 100 %).</summary>
    public int ScalePercent => (int)Math.Round(Dpi * 100.0 / 96);
}

/// <summary>El orden y el número de las pantallas, y en cuál está cada cosa.</summary>
public static class ScreenLayout
{
    /// <summary>
    /// Numera las pantallas de izquierda a derecha (y, si empiezan a la vez, de arriba abajo): así
    /// «la siguiente» es la de la derecha, que es lo que se espera al ir con el teclado. Las que
    /// están una encima de otra se ordenan por la izquierda y luego por arriba.
    /// </summary>
    public static IReadOnlyList<ScreenInfo> Order(IEnumerable<ScreenInfo> screens)
    {
        var ordered = screens
            .OrderBy(s => s.Bounds.Left)
            .ThenBy(s => s.Bounds.Top)
            .ThenBy(s => s.Id, StringComparer.OrdinalIgnoreCase)
            .ToList();
        return [.. ordered.Select((s, i) => s with { Number = i + 1 })];
    }

    /// <summary>
    /// La pantalla en la que está un rectángulo: la que más parte de él tiene (como hace Windows al
    /// maximizar). Si no toca ninguna, la más cercana a su centro. Null solo si no hay pantallas.
    /// </summary>
    public static ScreenInfo? ScreenOf(PixelRect rect, IReadOnlyList<ScreenInfo> screens)
    {
        if (screens.Count == 0)
            return null;
        ScreenInfo? best = null;
        long bestArea = 0;
        foreach (var s in screens)
        {
            var area = s.Bounds.OverlapArea(rect);
            if (area > bestArea)
            {
                best = s;
                bestArea = area;
            }
        }
        if (best is not null)
            return best;
        var (x, y) = rect.Center;
        return screens.MinBy(s => s.Bounds.DistanceSquaredTo(x, y));
    }

    /// <summary>
    /// La pantalla que está <paramref name="delta"/> puestos más allá de <paramref name="from"/>,
    /// dando la vuelta al llegar al final (con una sola pantalla, ella misma).
    /// </summary>
    public static ScreenInfo Step(ScreenInfo from, int delta, IReadOnlyList<ScreenInfo> screens)
    {
        if (screens.Count == 0)
            return from;
        var index = screens.ToList().FindIndex(s => s.Id == from.Id);
        if (index < 0)
            index = 0;
        var next = ((index + delta) % screens.Count + screens.Count) % screens.Count;
        return screens[next];
    }

    /// <summary>El rectángulo que abarca todas las pantallas (para dibujar el mapa).</summary>
    public static PixelRect Union(IReadOnlyList<ScreenInfo> screens)
    {
        if (screens.Count == 0)
            return default;
        return new PixelRect(
            screens.Min(s => s.Bounds.Left),
            screens.Min(s => s.Bounds.Top),
            screens.Max(s => s.Bounds.Right),
            screens.Max(s => s.Bounds.Bottom));
    }
}
