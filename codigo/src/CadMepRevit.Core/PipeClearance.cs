namespace CadMepRevit.Core;

/// <summary>
/// Tuberías que se cruzan en planta sin unirse (15-12-2026): si el plano no da cotas, cada red empieza a su altura
/// SUPUESTA (−600 mm enterrada, +2500 mm colgada) y baja con su pendiente, así que dos redes distintas pueden coincidir
/// en altura justo en el cruce y solaparse. Se separan: la red de altura supuesta que ya va más baja en el cruce baja
/// entera lo que falte para pasar por debajo de la otra con <see cref="ClearanceMm"/> de holgura (las pendientes no
/// cambian: se mueve toda la red). Las redes con cota escrita en el plano no se mueven: si dos de ellas chocan, se avisa. Las
/// colgadas horizontales de altura supuesta tampoco: al modelar siguen el techo (regla «sigue_techo»).
/// </summary>
public static class PipeClearance
{
    /// <summary>Holgura (mm) entre las generatrices de dos tubos que se cruzan.</summary>
    public const double ClearanceMm = 50;

    public sealed record Move(int Network, double DeltaMm, P3 At);
    public sealed record Result(List<Move> Moves, List<string> Notes);

    /// <summary>
    /// Separa en altura los tubos que se cruzan en planta (los de distinta red; un tubo y una bajante no cuentan).
    /// Modifica <paramref name="slopes"/> (cotas de los tubos y de sus redes).
    /// </summary>
    public static Result Resolve(IReadOnlyList<NetSegment> pipes, SlopeSolution slopes, Func<NetSegment, double> outerDiameterMm, double tolMm)
    {
        var moves = new List<Move>();
        var notes = new List<string>();
        var netOf = new Dictionary<int, SlopeNetwork>();
        foreach (var n in slopes.Networks) netOf[n.Id] = n;
        // Solo las de altura supuesta, y no las colgadas horizontales: esas siguen el techo al modelar (la regla del techo
        // les da su cota en Revit), así que moverlas aquí no serviría.
        var horizontalSuspended = HorizontalSuspended(slopes);
        bool Movable(int id) => netOf.TryGetValue(id, out var n) && n.Reference.StartsWith("SUPUESTA", StringComparison.Ordinal) &&
                                !horizontalSuspended.Contains(id);
        var list = pipes.Where(p => slopes.Pipes.ContainsKey(p.Index) && Horizontal(p)).ToList();
        var warned = new HashSet<(int, int)>();
        for (int pass = 0; pass < 40; pass++)
        {
            bool changed = false;
            for (int i = 0; i < list.Count && !changed; i++)
            for (int j = i + 1; j < list.Count && !changed; j++)
            {
                var a = list[i]; var b = list[j];
                var sa = slopes.Pipes[a.Index]; var sb = slopes.Pipes[b.Index];
                if (sa.Network == sb.Network) continue;
                if (!Cross(sa.Start, sa.End, sb.Start, sb.End, tolMm, out double ta, out double tb)) continue;
                double za = sa.Start.Z + (sa.End.Z - sa.Start.Z) * ta, zb = sb.Start.Z + (sb.End.Z - sb.Start.Z) * tb;
                double need = (outerDiameterMm(a) + outerDiameterMm(b)) / 2 + ClearanceMm;
                double gap = Math.Abs(za - zb);
                if (gap >= need - 0.5) continue;
                // Baja la que ya va más baja (si puede moverse); si no, la otra baja por debajo de ella.
                bool aLower = za < zb || (Math.Abs(za - zb) < 0.5 && outerDiameterMm(a) <= outerDiameterMm(b));
                var (low, high, zLow, zHigh) = aLower ? (sa, sb, za, zb) : (sb, sa, zb, za);
                var at = sa.Start + (sa.End - sa.Start) * ta;
                double delta;
                int net;
                if (Movable(low.Network)) { net = low.Network; delta = (zHigh - need) - zLow; }
                else if (Movable(high.Network)) { net = high.Network; delta = (zLow - need) - zHigh; }
                else
                {
                    if (warned.Add((Math.Min(sa.Network, sb.Network), Math.Max(sa.Network, sb.Network))))
                        notes.Add($"Cruce en ({at.X:0}, {at.Y:0}) mm: las redes {sa.Network} y {sb.Network} tienen cota en el plano y sus tubos se " +
                                  $"tocan (separación {gap:0} mm, hacen falta {need:0}); revise las cotas.");
                    continue;
                }
                Shift(slopes, net, delta);
                moves.Add(new Move(net, delta, at));
                changed = true;
            }
            if (!changed) break;
        }
        foreach (var g in moves.GroupBy(m => m.Network))
            notes.Add($"Red {g.Key} (altura SUPUESTA): baja {-g.Sum(m => m.DeltaMm):0} mm entera para pasar por debajo de otra red con la que se cruza " +
                      $"(en {string.Join("; ", g.Select(m => $"({m.At.X:0}, {m.At.Y:0})"))} mm); sus pendientes no cambian.");
        return new Result(moves, notes);
    }

    /// <summary>
    /// Redes colgadas horizontales de altura supuesta (agua, calefacción…): siguen el techo al modelar y no son de
    /// gravedad. Las reglas de saneamiento (cruces, bajadas de aparatos) no las tocan.
    /// </summary>
    public static HashSet<int> HorizontalSuspended(SlopeSolution slopes) =>
        slopes.Networks.Where(n => n.AssumedSuspended &&
            slopes.Pipes.Values.Where(p => p.Network == n.Id).All(p => Math.Abs(p.End.Z - p.Start.Z) < 0.5)).Select(n => n.Id).ToHashSet();

    private static bool Horizontal(NetSegment s) => Math.Abs(s.End.X - s.Start.X) + Math.Abs(s.End.Y - s.Start.Y) > 1;

    /// <summary>Mueve en Z una red entera (todos sus tubos y sus cotas de referencia).</summary>
    public static void Shift(SlopeSolution slopes, int network, double deltaMm)
    {
        foreach (var key in slopes.Pipes.Keys.ToList())
        {
            var p = slopes.Pipes[key];
            if (p.Network != network) continue;
            slopes.Pipes[key] = p with { Start = p.Start with { Z = p.Start.Z + deltaMm }, End = p.End with { Z = p.End.Z + deltaMm } };
        }
        for (int i = 0; i < slopes.Networks.Count; i++)
        {
            var n = slopes.Networks[i];
            if (n.Id != network) continue;
            slopes.Networks[i] = n with { ReferenceMm = n.ReferenceMm + deltaMm, HighestMm = n.HighestMm + deltaMm, OutletMm = n.OutletMm + deltaMm };
        }
    }

    /// <summary>Cruce en planta en el interior de los dos tramos (no en sus extremos).</summary>
    public static bool Cross(P3 a0, P3 a1, P3 b0, P3 b1, double tolMm, out double ta, out double tb)
    {
        ta = tb = 0;
        double rx = a1.X - a0.X, ry = a1.Y - a0.Y, sx = b1.X - b0.X, sy = b1.Y - b0.Y;
        double den = rx * sy - ry * sx;
        double la = Math.Sqrt(rx * rx + ry * ry), lb = Math.Sqrt(sx * sx + sy * sy);
        if (Math.Abs(den) < 1e-9 * la * lb) return false;   // paralelos
        double qx = b0.X - a0.X, qy = b0.Y - a0.Y;
        ta = (qx * sy - qy * sx) / den;
        tb = (qx * ry - qy * rx) / den;
        double ea = tolMm / la, eb = tolMm / lb;
        return ta > ea && ta < 1 - ea && tb > eb && tb < 1 - eb;
    }
}
