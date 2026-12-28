namespace CadMepRevit.Core;

/// <summary>
/// Una vivienda tipo colocada en el mapeado de planta: punto local del isométrico (mm, x y) → punto del mapeado (mm):
/// q = R(ángulo)·(x, ±y) + (Dx, Dy); con <see cref="Mirrored"/> se invierte la y antes de girar (vivienda en espejo).
/// </summary>
public sealed record FloorMatch(int View, string Title, bool Mirrored, double AngleDeg, double Dx, double Dy, double Score)
{
    public (double X, double Y) Apply(double x, double y)
    {
        if (Mirrored) y = -y;
        double a = AngleDeg * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a);
        return (c * x - s * y + Dx, s * x + c * y + Dy);
    }
    /// <summary>Centro de la vivienda en el mapeado (mm), para nombrarla en el informe.</summary>
    public (double X, double Y) Center { get; init; }
}

/// <summary>
/// Botón Mapeado: busca dónde va cada vivienda tipo (sus isométricos) dentro del mapeado de una planta entera, con la
/// instalación de la misma especialidad dibujada en planta. Se compara la red del isométrico vista en planta con la del
/// mapeado:
/// <list type="number">
/// <item>Giros: los del edificio (dirección dominante de las líneas del mapeado) y los de la red tipo, en sus cuatro
/// orientaciones, y lo mismo en espejo.</item>
/// <item>Desplazamientos candidatos: votos entre los extremos de los tramos tipo y los extremos de las líneas del mapeado.</item>
/// <item>Puntuación: parte de la red tipo (cada 100 mm) que cae sobre líneas del mapeado de la especialidad (a menos de
/// <see cref="ToleranceMm"/>, porque el mapeado dibuja los conductos a doble línea y la red tipo es su eje).</item>
/// <item>Cada sitio se queda con el tipo que mejor encaja; dos viviendas no pueden ocupar el mismo sitio.</item>
/// </list>
/// Todo en mm. No usa la rejilla de coordenadas del isométrico: las viviendas repetidas están en otros sitios.
/// </summary>
public static class FloorMapping
{
    /// <summary>Distancia máxima (mm) de un punto de la red tipo a una línea del mapeado para contar como encajado.</summary>
    public const double ToleranceMm = 150;

    /// <summary>
    /// Encaje desde el que una vivienda se da por segura. Entre <see cref="MinScore"/> y este valor se coloca, pero el informe
    /// pide revisarla (en los mapeados reales, las viviendas buenas encajan al 98–100 % y las dudosas entre el 80 y el 89 %).
    /// </summary>
    public const double SureScore = 0.9;

    /// <summary>
    /// ¿Es pequeña la red tipo (menos de 6 tramos o de 6 m en planta)? Una red así (un fancoil con cuatro conductos) encaja
    /// también dentro de la red mayor de otra vivienda, y el informe lo avisa.
    /// </summary>
    public static bool IsSmallNetwork(IsoView view, out int runs, out double lengthMm)
    {
        var horizontal = view.Pipes.Where(p => !p.IsVertical && p.Length > 1).ToList();
        runs = horizontal.Count;
        lengthMm = horizontal.Sum(p => p.Length) * view.UnitToMm;
        return runs < 6 || lengthMm < 6000;
    }
    /// <summary>Parte mínima de la red tipo que debe caer sobre el mapeado para colocarla.</summary>
    public const double MinScore = 0.8;
    /// <summary>
    /// Parte mínima de las verticales de la red tipo que deben caer en un círculo del mapeado. 0 = no se exige: los
    /// círculos del mapeado no son siempre bajadas (en fontanería son sobre todo símbolos de piezas) y descartaban viviendas
    /// bien encajadas. Las verticales sí se usan para proponer posiciones (votos).
    /// </summary>
    public const double MinVerticalScore = 0;
    /// <summary>Distancia máxima (mm) de una vertical de la red tipo a un círculo del mapeado.</summary>
    public const double VerticalToleranceMm = 300;
    private const double Cell = 50, Sample = 100, VoteCell = 250;

    /// <summary>Lo que se usa del mapeado (mm): líneas y círculos de la instalación, y muros.</summary>
    public sealed record Floor(List<(P3 A, P3 B)> Lines, List<(double X, double Y)> Circles, List<(P3 A, P3 B)> Walls);

    private static readonly System.Text.RegularExpressions.Regex WallLayer =
        new(@"WALL|MURO|TABIQ|PARED|FACHADA|CERRAMIENTO", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    /// <summary>Líneas y círculos (montantes, bajantes, bocas) del mapeado de la especialidad, y sus muros, en mm.</summary>
    public static Floor ReadFloor(CadDrawing floor, MepKind kind)
    {
        double k = DrawingUnits.ToMillimeters(floor.HeaderUnit ?? DrawingUnit.Milimetros);
        List<(P3, P3)> Pick(Func<string, bool> layer) => floor.Segments.Where(s => layer(s.Layer))
            .Select(s => (new P3(s.Start.X * k, s.Start.Y * k, 0), new P3(s.End.X * k, s.End.Y * k, 0)))
            .Where(s => s.Item1.DistanceTo(s.Item2) > 1).ToList();
        var circles = floor.Circles.Where(c => MepKinds.Suggest(c.Layer) == kind && c.Radius * k >= 20 && c.Radius * k <= 400)
            .Select(c => (c.Center.X * k, c.Center.Y * k)).ToList();
        return new Floor(Pick(l => MepKinds.Suggest(l) == kind), circles, Pick(l => WallLayer.IsMatch(l)));
    }

    // ------------------------------------------------------------------------------------------ electricidad

    private static readonly System.Text.RegularExpressions.Regex ElectricLayer =
        new(@"^E-|ELEC|ELÉC|LITE|ILUM|LUMIN|ALUMBR|DATA|DATOS|COMM|TELECO|TOMA|MECAN|ENCHUF|INTERRUP",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    /// <summary>
    /// Símbolos eléctricos del mapeado (tomas, mecanismos, luminarias, cuadro): grupos pequeños (hasta 800 mm) de líneas
    /// unidas en capas de electricidad, y círculos de esas capas; su centro en mm.
    /// </summary>
    public static List<(double X, double Y)> ElectricSymbols(CadDrawing floor)
    {
        double k = DrawingUnits.ToMillimeters(floor.HeaderUnit ?? DrawingUnit.Milimetros);
        var segs = floor.Segments.Where(s => ElectricLayer.IsMatch(s.Layer) && s.Start.DistanceTo(s.End) * k <= 800)
            .Select(s => (A: (X: s.Start.X * k, Y: s.Start.Y * k), B: (X: s.End.X * k, Y: s.End.Y * k))).ToList();
        var parent = Enumerable.Range(0, segs.Count).ToArray();
        int Find(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
        var ends = new PointIndex<int>(200);
        for (int i = 0; i < segs.Count; i++)
        {
            foreach (var p in new[] { segs[i].A, segs[i].B })
            {
                foreach (var (_, _, j) in ends.Near(p.X, p.Y, 20)) parent[Find(j)] = Find(i);
                ends.Add(p.X, p.Y, i);
            }
        }
        var result = new List<(double X, double Y)>();
        foreach (var g in Enumerable.Range(0, segs.Count).GroupBy(Find))
        {
            var pts = g.SelectMany(i => new[] { segs[i].A, segs[i].B }).ToList();
            double x0 = pts.Min(p => p.X), x1 = pts.Max(p => p.X), y0 = pts.Min(p => p.Y), y1 = pts.Max(p => p.Y);
            if (x1 - x0 > 800 || y1 - y0 > 800) continue;
            result.Add(((x0 + x1) / 2, (y0 + y1) / 2));
        }
        foreach (var c in floor.Circles.Where(c => ElectricLayer.IsMatch(c.Layer) && c.Radius * k <= 400))
            result.Add((c.Center.X * k, c.Center.Y * k));
        // Un mismo símbolo leído dos veces (líneas y círculo): uno.
        var unique = new List<(double X, double Y)>();
        var seen = new PointIndex<int>(500);
        foreach (var p in result)
        {
            if (seen.Near(p.X, p.Y, 150).Any()) continue;
            seen.Add(p.X, p.Y, 0);
            unique.Add(p);
        }
        return unique;
    }

    /// <summary>Distancia máxima (mm) de un punto eléctrico del isométrico al símbolo del mapeado.</summary>
    public const double DeviceToleranceMm = 400;
    /// <summary>
    /// Parte mínima de los puntos eléctricos sobre símbolos del mapeado (65 %): el isométrico sitúa cada punto por su
    /// vertical, que no cae al milímetro sobre el símbolo dibujado en la cara del muro. Con los mapeados reales, las viviendas
    /// buenas dan 69–70 % y las falsas 50–52 %.
    /// </summary>
    public const double MinDeviceScore = 0.65;

    /// <summary>
    /// Viviendas tipo de electricidad en el mapeado: los puntos del isométrico (tomas, mecanismos, luminarias, cuadro), en
    /// planta, sobre los símbolos eléctricos del mapeado. Giros del edificio (por sus muros) en 4 orientaciones y espejo;
    /// puntuación = parte de los puntos con un símbolo a menos de <see cref="DeviceToleranceMm"/>; comprobación inversa
    /// (los símbolos del mapeado dentro de la vivienda deben ser suyos, al menos la mitad); sin solapes.
    /// </summary>
    public static List<FloorMatch> FindDevices(List<(double X, double Y)> symbols, List<(P3 A, P3 B)> walls,
        IReadOnlyList<(string Title, List<(double X, double Y)> Points)> types, List<string> notes, double minScore = MinScore)
    {
        var result = new List<FloorMatch>();
        if (symbols.Count == 0) { notes.Add("El mapeado no tiene símbolos eléctricos (capas de electricidad)."); return result; }
        var index = new PointIndex<int>(1000);
        for (int i = 0; i < symbols.Count; i++) index.Add(symbols[i].X, symbols[i].Y, i);
        double floorAngle = walls.Count > 0 ? DominantAngle(walls) : 0;
        double Nearest(double x, double y)
        {
            double best = double.MaxValue;
            foreach (var (sx, sy, _) in index.Near(x, y, DeviceToleranceMm * 2)) best = Math.Min(best, Math.Sqrt((sx - x) * (sx - x) + (sy - y) * (sy - y)));
            return best;
        }
        var candidates = new List<(FloorMatch Match, List<(double X, double Y)> Points)>();
        for (int v = 0; v < types.Count; v++)
        {
            var pts = types[v].Points;
            if (pts.Count < 3) { notes.Add($"«{types[v].Title}»: menos de 3 puntos, no se puede buscar en planta."); continue; }
            foreach (bool mirrored in new[] { false, true })
                for (int q = 0; q < 4; q++)
                {
                    var probe = new FloorMatch(v, types[v].Title, mirrored, Normalize(floorAngle + 90 * q), 0, 0, 0);
                    var rp = pts.Select(p => probe.Apply(p.X, p.Y)).ToList();
                    var votes = new Dictionary<(long, long), int>();
                    foreach (var f in symbols)
                        foreach (var t in rp)
                        {
                            var key = ((long)Math.Floor((f.X - t.X) / VoteCell), (long)Math.Floor((f.Y - t.Y) / VoteCell));
                            votes[key] = votes.TryGetValue(key, out int n) ? n + 1 : 1;
                        }
                    int need = Math.Max(3, (int)(rp.Count * minScore * 0.5));
                    foreach (var (cell, _) in votes.Where(x => x.Value >= need).OrderByDescending(x => x.Value).Take(200))
                    {
                        double dx = (cell.Item1 + 0.5) * VoteCell, dy = (cell.Item2 + 0.5) * VoteCell;
                        double score = 0;
                        for (int pass = 0; pass < 4; pass++)
                        {
                            double reach = DeviceToleranceMm * (pass == 0 ? 2 : 1), sx = 0, sy = 0; int n = 0;
                            foreach (var p in rp)
                            {
                                double bx = 0, by = 0, best = reach;
                                foreach (var (fx, fy, _) in index.Near(p.X + dx, p.Y + dy, reach))
                                {
                                    double d = Math.Sqrt((fx - p.X - dx) * (fx - p.X - dx) + (fy - p.Y - dy) * (fy - p.Y - dy));
                                    if (d < best) { best = d; bx = fx - p.X - dx; by = fy - p.Y - dy; }
                                }
                                if (best < reach) { sx += bx; sy += by; n++; }
                            }
                            if (n == 0) break;
                            dx += sx / n; dy += sy / n;
                            score = rp.Count(p => Nearest(p.X + dx, p.Y + dy) <= DeviceToleranceMm) / (double)rp.Count;
                        }
                        if (score < minScore) continue;
                        var placed = rp.Select(p => (p.X + dx, p.Y + dy)).ToList();

                        double x0 = placed.Min(p => p.Item1), x1 = placed.Max(p => p.Item1), y0 = placed.Min(p => p.Item2), y1 = placed.Max(p => p.Item2);
                        var inside = index.InBox(x0, y0, x1, y1).ToList();
                        int mine = inside.Count(s => placed.Any(p => Math.Abs(p.Item1 - s.X) <= DeviceToleranceMm && Math.Abs(p.Item2 - s.Y) <= DeviceToleranceMm));
                        if (inside.Count > 0 && mine < MinExplained * inside.Count) continue;
                        candidates.Add((probe with { Dx = dx, Dy = dy, Score = score,
                            Center = (placed.Average(p => p.Item1), placed.Average(p => p.Item2)) }, placed));
                    }
                }
        }
        var taken = new PointIndex<int>(DeviceToleranceMm * 4);
        foreach (var (match, points) in candidates.OrderByDescending(c => Math.Round(c.Match.Score, 3)).ThenByDescending(c => c.Points.Count))
        {
            if (points.Count(p => taken.Near(p.X, p.Y, DeviceToleranceMm).Any()) > MaxOverlap * points.Count) continue;
            result.Add(match);
            foreach (var p in points) taken.Add(p.X, p.Y, 0);
        }
        return result.OrderBy(m => m.Center.Y).ThenBy(m => m.Center.X).ToList();
    }

    /// <summary>Puntos verticales de la red tipo en planta (mm, local): bajantes, montantes, bajadas a bocas y aparatos.</summary>
    public static List<(double X, double Y)> TypeVerticals(IsoView view) =>
        view.Pipes.Where(p => p.IsVertical).Select(p => (p.Start.X, p.Start.Y))
            .Concat(view.Stacks.Select(s => (s.Point.X, s.Point.Y)))
            .Concat(view.Terminals.Select(t => (t.Center.X, t.Center.Y)))
            .Aggregate(new List<(double X, double Y)>(), (list, p) =>
            {
                if (!list.Any(q => Math.Abs(q.X - p.Item1) < 50 && Math.Abs(q.Y - p.Item2) < 50)) list.Add(p);
                return list;
            });

    /// <summary>
    /// La red tipo en planta (mm, local): tramos no verticales de su instalación (sin el agua del fancoil, que el mapeado
    /// de climatización dibuja en otra capa).
    /// </summary>
    public static List<(P3 A, P3 B)> TypeLines(IsoView view) =>
        view.Pipes.Where(p => !p.IsVertical && p.Length > 1)
            .Select(p => (new P3(p.Start.X, p.Start.Y, 0), new P3(p.End.X, p.End.Y, 0))).ToList();

    public static List<FloorMatch> Find(Floor floor, IReadOnlyList<IsoView> types, List<string> notes, double minScore = MinScore, double minVerticalScore = MinVerticalScore)
    {
        var result = new List<FloorMatch>();
        var floorLines = floor.Lines;
        if (floorLines.Count == 0) { notes.Add("El mapeado no tiene líneas de esta instalación."); return result; }
        var grid = new DistanceGrid(floorLines, 2000);
        var exact = new SegmentIndex<(P3 A, P3 B)>(1000, SnapMm);
        // Muestras de las líneas del mapeado (cada 200 mm), numeradas: comprobación inversa y qué líneas explica cada vivienda.
        var floorSamples = new PointIndex<int>(1000);
        int sampleId = 0;
        foreach (var (a, b) in floorLines)
        {
            int n = Math.Max(1, (int)Math.Ceiling(a.DistanceTo(b) / 200));
            for (int i = 0; i < n; i++) floorSamples.Add(a.X + (b.X - a.X) * (i + 0.5) / n, a.Y + (b.Y - a.Y) * (i + 0.5) / n, sampleId++);
        }
        foreach (var l in floorLines) exact.Add((l.A.X, l.A.Y), (l.B.X, l.B.Y), l);
        var circleIndex = new PointIndex<int>(1000);
        foreach (var c in floor.Circles) circleIndex.Add(c.X, c.Y, 0);
        double floorAngle = DominantAngle(floorLines);
        // Votos: extremos de tramos sobre extremos de líneas, y verticales sobre círculos (valen el doble: son pocos y precisos).
        var ends = floorLines.SelectMany(l => new[] { (l.A.X, l.A.Y), (l.B.X, l.B.Y) })
            .Select(p => (X: Math.Round(p.Item1 / 10) * 10, Y: Math.Round(p.Item2 / 10) * 10)).Distinct().ToList();

        var candidates = new List<(FloorMatch Match, List<(double X, double Y)> Points, List<int> Lines)>();
        for (int v = 0; v < types.Count; v++)
        {
            var lines = TypeLines(types[v]);
            if (lines.Count == 0) { notes.Add($"«{types[v].Title}»: sin tramos horizontales, no se puede buscar en planta."); continue; }
            var (samples, halves, normals, weights) = SamplesWithTolerance(types[v]);
            var verticals = TypeVerticals(types[v]);
            var keys = lines.SelectMany(l => new[] { (l.A.X, l.A.Y), (l.B.X, l.B.Y) }).Distinct().ToList();
            double typeAngle = DominantAngle(lines);
            foreach (bool mirrored in new[] { false, true })
            {
                double baseAngle = floorAngle - (mirrored ? -typeAngle : typeAngle);
                for (int q = 0; q < 4; q++)
                {
                    double angle = Normalize(baseAngle + 90 * q);
                    var probe = new FloorMatch(v, types[v].Title, mirrored, angle, 0, 0, 0);
                    var rk = keys.Select(p => probe.Apply(p.X, p.Y)).ToList();
                    var rs = samples.Select(p => probe.Apply(p.X, p.Y)).ToList();
                    // Caras de cada conducto ancho, giradas con la vivienda: desplazamiento del eje a una cara.
                    var tolerances = samples.Select((p, i) =>
                    {
                        var a = probe.Apply(p.X, p.Y);
                        var e = probe.Apply(p.X + normals[i].X * halves[i], p.Y + normals[i].Y * halves[i]);
                        return new Probe(halves[i], e.X - a.X, e.Y - a.Y, weights[i]);
                    }).ToList();
                    var rv = verticals.Select(p => probe.Apply(p.X, p.Y)).ToList();
                    // Votos: cada extremo tipo sobre cada extremo del mapeado.
                    var votes = new Dictionary<(long, long), int>();
                    void Vote(IEnumerable<(double X, double Y)> floorPoints, List<(double X, double Y)> typePoints, int weight)
                    {
                        foreach (var f in floorPoints)
                            foreach (var t in typePoints)
                            {
                                var key = ((long)Math.Floor((f.X - t.X) / VoteCell), (long)Math.Floor((f.Y - t.Y) / VoteCell));
                                votes[key] = votes.TryGetValue(key, out int n) ? n + weight : weight;
                            }
                    }
                    Vote(ends, rk, 1);
                    Vote(floor.Circles, rv, 2);
                    const int need = 2;
                    foreach (var (cell, _) in votes.Where(x => x.Value >= need).OrderByDescending(x => x.Value).Take(400))
                    {
                        var (dx, dy, score) = Refine(grid, rs, tolerances, (cell.Item1 + 0.5) * VoteCell, (cell.Item2 + 0.5) * VoteCell);
                        if (score < minScore) continue;
                        // Ajuste fino: los tramos estrechos por su eje; los conductos anchos por sus dos caras.
                        var snapPoints = new List<(double X, double Y)>();
                        for (int i = 0; i < rs.Count; i++)
                        {
                            var pr = tolerances[i];
                            if (pr.Half < WideHalfMm) snapPoints.Add(rs[i]);
                            else { snapPoints.Add((rs[i].X + pr.Ex, rs[i].Y + pr.Ey)); snapPoints.Add((rs[i].X - pr.Ex, rs[i].Y - pr.Ey)); }
                        }
                        (dx, dy) = Snap(exact, snapPoints, dx, dy);
                        // Las verticales de la red tipo (bajantes, montantes, bocas) deben estar dibujadas en el mapeado.
                        if (floor.Circles.Count > 0 && rv.Count > 0)
                        {
                            double hit = rv.Count(p => circleIndex.Near(p.X + dx, p.Y + dy, VerticalToleranceMm).Any()) / (double)rv.Count;
                            if (hit < minVerticalScore) continue;
                        }
                        var placed = rs.Select(p => (p.X + dx, p.Y + dy)).ToList();
                        // Al revés: lo dibujado en el mapeado junto a la vivienda debe estar en la red tipo.
                        var mine = new List<int>();
                        double explained = Explained(floorSamples, placed, tolerances, mine);
                        if (explained < MinExplained) continue;

                        candidates.Add((probe with { Dx = dx, Dy = dy, Score = score,
                            Center = (placed.Average(p => p.Item1), placed.Average(p => p.Item2)) }, placed, mine));
                    }
                }
            }
        }
        // El mejor primero; un sitio ya ocupado (la mitad de la red cae sobre otra ya colocada) se descarta. A igual
        // puntuación gana la red tipo más larga (la que explica más líneas del mapeado).
        // Además, la misma red tipo girada o desplazada dentro de una vivienda ya colocada no coincide punto a punto con ella,
        // pero cae sobre las mismas líneas dibujadas y encaja peor (en climatización, una red pequeña de cuatro conductos
        // encajaba girada 180° sobre la misma vivienda al 86 %, con la buena al 100 %): se descarta si más de
        // MaxClaimed de sus líneas ya las explica una vivienda que encaja claramente mejor. Dos viviendas vecinas en espejo,
        // espalda con espalda, comparten muchas líneas (los conductos junto al muro común) pero encajan igual de bien: se
        // quedan las dos.
        var taken = new PointIndex<int>(ToleranceMm * 4);
        var claimed = new Dictionary<int, double>();
        foreach (var (match, points, lines) in candidates.OrderByDescending(c => Math.Round(c.Match.Score, 3)).ThenByDescending(c => c.Points.Count))
        {
            int overlap = points.Count(p => taken.Near(p.X, p.Y, ToleranceMm).Any());
            if (overlap > MaxOverlap * points.Count) continue;
            int reused = lines.Count(id => claimed.TryGetValue(id, out double s) && s >= match.Score + ClearlyBetter);
            if (lines.Count > 0 && reused > MaxClaimed * lines.Count) continue;
            result.Add(match);
            foreach (var p in points) taken.Add(p.X, p.Y, 0);
            foreach (int id in lines)
                if (!claimed.TryGetValue(id, out double s) || s < match.Score) claimed[id] = match.Score;
        }
        return result.OrderBy(m => m.Center.Y).ThenBy(m => m.Center.X).ToList();
    }

    /// <summary>
    /// Zonas del mapeado con red dibujada que no explica ninguna vivienda colocada (viviendas sin tipo que encaje): centro
    /// (mm) y longitud de red (mm), las mayores primero. Solo trozos de 2 m o más, en todos los bloques del mapeado.
    /// </summary>
    public static List<(double X, double Y, double LengthMm)> Uncovered(Floor floor, IReadOnlyList<FloorMatch> matches, IReadOnlyList<IsoView> types)
    {
        const double Step = 200, Reach = 600, Cluster = 1000;
        var placed = new PointIndex<int>(Reach * 2);
        foreach (var m in matches)
            foreach (var p in SamplePoints(TypeLines(types[m.View])))
            {
                var q = m.Apply(p.X, p.Y);
                placed.Add(q.X, q.Y, 0);
            }
        var cells = new Dictionary<(long, long), double>();
        foreach (var (a, b) in floor.Lines)
        {
            int n = Math.Max(1, (int)Math.Ceiling(a.DistanceTo(b) / Step));
            double piece = a.DistanceTo(b) / n;
            for (int i = 0; i < n; i++)
            {
                double x = a.X + (b.X - a.X) * (i + 0.5) / n, y = a.Y + (b.Y - a.Y) * (i + 0.5) / n;
                if (placed.Near(x, y, Reach).Any()) continue;
                var key = ((long)Math.Floor(x / Cluster), (long)Math.Floor(y / Cluster));
                cells[key] = cells.TryGetValue(key, out double l) ? l + piece : piece;
            }
        }
        var result = new List<(double, double, double)>();
        var seen = new HashSet<(long, long)>();
        foreach (var start in cells.Keys)
        {
            if (!seen.Add(start)) continue;
            var stack = new Stack<(long, long)>(new[] { start });
            double length = 0, sx = 0, sy = 0;
            while (stack.Count > 0)
            {
                var c = stack.Pop();
                double l = cells[c];
                length += l; sx += (c.Item1 + 0.5) * Cluster * l; sy += (c.Item2 + 0.5) * Cluster * l;
                for (int i = -1; i <= 1; i++)
                    for (int j = -1; j <= 1; j++)
                    {
                        var nb = (c.Item1 + i, c.Item2 + j);
                        if (cells.ContainsKey(nb) && seen.Add(nb)) stack.Push(nb);
                    }
            }
            if (length < 2000) continue;
            var center = (sx / length, sy / length);
            result.Add((center.Item1, center.Item2, length));
        }
        return result.OrderByDescending(r => r.Item3).ToList();
    }

    /// <summary>Lo que se comprueba en un punto de la red tipo: medio ancho de su tramo y desplazamiento del eje a una cara.</summary>
    private readonly record struct Probe(double Half, double Ex, double Ey, double Weight);

    /// <summary>Medio ancho (mm) desde el que un tramo se comprueba por sus dos caras (conductos anchos).</summary>
    private const double WideHalfMm = 150, FaceToleranceMm = 120;

    /// <summary>
    /// Puntos de la red tipo en planta cada 100 mm, con el medio ancho y la normal en planta de su tramo (para buscar sus
    /// dos caras en el mapeado si es un conducto ancho).
    /// </summary>
    private static (List<(double X, double Y)> Points, List<double> Halves, List<(double X, double Y)> Normals, List<double> Weights)
        SamplesWithTolerance(IsoView view)
    {
        var weights = new List<double>();
        var pts = new List<(double, double)>();
        var half = new List<double>();
        var normals = new List<(double, double)>();
        foreach (var p in view.Pipes.Where(p => !p.IsVertical && p.Length > 1))
        {
            double h = (p.DiameterMm ?? 0) / 2;
            double vx = p.End.X - p.Start.X, vy = p.End.Y - p.Start.Y, len = Math.Sqrt(vx * vx + vy * vy);
            var n = len < 1e-6 ? (0.0, 0.0) : (-vy / len, vx / len);
            var one = SamplePoints(new List<(P3 A, P3 B)> { (p.Start, p.End) });
            pts.AddRange(one);
            half.AddRange(one.Select(_ => h));
            normals.AddRange(one.Select(_ => n));
            // Cada tramo pesa lo mismo, sea largo o corto: los ramales cortos (lo que distingue una vivienda) cuentan tanto
            // como el colector largo, que encaja a lo largo de cualquier tubería del pasillo.
            weights.AddRange(one.Select(_ => 1.0 / one.Count));
        }
        double total = weights.Sum();
        if (total > 0) for (int i = 0; i < weights.Count; i++) weights[i] /= total;
        return (pts, half, normals, weights);
    }

    private const double SnapMm = 100;

    /// <summary>Parte máxima de una vivienda que puede caer sobre otra ya colocada (más es el mismo sitio).</summary>
    public const double MaxOverlap = 0.15;

    /// <summary>
    /// Parte máxima de las líneas del mapeado que explica una vivienda y que ya explica otra colocada antes (mejor
    /// puntuada). Más es la misma vivienda encajada otra vez, girada o desplazada.
    /// </summary>
    public const double MaxClaimed = 0.35;

    /// <summary>
    /// Diferencia de puntuación desde la que una vivienda encaja «claramente mejor» que otra que se le superpone (las
    /// copias repetidas de los mapeados reales encajaban entre 4 y 20 puntos peor que la buena).
    /// </summary>
    public const double ClearlyBetter = 0.025;

    /// <summary>Parte mínima de lo dibujado en el mapeado junto a la vivienda (a menos de 300 mm de su red) que su red explica.</summary>
    public const double MinExplained = 0.5;

    /// <summary>
    /// Comprobación inversa: de las líneas del mapeado a menos de 300 mm + medio ancho de la red tipo colocada, qué parte
    /// está sobre ella (a menos de la tolerancia). Si la red tipo no es la de esa vivienda, el mapeado tiene allí tramos,
    /// rejillas o equipos que la red tipo no explica, aunque la mayoría de sus tramos caigan cerca de alguna línea.
    /// </summary>
    private static double Explained(PointIndex<int> floorSamples, List<(double X, double Y)> placed, List<Probe> probes, List<int>? mine = null)
    {
        var near = new PointIndex<int>(1000);
        double reach = 0;
        for (int i = 0; i < placed.Count; i++)
        {
            near.Add(placed[i].X, placed[i].Y, i);
            reach = Math.Max(reach, probes[i].Half);
        }
        double inner = Math.Max(ToleranceMm, reach + 100), outer = inner + 300;
        double minX = placed.Min(p => p.X) - outer, maxX = placed.Max(p => p.X) + outer;
        double minY = placed.Min(p => p.Y) - outer, maxY = placed.Max(p => p.Y) + outer;
        int total = 0, ok = 0;
        foreach (var (fx, fy, id) in floorSamples.InBox(minX, minY, maxX, maxY))
        {
            double best = double.MaxValue; int bi = -1;
            foreach (var (_, _, i) in near.Near(fx, fy, outer))
            {
                double d = Math.Sqrt((placed[i].X - fx) * (placed[i].X - fx) + (placed[i].Y - fy) * (placed[i].Y - fy));
                if (d < best) { best = d; bi = i; }
            }
            if (bi < 0) continue;
            total++;
            if (best > Math.Max(ToleranceMm, probes[bi].Half + 100)) continue;
            ok++;
            mine?.Add(id);
        }
        return total == 0 ? 1 : (double)ok / total;
    }

    /// <summary>
    /// Ajuste fino sobre las líneas reales: los puntos de la red tipo a menos de 100 mm de una línea del mapeado (dibujo a
    /// una línea) se llevan a ella con la mediana de sus desplazamientos. En conductos a doble línea el eje queda lejos de
    /// las caras y no se mueve.
    /// </summary>
    private static (double Dx, double Dy) Snap(SegmentIndex<(P3 A, P3 B)> lines, List<(double X, double Y)> pts, double dx, double dy)
    {
        // Mínimos cuadrados punto-recta: cada punto empuja solo en la normal de su línea (en un tramo horizontal, solo en y).
        for (int pass = 0; pass < 3; pass++)
        {
            double axx = 0, axy = 0, ayy = 0, bx = 0, by = 0; int used = 0;
            foreach (var p in pts)
            {
                double x = p.X + dx, y = p.Y + dy, best = SnapMm, nx = 0, ny = 0, off = 0;
                foreach (var (a, b) in lines.At(x, y))
                {
                    double vx = b.X - a.X, vy = b.Y - a.Y, len2 = vx * vx + vy * vy;
                    if (len2 < 1) continue;
                    double t = Math.Clamp(((x - a.X) * vx + (y - a.Y) * vy) / len2, 0, 1);
                    double qx = a.X + t * vx - x, qy = a.Y + t * vy - y, d = Math.Sqrt(qx * qx + qy * qy);
                    if (d >= best) continue;
                    best = d;
                    double len = Math.Sqrt(len2);
                    nx = -vy / len; ny = vx / len;
                    off = nx * qx + ny * qy;
                }
                if (best >= SnapMm) continue;
                used++;
                axx += nx * nx; axy += nx * ny; ayy += ny * ny; bx += nx * off; by += ny * off;
            }
            double det = axx * ayy - axy * axy;
            if (used < pts.Count / 2 || Math.Abs(det) < 1e-6 * used * used) break;
            double mx = (ayy * bx - axy * by) / det, my = (axx * by - axy * bx) / det;
            dx += mx; dy += my;
            if (Math.Abs(mx) < 0.5 && Math.Abs(my) < 0.5) break;
        }
        return (dx, dy);
    }

    private static (double Dx, double Dy, double Score) Refine(DistanceGrid grid, List<(double X, double Y)> pts, List<Probe> tols, double dx, double dy)
    {
        double best = grid.Score(pts, tols, dx, dy);
        foreach (double step in new[] { 100.0, 50, 25, 10 })
        {
            bool moved = true;
            while (moved)
            {
                moved = false;
                foreach (var (sx, sy) in new[] { (step, 0.0), (-step, 0.0), (0.0, step), (0.0, -step) })
                {
                    double s = grid.Score(pts, tols, dx + sx, dy + sy);
                    if (s > best + 1e-9) { best = s; dx += sx; dy += sy; moved = true; }
                }
            }
        }
        // Centrado: entre las posiciones con la misma puntuación, la del medio (el eje entre las dos líneas del conducto).
        double Span(double ux, double uy)
        {
            double lo = 0, hi = 0;
            while (lo < ToleranceMm && grid.Score(pts, tols, dx - (lo + 10) * ux, dy - (lo + 10) * uy) >= best - 1e-9) lo += 10;
            while (hi < ToleranceMm && grid.Score(pts, tols, dx + (hi + 10) * ux, dy + (hi + 10) * uy) >= best - 1e-9) hi += 10;
            return (hi - lo) / 2;
        }
        double cx = Span(1, 0); dx += cx;
        double cy = Span(0, 1); dy += cy;
        return (dx, dy, best);
    }

    private static List<(double X, double Y)> SamplePoints(List<(P3 A, P3 B)> lines)
    {
        var list = new List<(double, double)>();
        foreach (var (a, b) in lines)
        {
            int n = Math.Max(1, (int)Math.Ceiling(a.DistanceTo(b) / Sample));
            for (int i = 0; i <= n; i++) list.Add((a.X + (b.X - a.X) * i / n, a.Y + (b.Y - a.Y) * i / n));
        }
        return list;
    }

    /// <summary>Dirección dominante (0–90°) de unas líneas, por longitud.</summary>
    private static double DominantAngle(IEnumerable<(P3 A, P3 B)> lines)
    {
        var bins = new double[180];
        foreach (var (a, b) in lines)
        {
            double len = a.DistanceTo(b);
            double deg = (Math.Atan2(b.Y - a.Y, b.X - a.X) * 180 / Math.PI % 90 + 90) % 90;
            bins[(int)(deg * 2) % 180] += len;
        }
        int best = Array.IndexOf(bins, bins.Max());
        return best / 2.0;
    }

    private static double Normalize(double deg) => (deg % 360 + 360) % 360;

    /// <summary>
    /// Distancia (mm) de cada punto de la zona del mapeado a la línea más cercana, en una rejilla (transformada de distancia
    /// de dos pasadas). Fuera de la zona, infinita.
    /// </summary>
    private sealed class DistanceGrid
    {
        private readonly double _x0, _y0, _cell;
        private readonly int _w, _h;
        private readonly float[] _d;
        public DistanceGrid(IReadOnlyList<(P3 A, P3 B)> lines, double margin)
        {
            double minX = lines.Min(l => Math.Min(l.A.X, l.B.X)) - margin, maxX = lines.Max(l => Math.Max(l.A.X, l.B.X)) + margin;
            double minY = lines.Min(l => Math.Min(l.A.Y, l.B.Y)) - margin, maxY = lines.Max(l => Math.Max(l.A.Y, l.B.Y)) + margin;
            _cell = Math.Max(Cell, Math.Sqrt((maxX - minX) * (maxY - minY) / 8e6));
            _x0 = minX; _y0 = minY;
            _w = (int)Math.Ceiling((maxX - minX) / _cell) + 1; _h = (int)Math.Ceiling((maxY - minY) / _cell) + 1;
            _d = new float[_w * _h];
            for (int i = 0; i < _d.Length; i++) _d[i] = float.MaxValue;
            foreach (var (a, b) in lines)
            {
                int n = Math.Max(1, (int)Math.Ceiling(a.DistanceTo(b) / (_cell / 2)));
                for (int i = 0; i <= n; i++)
                {
                    int cx = (int)((a.X + (b.X - a.X) * i / n - _x0) / _cell), cy = (int)((a.Y + (b.Y - a.Y) * i / n - _y0) / _cell);
                    _d[cy * _w + cx] = 0;
                }
            }
            const float D1 = 1f, D2 = 1.4142f;
            for (int y = 0; y < _h; y++)
                for (int x = 0; x < _w; x++)
                {
                    int i = y * _w + x; float v = _d[i];
                    if (x > 0) v = Math.Min(v, _d[i - 1] + D1);
                    if (y > 0) { v = Math.Min(v, _d[i - _w] + D1); if (x > 0) v = Math.Min(v, _d[i - _w - 1] + D2); if (x < _w - 1) v = Math.Min(v, _d[i - _w + 1] + D2); }
                    _d[i] = v;
                }
            for (int y = _h - 1; y >= 0; y--)
                for (int x = _w - 1; x >= 0; x--)
                {
                    int i = y * _w + x; float v = _d[i];
                    if (x < _w - 1) v = Math.Min(v, _d[i + 1] + D1);
                    if (y < _h - 1) { v = Math.Min(v, _d[i + _w] + D1); if (x < _w - 1) v = Math.Min(v, _d[i + _w + 1] + D2); if (x > 0) v = Math.Min(v, _d[i + _w - 1] + D2); }
                    _d[i] = v;
                }
        }
        /// <summary>Distancia (mm) a la línea más cercana; infinita fuera de la zona.</summary>
        public double At(double x, double y)
        {
            int cx = (int)Math.Floor((x - _x0) / _cell), cy = (int)Math.Floor((y - _y0) / _cell);
            if (cx < 0 || cy < 0 || cx >= _w || cy >= _h) return double.PositiveInfinity;
            float v = _d[cy * _w + cx];
            return v == float.MaxValue ? double.PositiveInfinity : v * _cell;
        }
        public bool Near(List<(double X, double Y)> pts, double mm) => At(pts.Average(p => p.X), pts.Average(p => p.Y)) <= mm;
        /// <summary>
        /// Parte de los puntos encajados: un tramo estrecho, con una línea a menos de la tolerancia; un conducto ancho, con su
        /// eje dibujado (a una línea) o con sus dos caras dibujadas donde van (a doble línea).
        /// </summary>
        public double Score(List<(double X, double Y)> pts, List<Probe> probes, double dx, double dy)
        {
            double hit = 0;
            for (int i = 0; i < pts.Count; i++)
            {
                double x = pts[i].X + dx, y = pts[i].Y + dy, d = At(x, y);
                var pr = probes[i];
                bool ok = pr.Half < WideHalfMm
                    ? d <= ToleranceMm
                    : d <= WideHalfMm || (At(x + pr.Ex, y + pr.Ey) <= FaceToleranceMm && At(x - pr.Ex, y - pr.Ey) <= FaceToleranceMm);
                if (ok) hit += pr.Weight;
            }
            return hit;
        }
    }
}

public sealed partial class IsoView
{
    /// <summary>
    /// La misma red en espejo (y → −y): una vivienda simétrica de la tipo. Las alturas, diámetros y rótulos no cambian.
    /// </summary>
    public IsoView Mirrored(string? title = null)
    {
        static P3 M(P3 p) => new(p.X, -p.Y, p.Z);
        var v = new IsoView
        {
            Title = title ?? Title, Layer = Layer, Kind = Kind, Gravity = Gravity, BoxDrawn = BoxDrawn, Material = Material,
            Grid = null, UnitToMm = UnitToMm, SeveralServices = SeveralServices
        };
        v.Pipes.AddRange(Pipes.Select(p => p with { Start = M(p.Start), End = M(p.End) }));
        v.Water.AddRange(Water.Select(p => p with { Start = M(p.Start), End = M(p.End) }));
        v.Fixtures.AddRange(Fixtures.Select(f => f with { Point = M(f.Point) }));
        v.Stacks.AddRange(Stacks.Select(s => s with { Point = M(s.Point) }));
        v.Parts.AddRange(Parts.Select(p => p with { Anchor = M(p.Anchor) }));
        v.Valves.AddRange(Valves.Select(x => x with { Point = M(x.Point), Axis = M(x.Axis) }));
        v.Equipment.AddRange(Equipment.Select(e => e with { Base = M(e.Base) }));
        v.Terminals.AddRange(Terminals.Select(t => t with { Center = M(t.Center), Normal = M(t.Normal) }));
        v.Boxes.AddRange(Boxes.Select(b => b with
        {
            Min = new P3(b.Min.X, -b.Max.Y, b.Min.Z), Max = new P3(b.Max.X, -b.Min.Y, b.Max.Z), Normal = b.Normal is { } n ? M(n) : null
        }));
        v.Traps.AddRange(Traps.Select(t => t with { Point = M(t.Point) }));
        v.Notes.AddRange(Notes);
        v.Assumed.AddRange(Assumed);
        return v;
    }

    /// <summary>Copia con otro título (la misma red en otra vivienda).</summary>
    public IsoView Renamed(string title)
    {
        var v = Mirrored(title);
        return v.Mirrored(title);
    }
}
