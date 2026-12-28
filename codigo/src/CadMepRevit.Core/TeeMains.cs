namespace CadMepRevit.Core;

/// <summary>
/// Colector recto en las tes (17-12-2026). Revit solo crea una te si los dos tramos del colector siguen rectos en 3D. Cuando
/// dos colectores con pendiente llegan de frente al mismo punto y salen por el ramal (la te es el punto más bajo: el colector
/// hace una «V» de medio grado), o el colector cambia de pendiente justo en la te, Revit la rechaza («the angle between them
/// is too small or too large»). Vale para cualquier plano: a cada lado de la te, el último trozo del colector
/// (<see cref="FlatLengthMm"/>, al menos tres diámetros) queda horizontal a la cota de la te, y el resto del tramo llega a él
/// con su pendiente (un poco mayor); entre los dos queda un quiebro de menos de un grado que se une sin pieza. Las cotas de
/// los extremos lejanos y de la te no cambian.
/// </summary>
public static class TeeMains
{
    /// <summary>Largo mínimo (mm) del trozo horizontal a cada lado de la te.</summary>
    public const double FlatLengthMm = 300;
    /// <summary>Diferencia de pendiente (tanto por uno) a partir de la cual el colector no se considera recto.</summary>
    public const double StraightTolerance = 1e-4;

    public sealed record Split(int Original, int Piece);
    public sealed record Result(List<Split> Splits, List<string> Notes);

    public static Result Straighten(NetworkResult net, SlopeSolution slopes, Func<NetSegment, double> diameterMm, double minLengthMm)
    {
        var splits = new List<Split>();
        var notes = new List<string>();
        int fixedTees = 0;
        foreach (var j in net.Junctions.Where(j => j.Kind == JunctionKind.Te && j.Ordered.Count == 3).ToList())
        {
            var legs = new[] { j.Ordered[0], j.Ordered[1] };
            if (legs[0].Segment == legs[1].Segment || !legs.All(l => slopes.Pipes.ContainsKey(l.Segment))) continue;
            var info = legs.Select(l =>
            {
                var seg = net.Segments[l.Segment];
                var p = slopes.Pipes[l.Segment];
                P3 near = l.AtStart ? p.Start : p.End, far = l.AtStart ? p.End : p.Start;
                double plan = Math.Sqrt(Sq(far.X - near.X) + Sq(far.Y - near.Y));
                return (Leg: l, Seg: seg, Pipe: p, Near: near, Far: far, Plan: plan, Grade: plan < 1e-6 ? 0 : (far.Z - near.Z) / plan);
            }).ToArray();
            if (info.Any(i => i.Plan < 1e-6) || Math.Abs(info[0].Near.Z - info[1].Near.Z) > 1) continue;
            // Recto en planta (si no, es un codo o un encuentro que no es te) y no recto en 3D.
            var d0 = Dir(info[0].Near, info[0].Far);
            var d1 = Dir(info[1].Near, info[1].Far);
            if (d0.X * d1.X + d0.Y * d1.Y > -0.999) continue;
            if (Math.Abs(info[0].Grade + info[1].Grade) <= StraightTolerance) continue;
            double flat = Math.Max(FlatLengthMm, 3 * info.Max(i => diameterMm(i.Seg)));
            if (info.Any(i => Math.Abs(i.Grade) > StraightTolerance && i.Plan < flat + Math.Max(minLengthMm, diameterMm(i.Seg))))
            {
                notes.Add($"Te en ({j.Point.X:0}, {j.Point.Y:0}) mm: el colector no sigue recto en 3D (pendientes distintas a cada lado) y " +
                          "sus tramos son cortos para dejarlo horizontal junto a la te; Revit puede no crearla: revísela.");
                continue;
            }
            double z = info[0].Near.Z;
            foreach (var i in info)
            {
                if (Math.Abs(i.Grade) <= StraightTolerance) continue;
                // Punto a «flat» mm de la te, sobre el tramo.
                var dir = Dir(i.Near, i.Far);
                P3 cut = new(i.Near.X + dir.X * flat, i.Near.Y + dir.Y * flat, z);
                int piece = NetworkBuilder.SplitSegment(net, i.Seg.Index, cut);
                // El trozo nuevo es el del extremo final del tramo original.
                int inner = i.Leg.AtStart ? i.Seg.Index : piece, outer = i.Leg.AtStart ? piece : i.Seg.Index;
                double outerPlan = i.Plan - flat;
                double ratio = Math.Abs(i.Far.Z - z) / outerPlan;
                P3 nearFlat = new(i.Near.X, i.Near.Y, z), cutZ = new(cut.X, cut.Y, z);
                slopes.Pipes[inner] = i.Leg.AtStart
                    ? new SlopedPipe(nearFlat, cutZ, 0, i.Pipe.Network)
                    : new SlopedPipe(cutZ, nearFlat, 0, i.Pipe.Network);
                slopes.Pipes[outer] = i.Leg.AtStart
                    ? new SlopedPipe(cutZ, i.Far, ratio, i.Pipe.Network)
                    : new SlopedPipe(i.Far, cutZ, ratio, i.Pipe.Network);
                splits.Add(new Split(i.Seg.Index, piece));
            }
            fixedTees++;
        }
        if (fixedTees > 0)
            notes.Add($"Tes con el colector recto: en {fixedTees} tes el colector no seguía recto en 3D (dos colectores que llegan de frente " +
                      "y salen por el ramal, o un cambio de pendiente justo en la te) y Revit no las crea; junto a cada una, el colector queda " +
                      $"horizontal al menos {FlatLengthMm:0} mm (tres diámetros) a cada lado y el resto del tramo llega con algo más de pendiente.");
        return new Result(splits, notes);
    }

    private static double Sq(double v) => v * v;
    private static P3 Dir(P3 a, P3 b)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y, n = Math.Sqrt(dx * dx + dy * dy);
        return n < 1e-12 ? new P3(0, 0, 0) : new P3(dx / n, dy / n, 0);
    }
}
