namespace CadMepRevit.Core;

/// <summary>
/// Bajadas de aparatos (círculos en la capa de la tubería) que el plano no deja unidas a su tubo (15-12-2026). Vale para
/// cualquier plano; no depende de capas ni nombres:
/// <list type="bullet">
/// <item>El tubo suele acabar en el borde del círculo o poco antes, no en su centro: si un extremo suelto apunta al
/// círculo y está cerca, se alarga hasta el centro (<see cref="ExtendToCircles"/>).</item>
/// <item>Dos bajadas seguidas (dos lavabos) unidas por un tramo dibujado a doble línea y cortado por los símbolos de las
/// piezas: solo quedan trocitos que no hacen tubo. Si entre las dos hay, en línea recta, el extremo suelto del tubo que
/// llega y hay trazos dibujados a lo largo de esa línea, se crea el tramo que las une con una te en ese extremo
/// (<see cref="BridgePairs"/>).</item>
/// </list>
/// Se aplica después de las pendientes y antes de planear las verticales, que así encuentran el tubo en su centro.
/// Las cotas nuevas siguen la pendiente del tubo.
/// </summary>
public static class RiserLinks
{
    /// <summary>Lo más que se alarga un extremo hasta el centro de un círculo, además de su radio (mm; al menos 2 Ø del tubo).</summary>
    public const double MaxReachMm = 300;
    /// <summary>Distancia máxima (mm) entre dos bajadas que se unen con un tramo reconstruido.</summary>
    public const double MaxBridgeMm = 2500;
    /// <summary>Fracción mínima de la línea entre las dos bajadas que tiene que estar dibujada.</summary>
    public const double MinDrawnFraction = 0.10;

    public sealed record Circle(P3 Center, double DiameterMm, string Layer);
    public sealed record Added(int Segment, int From, double DiameterMm);
    public sealed record Result(int Extended, List<Added> Bridges, List<string> Notes);

    /// <summary>Círculos de la capa de tubería agrupados por centro (concéntricos = uno, el mayor), en mm.</summary>
    public static List<Circle> Group(IEnumerable<Circle> circles, double tolMm)
    {
        var groups = new List<Circle>();
        foreach (var c in circles.OrderByDescending(c => c.DiameterMm))
            if (!groups.Any(g => g.Layer.Equals(c.Layer, StringComparison.OrdinalIgnoreCase) && g.Center.DistanceTo(c.Center) <= tolMm))
                groups.Add(c);
        return groups;
    }

    public static Result Apply(NetworkResult net, SlopeSolution slopes, IReadOnlyList<Circle> circles, IReadOnlyList<CadSegment> drawnMm,
        Func<NetSegment, double> diameterMm, Func<string, string, bool> sameService, double tolMm)
    {
        var notes = new List<string>();
        // Solo saneamiento (redes con pendiente o enterradas): las colgadas horizontales (agua, calefacción) tienen sus
        // propias bajadas (WaterInlets) y sus círculos son montantes o símbolos.
        var skip = PipeClearance.HorizontalSuspended(slopes);
        bool Gravity(NetSegment seg) => !slopes.Pipes.TryGetValue(seg.Index, out var sp) || !skip.Contains(sp.Network);
        int extended = ExtendToCircles(net, slopes, circles, diameterMm, sameService, tolMm, Gravity);
        var bridges = BridgePairs(net, slopes, circles, drawnMm, sameService, tolMm, Gravity);
        if (extended > 0)
            notes.Add($"Bajadas de aparatos: {extended} tubos que acababan en el borde del círculo de la bajada (o poco antes) se alargan hasta su centro y se unen a ella.");
        if (bridges.Count > 0)
            notes.Add($"Bajadas de aparatos: {bridges.Count / 2} tramos entre dos bajadas (dibujados a trozos, cortados por los símbolos de las piezas) se " +
                      "reconstruyen con una te en el tubo que llega.");
        return new Result(extended, bridges, notes);
    }

    private static HashSet<(int, bool)> Joined(NetworkResult net) => net.Junctions.SelectMany(j => j.Ends).ToHashSet();

    private static bool Attached(NetworkResult net, Circle c, double tolMm) =>
        net.Segments.Any(s => (s.Start.DistanceTo(c.Center) <= tolMm || s.End.DistanceTo(c.Center) <= tolMm) ||
                              NetworkBuilder.ProjectToSegment(c.Center, s.Start, s.End).Dist <= Math.Max(tolMm, c.DiameterMm / 4));

    /// <summary>Alarga hasta el centro del círculo los extremos sueltos que apuntan a él. Devuelve cuántos.</summary>
    public static int ExtendToCircles(NetworkResult net, SlopeSolution slopes, IReadOnlyList<Circle> circles,
        Func<NetSegment, double> diameterMm, Func<string, string, bool> sameService, double tolMm, Func<NetSegment, bool>? eligible = null)
    {
        int count = 0;
        var joined = Joined(net);
        foreach (var c in circles)
        {
            if (Attached(net, c, tolMm)) continue;
            (NetSegment Seg, bool AtStart, double Gain)? best = null;
            foreach (var s in net.Segments)
            {
                if (!sameService(s.Layer, c.Layer) || !slopes.Pipes.ContainsKey(s.Index) || eligible?.Invoke(s) == false) continue;
                double len = PipeNetworks.InPlan(s.End - s.Start).Length;
                if (len < 1) continue;
                foreach (bool atStart in new[] { true, false })
                {
                    if (joined.Contains((s.Index, atStart))) continue;
                    var end = atStart ? s.Start : s.End; var far = atStart ? s.End : s.Start;
                    var dir = (end - far) * (1 / len);
                    var toC = c.Center - end;
                    double ahead = toC.X * dir.X + toC.Y * dir.Y;
                    double side = Math.Abs(toC.X * dir.Y - toC.Y * dir.X);
                    double reach = c.DiameterMm / 2 + Math.Max(MaxReachMm, 2 * diameterMm(s));
                    if (ahead < -tolMm || ahead > reach || side > Math.Max(c.DiameterMm / 2, diameterMm(s) / 2)) continue;
                    // Un círculo mucho más pequeño que el tubo es un símbolo, no su bajada (como en PipeRisers).
                    if (c.DiameterMm < PlanDefaults.SmallRiserCircleFraction * diameterMm(s)) continue;
                    if (best is null || ahead < best.Value.Gain) best = (s, atStart, ahead);
                }
            }
            if (best is not { } b) continue;
            MoveEnd(b.Seg, b.AtStart, c.Center, slopes);
            joined = Joined(net);
            count++;
        }
        return count;
    }

    /// <summary>Reconstruye el tramo entre dos bajadas con el extremo del tubo que llega entre ellas. Devuelve los tramos añadidos.</summary>
    public static List<Added> BridgePairs(NetworkResult net, SlopeSolution slopes, IReadOnlyList<Circle> circles, IReadOnlyList<CadSegment> drawnMm,
        Func<string, string, bool> sameService, double tolMm, Func<NetSegment, bool>? eligible = null)
    {
        var added = new List<Added>();
        var free = circles.Where(c => !Attached(net, c, tolMm)).ToList();
        var used = new HashSet<Circle>();
        var joined = Joined(net);
        for (int i = 0; i < free.Count; i++)
        for (int j = i + 1; j < free.Count; j++)
        {
            var a = free[i]; var b = free[j];
            if (used.Contains(a) || used.Contains(b) || !a.Layer.Equals(b.Layer, StringComparison.OrdinalIgnoreCase)) continue;
            double dist = a.Center.DistanceTo(b.Center);
            if (dist < 2 * tolMm || dist > MaxBridgeMm) continue;
            double width = Math.Max(a.DiameterMm, b.DiameterMm);
            // El extremo suelto de un tubo en la línea entre las dos, sin llegar a ninguna.
            (NetSegment Seg, bool AtStart, P3 At)? stem = null;
            foreach (var s in net.Segments)
            {
                if (!sameService(s.Layer, a.Layer) || !slopes.Pipes.ContainsKey(s.Index) || eligible?.Invoke(s) == false) continue;
                foreach (bool atStart in new[] { true, false })
                {
                    if (joined.Contains((s.Index, atStart))) continue;
                    var e = atStart ? s.Start : s.End;
                    var (d, t) = NetworkBuilder.ProjectToSegment(e, a.Center, b.Center);
                    if (d <= Math.Max(tolMm, width / 2) && t * dist > width && (1 - t) * dist > width) { stem = (s, atStart, e); break; }
                }
                if (stem is not null) break;
            }
            if (stem is not { } st) continue;
            // Que la línea esté dibujada (trocitos del tramo cortado): sin trazos, no se inventa.
            double drawn = drawnMm.Where(l => sameService(l.Layer, a.Layer)).Sum(l => Covered(l, a.Center, b.Center, width / 2 + tolMm));
            if (drawn < MinDrawnFraction * dist) continue;
            // Pendiente: la del tubo que llega (las bajadas, más altas que la te).
            var sp = slopes.Pipes[st.Seg.Index];
            double ratio = Math.Abs(sp.PlannedRatio);
            double zStem = st.AtStart ? sp.Start.Z : sp.End.Z;
            var stemPoint = new P3(st.At.X, st.At.Y, 0);
            foreach (var c in new[] { a, b })
            {
                double l = c.Center.DistanceTo(stemPoint);
                var seg = new NetSegment { Layer = st.Seg.Layer, Start = new P3(c.Center.X, c.Center.Y, 0), End = stemPoint, WidthMm = c.DiameterMm, Index = net.Segments.Count };
                net.Segments.Add(seg);
                slopes.Pipes[seg.Index] = new SlopedPipe(new P3(c.Center.X, c.Center.Y, zStem + ratio * l), new P3(stemPoint.X, stemPoint.Y, zStem), ratio, sp.Network);
                added.Add(new Added(seg.Index, st.Seg.Index, c.DiameterMm));
            }
            // Te en el extremo del tubo que llega: las dos bajadas en línea y el tubo de ramal.
            var tee = new Junction { Point = stemPoint, Layer = st.Seg.Layer, Kind = JunctionKind.Te };
            tee.Ends.Add((added[^2].Segment, false));
            tee.Ends.Add((added[^1].Segment, false));
            tee.Ends.Add((st.Seg.Index, st.AtStart));
            tee.Ordered = tee.Ends.ToList();
            net.Junctions.Add(tee);
            joined = Joined(net);
            used.Add(a); used.Add(b);
        }
        return added;
    }

    /// <summary>Largo (mm) de la línea dibujada que va a lo largo de a→b (a menos de <paramref name="band"/> de su eje).</summary>
    private static double Covered(CadSegment l, P3 a, P3 b, double band)
    {
        var (d0, t0) = NetworkBuilder.ProjectToSegment(l.Start, a, b);
        var (d1, t1) = NetworkBuilder.ProjectToSegment(l.End, a, b);
        if (d0 > band || d1 > band) return 0;
        return Math.Abs(t1 - t0) * a.DistanceTo(b);
    }

    /// <summary>Lleva el extremo de un tubo a <paramref name="to"/> siguiendo su pendiente.</summary>
    private static void MoveEnd(NetSegment s, bool atStart, P3 to, SlopeSolution slopes)
    {
        var sp = slopes.Pipes[s.Index];
        var far = atStart ? sp.End : sp.Start;
        var end = atStart ? sp.Start : sp.End;
        double len0 = PipeNetworks.InPlan(end - far).Length;
        double len1 = PipeNetworks.InPlan(new P3(to.X, to.Y, 0) - new P3(far.X, far.Y, 0)).Length;
        double z = len0 < 1 ? end.Z : far.Z + (end.Z - far.Z) * len1 / len0;
        var p = new P3(to.X, to.Y, z);
        if (atStart) { s.Start = new P3(to.X, to.Y, s.Start.Z); slopes.Pipes[s.Index] = sp with { Start = p }; }
        else { s.End = new P3(to.X, to.Y, s.End.Z); slopes.Pipes[s.Index] = sp with { End = p }; }
    }
}
