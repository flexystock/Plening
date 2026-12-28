namespace CadMepRevit.Core;

/// <summary>
/// Índice espacial sencillo en el plano (rejilla de celdas cuadradas): busca puntos cercanos o dentro de un rectángulo sin
/// recorrer todos. Sirve para que la lectura de isométricos grandes (cientos de viviendas, miles de líneas) no crezca con el
/// cuadrado o el cubo del número de líneas. Devuelve siempre todo lo que cumple la condición pedida (nunca menos); quien lo
/// usa aplica después sus mismos filtros exactos, así que el resultado es el mismo que recorriéndolo todo.
/// </summary>
public sealed class PointIndex<T>
{
    private readonly double _cell;
    private readonly Dictionary<(long X, long Y), List<(double X, double Y, T Item)>> _cells = new();

    /// <param name="cell">Lado de la celda, en las unidades de los puntos (&gt; 0).</param>
    public PointIndex(double cell) => _cell = cell > 0 && double.IsFinite(cell) ? cell : 1;

    public int Count { get; private set; }

    private (long X, long Y) Key(double x, double y) => ((long)Math.Floor(x / _cell), (long)Math.Floor(y / _cell));

    public void Add(double x, double y, T item)
    {
        var key = Key(x, y);
        if (!_cells.TryGetValue(key, out var list)) _cells[key] = list = new List<(double, double, T)>();
        list.Add((x, y, item));
        Count++;
    }

    /// <summary>Puntos a una distancia &lt;= <paramref name="radius"/> de (x, y).</summary>
    public IEnumerable<(double X, double Y, T Item)> Near(double x, double y, double radius)
    {
        double r2 = radius * radius;
        foreach (var p in InBox(x - radius, y - radius, x + radius, y + radius))
        {
            double dx = p.X - x, dy = p.Y - y;
            if (dx * dx + dy * dy <= r2) yield return p;
        }
    }

    /// <summary>Puntos dentro del rectángulo (bordes incluidos).</summary>
    public IEnumerable<(double X, double Y, T Item)> InBox(double minX, double minY, double maxX, double maxY)
    {
        var (x0, y0) = Key(minX, minY);
        var (x1, y1) = Key(maxX, maxY);
        // Un rectángulo enorme respecto a la celda: se recorren las celdas ocupadas en vez de todas las del rectángulo.
        if ((x1 - x0 + 1) * (double)(y1 - y0 + 1) > _cells.Count)
        {
            foreach (var (key, list) in _cells)
            {
                if (key.X < x0 || key.X > x1 || key.Y < y0 || key.Y > y1) continue;
                foreach (var p in list)
                    if (p.X >= minX && p.X <= maxX && p.Y >= minY && p.Y <= maxY) yield return p;
            }
            yield break;
        }
        for (long cx = x0; cx <= x1; cx++)
            for (long cy = y0; cy <= y1; cy++)
            {
                if (!_cells.TryGetValue((cx, cy), out var list)) continue;
                foreach (var p in list)
                    if (p.X >= minX && p.X <= maxX && p.Y >= minY && p.Y <= maxY) yield return p;
            }
    }
}

/// <summary>
/// Índice de segmentos por las celdas que cubre su rectángulo (ampliado con <c>margin</c>): devuelve los segmentos que
/// pueden pasar a menos de <c>margin</c> de un punto. Mismo criterio que <see cref="PointIndex{T}"/>: nunca deja fuera
/// ninguno que cumpla.
/// </summary>
public sealed class SegmentIndex<T>
{
    private readonly double _cell, _margin;
    private readonly Dictionary<(long X, long Y), List<T>> _cells = new();

    public SegmentIndex(double cell, double margin)
    {
        _cell = cell > 0 && double.IsFinite(cell) ? cell : 1;
        _margin = Math.Max(0, margin);
    }

    private (long X, long Y) Key(double x, double y) => ((long)Math.Floor(x / _cell), (long)Math.Floor(y / _cell));

    public void Add((double X, double Y) a, (double X, double Y) b, T item)
    {
        var (x0, y0) = Key(Math.Min(a.X, b.X) - _margin, Math.Min(a.Y, b.Y) - _margin);
        var (x1, y1) = Key(Math.Max(a.X, b.X) + _margin, Math.Max(a.Y, b.Y) + _margin);
        for (long cx = x0; cx <= x1; cx++)
            for (long cy = y0; cy <= y1; cy++)
            {
                if (!_cells.TryGetValue((cx, cy), out var list)) _cells[(cx, cy)] = list = new List<T>();
                list.Add(item);
            }
    }

    /// <summary>Segmentos cuyo rectángulo ampliado contiene el punto (los únicos que pueden pasar a menos del margen).</summary>
    public IReadOnlyList<T> At(double x, double y) => _cells.TryGetValue(Key(x, y), out var list) ? list : Array.Empty<T>();
}
