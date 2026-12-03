namespace SocWindowMover.Screens;

/// <summary>
/// Un rectángulo en píxeles físicos del escritorio virtual (como los da Windows a una aplicación
/// con escala por monitor): la esquina de arriba a la izquierda entra, la de abajo a la derecha no.
/// </summary>
public readonly record struct PixelRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;

    public int Height => Bottom - Top;

    public bool IsEmpty => Width <= 0 || Height <= 0;

    public static PixelRect FromSize(int left, int top, int width, int height) => new(left, top, left + width, top + height);

    /// <summary>Área en común con <paramref name="other"/> (0 si no se tocan).</summary>
    public long OverlapArea(PixelRect other)
    {
        var w = Math.Min(Right, other.Right) - Math.Max(Left, other.Left);
        var h = Math.Min(Bottom, other.Bottom) - Math.Max(Top, other.Top);
        return w > 0 && h > 0 ? (long)w * h : 0;
    }

    /// <summary>Distancia al cuadrado de un punto al rectángulo (0 si está dentro).</summary>
    public long DistanceSquaredTo(int x, int y)
    {
        long dx = x < Left ? Left - x : x >= Right ? x - Right + 1 : 0;
        long dy = y < Top ? Top - y : y >= Bottom ? y - Bottom + 1 : 0;
        return dx * dx + dy * dy;
    }

    public (int X, int Y) Center => (Left + Width / 2, Top + Height / 2);

    public PixelRect Offset(int dx, int dy) => new(Left + dx, Top + dy, Right + dx, Bottom + dy);

    public override string ToString() => $"{Left},{Top} {Width}×{Height}";
}
