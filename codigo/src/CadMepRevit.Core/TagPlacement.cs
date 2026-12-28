namespace CadMepRevit.Core;

/// <summary>Rectángulo en el plano de la vista (unidades del llamante; en Revit, pies).</summary>
public readonly record struct Box2(double MinX, double MinY, double MaxX, double MaxY)
{
    public double Width => MaxX - MinX;
    public double Height => MaxY - MinY;
    public double CenterX => (MinX + MaxX) / 2;
    public double CenterY => (MinY + MaxY) / 2;
    public static Box2 Around(double cx, double cy, double width, double height) => new(cx - width / 2, cy - height / 2, cx + width / 2, cy + height / 2);
    public Box2 Grow(double d) => new(MinX - d, MinY - d, MaxX + d, MaxY + d);
    public bool Overlaps(Box2 o) => MinX < o.MaxX && o.MinX < MaxX && MinY < o.MaxY && o.MinY < MaxY;
}

/// <summary>
/// Lo que ya ocupa sitio en la vista: rectángulos (textos, cotas, etiquetas, símbolos de familias) y segmentos con grosor
/// (tuberías, conductos, bandejas, muros, directrices). Índice por celdas para no comparar con todo.
/// </summary>
public sealed class TagScene
{
    private readonly double _cell;
    private readonly List<Box2> _boxes = new();
    private readonly List<(double Ax, double Ay, double Bx, double By, double Half)> _segments = new();
    private readonly Dictionary<(long, long), List<int>> _grid = new();

    public TagScene(double cell) { _cell = cell > 0 ? cell : 1; }

    public int Count => _boxes.Count + _segments.Count;

    public void AddBox(Box2 b)
    {
        _boxes.Add(b);
        Index(b, _boxes.Count - 1);
    }

    public void AddSegment(double ax, double ay, double bx, double by, double half)
    {
        _segments.Add((ax, ay, bx, by, Math.Max(0, half)));
        Index(new Box2(Math.Min(ax, bx), Math.Min(ay, by), Math.Max(ax, bx), Math.Max(ay, by)).Grow(half), -_segments.Count);
    }

    private void Index(Box2 b, int key)
    {
        for (long i = (long)Math.Floor(b.MinX / _cell); i <= (long)Math.Floor(b.MaxX / _cell); i++)
            for (long j = (long)Math.Floor(b.MinY / _cell); j <= (long)Math.Floor(b.MaxY / _cell); j++)
            {
                if (!_grid.TryGetValue((i, j), out var list)) _grid[(i, j)] = list = new List<int>();
                list.Add(key);
            }
    }

    /// <summary>¿Está libre el rectángulo (no toca ningún rectángulo ni segmento con su grosor)?</summary>
    public bool IsFree(Box2 b)
    {
        var seen = new HashSet<int>();
        for (long i = (long)Math.Floor(b.MinX / _cell); i <= (long)Math.Floor(b.MaxX / _cell); i++)
            for (long j = (long)Math.Floor(b.MinY / _cell); j <= (long)Math.Floor(b.MaxY / _cell); j++)
            {
                if (!_grid.TryGetValue((i, j), out var list)) continue;
                foreach (int k in list)
                {
                    if (!seen.Add(k)) continue;
                    if (k >= 0) { if (_boxes[k].Overlaps(b)) return false; }
                    else
                    {
                        var s = _segments[-k - 1];
                        if (SegmentHitsBox(s.Ax, s.Ay, s.Bx, s.By, b.Grow(s.Half))) return false;
                    }
                }
            }
        return true;
    }

    /// <summary>Segmento contra rectángulo (recorte de Liang-Barsky).</summary>
    internal static bool SegmentHitsBox(double ax, double ay, double bx, double by, Box2 r)
    {
        double t0 = 0, t1 = 1, dx = bx - ax, dy = by - ay;
        bool Clip(double p, double q)
        {
            if (Math.Abs(p) < 1e-12) return q > 0;
            double t = q / p;
            if (p < 0) { if (t > t1) return false; if (t > t0) t0 = t; }
            else { if (t < t0) return false; if (t < t1) t1 = t; }
            return true;
        }
        return Clip(-dx, ax - r.MinX) && Clip(dx, r.MaxX - ax) && Clip(-dy, ay - r.MinY) && Clip(dy, r.MaxY - ay) && t0 < t1;
    }
}

/// <summary>Distancias de colocación, en las unidades de la escena (en Revit: milímetros del plano × escala, en pies).</summary>
/// <param name="Gap">Separación mínima entre la etiqueta y su elemento.</param>
/// <param name="Step">Paso con el que se aleja la etiqueta cuando no cabe.</param>
/// <param name="LeaderFrom">Desde esta separación, la etiqueta lleva directriz hasta su elemento.</param>
/// <param name="MaxDistance">Separación máxima; más lejos no se coloca y se informa.</param>
/// <param name="Clearance">Holgura alrededor de la etiqueta con lo demás.</param>
public sealed record TagRules(double Gap, double Step, double LeaderFrom, double MaxDistance, double Clearance);

/// <summary>
/// Lo que se etiqueta. Tramo (tubería, conducto, bandeja, tubo): punto medio, dirección unitaria del eje, largo y medio
/// grosor. Familia (o montante visto en planta): su centro y el rectángulo de su símbolo, con <paramref name="Length"/> = 0.
/// Ancho y alto de la etiqueta tal como se ve en la vista.
/// </summary>
public sealed record TagRequest(double X, double Y, double DirX, double DirY, double Length, double Half, Box2? Symbol,
                                double Width, double Height)
{
    public bool IsRun => Length > 0;
}

/// <summary>Dónde va el centro de la etiqueta, si lleva directriz y a qué separación de su elemento quedó.</summary>
public sealed record TagSpot(double X, double Y, bool Leader, double Distance);

/// <summary>
/// Busca sitio a cada etiqueta sin tapar nada de la escena (ver docs/ESPEC_ETIQUETADO_2026-12-14.md):
/// <list type="bullet">
/// <item>Tramos: paralela al eje, a un lado (primero arriba, o a la izquierda en tramos verticales), en el centro y si no
/// deslizándose a lo largo del tramo; si no cabe, cada vez más lejos.</item>
/// <item>Familias: alrededor del símbolo (derecha, arriba, izquierda, abajo y diagonales), cada vez más lejos.</item>
/// <item>Más allá de <see cref="TagRules.LeaderFrom"/> lleva directriz; más allá de <see cref="TagRules.MaxDistance"/>
/// no se coloca.</item>
/// </list>
/// Cada etiqueta colocada (y su directriz) pasa a ocupar sitio para las siguientes.
/// </summary>
public static class TagPlacer
{
    public static TagSpot? Place(TagScene scene, TagRequest r, TagRules rules)
    {
        foreach (var (x, y, distance) in Candidates(r, rules))
        {
            var box = Box2.Around(x, y, r.Width, r.Height);
            if (!scene.IsFree(box.Grow(rules.Clearance))) continue;
            bool leader = distance > rules.LeaderFrom + 1e-9;
            scene.AddBox(box);
            if (leader) scene.AddSegment(r.X, r.Y, x, y, 0);
            return new TagSpot(x, y, leader, distance);
        }
        return null;
    }

    /// <summary>Posiciones a probar, de la mejor a la peor, con la separación a su elemento.</summary>
    public static IEnumerable<(double X, double Y, double Distance)> Candidates(TagRequest r, TagRules rules)
    {
        int levels = (int)Math.Floor((rules.MaxDistance - rules.Gap) / Math.Max(rules.Step, 1e-9) + 1e-9);
        for (int k = 0; k <= levels; k++)
        {
            double gap = rules.Gap + k * rules.Step;
            foreach (var c in r.IsRun ? AlongRun(r, gap) : AroundSymbol(r, gap)) yield return (c.X, c.Y, gap);
        }
    }

    private static IEnumerable<(double X, double Y)> AlongRun(TagRequest r, double gap)
    {
        double dx = r.DirX, dy = r.DirY;
        // Normal hacia arriba (o hacia la izquierda si el tramo es vertical): el primer lado que se prueba.
        double nx = -dy, ny = dx;
        if (ny < -1e-9 || (Math.Abs(ny) <= 1e-9 && nx > 0)) { nx = -nx; ny = -ny; }
        double halfNormal = Math.Abs(nx) * r.Width / 2 + Math.Abs(ny) * r.Height / 2;
        double halfAxis = Math.Abs(dx) * r.Width / 2 + Math.Abs(dy) * r.Height / 2;
        double room = r.Length / 2 - halfAxis;
        var slides = new List<double> { 0 };
        foreach (double f in new[] { 0.2, 0.35, 0.45 })
        {
            double s = f * r.Length;
            if (s <= room + 1e-9) { slides.Add(s); slides.Add(-s); }
        }
        double d = r.Half + gap + halfNormal;
        foreach (double s in slides)
            foreach (int side in new[] { 1, -1 })
                yield return (r.X + dx * s + side * nx * d, r.Y + dy * s + side * ny * d);
    }

    private static IEnumerable<(double X, double Y)> AroundSymbol(TagRequest r, double gap)
    {
        var s = r.Symbol ?? Box2.Around(r.X, r.Y, 0, 0);
        double w = r.Width / 2, h = r.Height / 2, cx = s.CenterX, cy = s.CenterY;
        yield return (s.MaxX + gap + w, cy);                       // derecha
        yield return (cx, s.MaxY + gap + h);                       // arriba
        yield return (s.MinX - gap - w, cy);                       // izquierda
        yield return (cx, s.MinY - gap - h);                       // abajo
        yield return (s.MaxX + gap + w, s.MaxY + gap + h);         // diagonales
        yield return (s.MinX - gap - w, s.MaxY + gap + h);
        yield return (s.MinX - gap - w, s.MinY - gap - h);
        yield return (s.MaxX + gap + w, s.MinY - gap - h);
    }
}
