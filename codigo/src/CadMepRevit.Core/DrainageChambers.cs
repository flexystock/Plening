using System.Globalization;
using System.Text.RegularExpressions;

namespace CadMepRevit.Core;

/// <summary>
/// Arquetas, sumideros y pozos de saneamiento (decisiones del usuario del 15-12-2026):
/// <list type="bullet">
/// <item>Una arqueta corta la red: los tubos que llegan acaban en su pared y los que salen empiezan en ella; dentro no
/// hay codo ni te (<see cref="CutNetwork"/>).</item>
/// <item>Su profundidad, si el plano no la escribe, va de la tapa hasta 10 cm por debajo del tubo más bajo que llega o
/// sale (SUPUESTA).</item>
/// <item>Un sumidero dentro de una arqueta se modelan los dos; los tubos acaban en la pared de la mayor.</item>
/// <item>Un texto «Arqueta», «Sumidero», «Pozo»… (con medida «40x40» o sin ella) junto a un cuadrado o círculo dibujado
/// sin bloque crea una arqueta (<see cref="AddFromTexts"/>).</item>
/// </list>
/// Vale para planos de cualquier oficina: se reconoce por las palabras (y sus derivadas), no por capas ni nombres fijos.
/// </summary>
public static class DrainageChambers
{
    /// <summary>Holgura (mm) por debajo del tubo más bajo hasta el fondo de la arqueta.</summary>
    public const double BottomClearanceMm = 100;
    /// <summary>Profundidad mínima (mm) de una arqueta calculada por sus tubos.</summary>
    public const double MinDepthMm = 300;
    /// <summary>Distancia máxima (mm) entre un texto de arqueta y el dibujo al que se refiere.</summary>
    public const double TextReachMm = 1500;
    public const double MinSizeMm = 150, MaxSizeMm = 2500;
    /// <summary>Prefijo de los bloques creados desde un texto.</summary>
    public const string TextBlockPrefix = "ARQUETA DIBUJADA";

    /// <summary>Bloque de arqueta, sumidero o pozo de saneamiento.</summary>
    public static bool IsChamber(CadBlockRef b) => b.Role == BlockRole.Sanitario && BlockNames.IsDrainageChamber(b.BlockName);

    // ------------------------------------------------------------------------------------------ contornos dibujados

    /// <summary>
    /// Quita de la red los trozos de línea que caen enteros dentro de una arqueta (su contorno dibujado en la capa de la
    /// tubería, la rejilla de un sumidero…): no son tubo. Unidades del dibujo. Devuelve cuántos se quitan.
    /// </summary>
    public static int RemoveOutlines(List<CadSegment> input, IReadOnlyList<Footprint> chambers, double tolUnits)
    {
        if (chambers.Count == 0) return 0;
        return input.RemoveAll(s => chambers.Any(f =>
        {
            double m = Math.Max(tolUnits, 0.03 * Math.Max(f.SizeX, f.SizeY));
            return f.Contains(s.Start.X, s.Start.Y, m) && f.Contains(s.End.X, s.End.Y, m);
        }));
    }

    // ------------------------------------------------------------------------------------------ cortar la red

    public sealed record CutResult(int JunctionsRemoved, int EndsTrimmed, int PassThrough, Dictionary<int, double> LowestBottomMm);

    /// <summary>
    /// Corta la red en cada arqueta (huellas en mm, ya colocadas): quita los encuentros de dentro y recorta hasta la pared
    /// cada tubo que acaba dentro, conservando su cota (la de la solución de pendientes en ese punto). Los tramos
    /// conservan su índice. Las verticales (bajantes) no se recortan. Si dos arquetas se solapan (sumidero dentro de
    /// arqueta), manda la mayor. Devuelve también, por arqueta, la cota (mm sobre el nivel) del fondo del tubo más bajo.
    /// </summary>
    public static CutResult CutNetwork(NetworkResult net, SlopeSolution? slopes, IReadOnlyList<Footprint> chambers,
        Func<NetSegment, double> outerDiameterMm, Func<string, bool> isPipeLayer, double tolMm)
    {
        var lowest = new Dictionary<int, double>();
        if (chambers.Count == 0) return new CutResult(0, 0, 0, lowest);
        // La mayor de las que se solapan es la que corta.
        var order = Enumerable.Range(0, chambers.Count).OrderByDescending(i => chambers[i].SizeX * chambers[i].SizeY).ToList();
        int Owner(P3 p)
        {
            foreach (int i in order)
                if (chambers[i].Contains(p.X, p.Y, tolMm)) return i;
            return -1;
        }
        int removed = net.Junctions.RemoveAll(j => isPipeLayer(j.Layer) && Owner(j.Point) >= 0);
        // Extremos que llegan a algún encuentro (los demás están sueltos).
        var joined = net.Junctions.SelectMany(j => j.Ends).ToHashSet();
        int trimmed = 0, through = 0;
        foreach (var s in net.Segments)
        {
            if (!isPipeLayer(s.Layer)) continue;
            double dxy = Math.Sqrt(Math.Pow(s.End.X - s.Start.X, 2) + Math.Pow(s.End.Y - s.Start.Y, 2));
            int a = Owner(s.Start), b = Owner(s.End);
            if (dxy < 1)
            {
                // Vertical (bajante): no se recorta; su pie cuenta para la profundidad.
                foreach (int c in new[] { a, b }.Where(c => c >= 0).Distinct())
                    Lowest(c, Math.Min(Z(s, true), Z(s, false)) - outerDiameterMm(s) / 2);
                continue;
            }
            // Entero dentro de una arqueta: lo que queda dentro no se toca.
            if (a >= 0 && a == b) continue;
            if (a < 0 && b < 0 && order.Any(i => Clip(chambers[i], s.Start, s.End, out double t0, out double t1) && t1 - t0 > 1e-6 && t0 > 0 && t1 < 1))
                through++;
            double r = outerDiameterMm(s) / 2;
            var orig = (Start: s.Start, End: s.End, Z0: Z(s, true), Z1: Z(s, false));
            foreach (bool atStart in new[] { true, false })
            {
                int inside = atStart ? a : b;
                // Un extremo suelto que acaba poco antes de una arqueta y apunta a ella también llega a su pared.
                if (inside < 0 && joined.Contains((s.Index, atStart))) continue;
                var far = atStart ? orig.End : orig.Start;
                var end = atStart ? orig.Start : orig.End;
                double zFar = atStart ? orig.Z1 : orig.Z0, zEnd = atStart ? orig.Z0 : orig.Z1;
                double len = far.DistanceTo(end);
                if (len < 1) continue;
                var dir = (end - far) * (1 / len);
                double reach = Math.Max(MaxGapToChamberMm, 3 * 2 * r);
                // Pared: la primera que corta el rayo desde el otro extremo (la de su arqueta, o la más cercana por delante).
                int chamber = -1; double wallAt = double.MaxValue;
                foreach (int i in inside >= 0 ? new List<int> { inside } : order)
                {
                    if (!Clip(chambers[i], far, far + dir * (len + reach), out double tIn, out _)) continue;
                    double d = tIn * (len + reach);
                    if (d < 1) continue;   // el otro extremo ya está dentro: no queda tubo
                    if (inside < 0 && d < len - tolMm) continue;   // una arqueta que el tubo atraviesa antes de acabar
                    if (d < wallAt) { wallAt = d; chamber = i; }
                }
                if (chamber < 0) continue;
                // Que llegue TODA la sección: entra en la pared lo que separa su borde del eje (tubos en diagonal) y 2 cm.
                var wall = far + dir * wallAt;
                double embed = Embed(chambers[chamber], wall, dir, r);
                double at = wallAt + embed;
                var p = far + dir * at;
                double zAt = zFar + (zEnd - zFar) * at / len, zWall = zFar + (zEnd - zFar) * wallAt / len;
                if (atStart) s.Start = new P3(p.X, p.Y, s.Start.Z); else s.End = new P3(p.X, p.Y, s.End.Z);
                if (slopes?.Pipes.TryGetValue(s.Index, out var sp) == true)
                    slopes.Pipes[s.Index] = atStart ? sp with { Start = new P3(p.X, p.Y, zAt) } : sp with { End = new P3(p.X, p.Y, zAt) };
                Lowest(chamber, zWall - r);
                trimmed++;
            }
        }
        return new CutResult(removed, trimmed, through, lowest);

        double Z(NetSegment s, bool start) =>
            slopes?.Pipes.TryGetValue(s.Index, out var sp) == true ? (start ? sp.Start.Z : sp.End.Z) : (start ? s.Start.Z : s.End.Z);
        void Lowest(int c, double z) => lowest[c] = lowest.TryGetValue(c, out var v) ? Math.Min(v, z) : z;
    }

    /// <summary>Distancia máxima (mm) a la que un tubo suelto que apunta a una arqueta se alarga hasta ella (al menos 3 Ø).</summary>
    public const double MaxGapToChamberMm = 300;
    /// <summary>Lo que el tubo entra en la pared además de lo que pide su ángulo (mm).</summary>
    public const double WallEmbedMm = 20;

    /// <summary>
    /// Lo que un tubo de radio <paramref name="r"/> tiene que entrar en la pared para que toda su sección la toque: en
    /// diagonal, un borde llega antes que el eje (r·tan θ). Nunca más de casi la mitad de la arqueta.
    /// </summary>
    public static double Embed(Footprint f, P3 wall, P3 dir, double r)
    {
        double c = Math.Cos(f.AngleRad), s = Math.Sin(f.AngleRad);
        double dx = wall.X - f.CenterX, dy = wall.Y - f.CenterY;
        double u = dx * c + dy * s, v = -dx * s + dy * c;
        // Cara a la que llega: la más cercana al punto de la pared.
        bool sideU = Math.Abs(Math.Abs(u) - f.SizeX / 2) <= Math.Abs(Math.Abs(v) - f.SizeY / 2);
        var normal = sideU ? new P3(c, s, 0) : new P3(-s, c, 0);
        double cos = Math.Min(1, Math.Abs(dir.X * normal.X + dir.Y * normal.Y));
        double tan = Math.Sqrt(Math.Max(0, 1 - cos * cos)) / Math.Max(cos, 0.25);
        return Math.Min(r * tan + WallEmbedMm, 0.45 * Math.Min(f.SizeX, f.SizeY));
    }

    /// <summary>Profundidad (mm) de una arqueta con tapa a <paramref name="topMm"/> y el fondo del tubo más bajo a <paramref name="lowestBottomMm"/>.</summary>
    public static double DepthFor(double topMm, double lowestBottomMm) => Math.Max(MinDepthMm, Math.Ceiling((topMm - lowestBottomMm + BottomClearanceMm) / 10) * 10);

    /// <summary>
    /// Recorta el segmento a→b contra la huella: <paramref name="tIn"/> y <paramref name="tOut"/> son las fracciones (0–1)
    /// donde entra y sale. False si no la toca.
    /// </summary>
    public static bool Clip(Footprint f, P3 a, P3 b, out double tIn, out double tOut)
    {
        double c = Math.Cos(f.AngleRad), s = Math.Sin(f.AngleRad);
        (double U, double V) Local(P3 p) { double dx = p.X - f.CenterX, dy = p.Y - f.CenterY; return (dx * c + dy * s, -dx * s + dy * c); }
        var (ua, va) = Local(a);
        var (ub, vb) = Local(b);
        double du = ub - ua, dv = vb - va, hx = f.SizeX / 2, hy = f.SizeY / 2;
        tIn = 0; tOut = 1;
        foreach (var (p, q) in new[] { (-du, ua + hx), (du, hx - ua), (-dv, va + hy), (dv, hy - va) })
        {
            if (Math.Abs(p) < 1e-12) { if (q < 0) return false; continue; }
            double r = q / p;
            if (p < 0) { if (r > tOut) return false; if (r > tIn) tIn = r; }
            else { if (r < tIn) return false; if (r < tOut) tOut = r; }
        }
        return true;
    }

    // ------------------------------------------------------------------------------------------ desde los textos

    private static readonly Regex SizeText = new(@"(\d+(?:[.,]\d+)?)\s*[xX×]\s*(\d+(?:[.,]\d+)?)", RegexOptions.CultureInvariant);
    private static readonly Regex DiameterText = new(@"(?:Ø|%%[cC]|\bD\s*=?|\bDN)\s*(\d+(?:[.,]\d+)?)", RegexOptions.CultureInvariant);

    /// <summary>
    /// Medida (mm) escrita en el texto de una arqueta: «40x40» o «Ø60». Hasta 300 se lee en centímetros (así se rotulan
    /// las arquetas); más, en milímetros. Null si no hay medida.
    /// </summary>
    public static (double X, double Y, bool Round)? SizeFromText(string text)
    {
        static double Mm(string v) { double n = double.Parse(v.Replace(',', '.'), CultureInfo.InvariantCulture); return n <= 300 ? n * 10 : n; }
        var m = SizeText.Match(text);
        if (m.Success) return (Mm(m.Groups[1].Value), Mm(m.Groups[2].Value), false);
        var d = DiameterText.Match(text);
        if (d.Success) { double v = Mm(d.Groups[1].Value); return (v, v, true); }
        return null;
    }

    /// <summary>
    /// Arquetas dibujadas con líneas (sin bloque): por cada texto que nombra una arqueta, un sumidero, un pozo… y que no
    /// tiene un bloque de arqueta cerca, se busca a menos de <see cref="TextReachMm"/> (o en la punta de su directriz)
    /// un círculo o un rectángulo cerrado de <see cref="MinSizeMm"/>–<see cref="MaxSizeMm"/> y se añade un bloque
    /// «ARQUETA DIBUJADA …» con esa huella (la medida del texto, si la hay, manda). Devuelve cuántos se añaden.
    /// </summary>
    public static int AddFromTexts(CadDrawing d, double unitToMm)
    {
        double k = unitToMm <= 0 ? 1 : unitToMm;
        double reach = TextReachMm / k, min = MinSizeMm / k, max = MaxSizeMm / k;
        var existing = d.Blocks.Where(IsChamber).Select(b => b.Footprint is { } f ? new P3(f.CenterX, f.CenterY, 0) : new P3(b.Position.X, b.Position.Y, 0)).ToList();
        int added = 0;
        foreach (var t in d.Texts.Where(t => BlockNames.IsDrainageChamber(t.Value)))
        {
            var at = new P3(t.Center.X, t.Center.Y, 0);
            // La punta de la directriz del texto, si la tiene, es donde está la arqueta.
            var tips = d.Leaders.Where(l => new P3(l.Tail.X, l.Tail.Y, 0).DistanceTo(at) <= reach).Select(l => new P3(l.Arrow.X, l.Arrow.Y, 0)).ToList();
            var probes = tips.Count > 0 ? tips : new List<P3> { at };
            if (probes.Any(p => existing.Any(e => e.DistanceTo(p) <= reach))) continue;   // ya hay un bloque de arqueta
            var shape = FindShape(d, probes, reach, min, max);
            if (shape is not { } f) continue;
            var written = SizeFromText(t.Value);
            if (written is { } w)
            {
                // El lado largo escrito va en el lado largo dibujado.
                double big = Math.Max(w.X, w.Y) / k, small = Math.Min(w.X, w.Y) / k;
                f = f.SizeX >= f.SizeY ? f with { SizeX = big, SizeY = small } : f with { SizeX = small, SizeY = big };
            }
            var center = new P3(f.CenterX, f.CenterY, 0);
            if (existing.Any(e => e.DistanceTo(center) <= Math.Max(f.SizeX, f.SizeY))) continue;
            string kind = Regex.Match(PipeNetworks.Normalize(t.Value), @"SUMIDERO|POZO|BOTE|SIFON|ARENERO|SEPARADOR|CANALETA|ARQUETA").Value;
            string name = $"{TextBlockPrefix} {(kind.Length > 0 ? kind : "ARQUETA")} {f.SizeX * k:0}x{f.SizeY * k:0}";
            d.Blocks.Add(new CadBlockRef
            {
                Layer = t.Layer, BlockName = name, Position = center, RotationRadians = f.AngleRad, Footprint = f, EntityIndex = t.EntityIndex
            });
            existing.Add(center);
            added++;
        }
        return added;
    }

    /// <summary>Círculo o rectángulo cerrado más cercano a alguno de los puntos (unidades del dibujo).</summary>
    private static Footprint? FindShape(CadDrawing d, IReadOnlyList<P3> probes, double reach, double min, double max)
    {
        Footprint? best = null;
        double bestDist = double.MaxValue;
        void Consider(Footprint f)
        {
            double dist = probes.Min(p => f.Contains(p.X, p.Y, 0) ? 0 : new P3(f.CenterX, f.CenterY, 0).DistanceTo(p));
            if (dist <= reach && dist < bestDist) { bestDist = dist; best = f; }
        }
        foreach (var c in d.Circles)
        {
            double size = 2 * c.Radius;
            if (size < min || size > max) continue;
            Consider(new Footprint(c.Center.X, c.Center.Y, 0, size, size));
        }
        // Rectángulos: cuatro líneas que cierran (dos parejas paralelas con las esquinas en común).
        var near = d.Segments.Where(s => s.Length >= min * 0.9 && s.Length <= max * 1.1 &&
                                         probes.Any(p => NetworkBuilder.ProjectToSegment(p, s.Start, s.End).Dist <= reach + max)).ToList();
        double tol = Math.Max(min * 0.05, 1e-6);
        bool Same(P3 a, P3 b) => a.DistanceTo(b) <= tol;
        for (int i = 0; i < near.Count; i++)
        for (int j = i + 1; j < near.Count; j++)
        {
            var a = near[i]; var b = near[j];
            var da = (a.End - a.Start).Normalized(); var db = (b.End - b.Start).Normalized();
            if (Math.Abs(da.X * db.X + da.Y * db.Y) < 0.999 || Math.Abs(a.Length - b.Length) > tol) continue;
            // b paralelo a a, desplazado en perpendicular: los otros dos lados unen sus extremos.
            foreach (var (b0, b1) in new[] { (b.Start, b.End), (b.End, b.Start) })
            {
                double side = a.Start.DistanceTo(b0);
                if (side < min * 0.9 || side > max * 1.1) continue;
                var perp = (b0 - a.Start).Normalized();
                if (Math.Abs(perp.X * da.X + perp.Y * da.Y) > 0.02) continue;
                if (!Same(a.End + (b0 - a.Start), b1)) continue;
                bool closes = near.Any(s => (Same(s.Start, a.Start) && Same(s.End, b0)) || (Same(s.End, a.Start) && Same(s.Start, b0))) &&
                              near.Any(s => (Same(s.Start, a.End) && Same(s.End, b1)) || (Same(s.End, a.End) && Same(s.Start, b1)));
                if (!closes) continue;
                var center = new P3((a.Start.X + a.End.X + b0.X + b1.X) / 4, (a.Start.Y + a.End.Y + b0.Y + b1.Y) / 4, 0);
                Consider(new Footprint(center.X, center.Y, Math.Atan2(da.Y, da.X), a.Length, side));
            }
        }
        return best;
    }
}
