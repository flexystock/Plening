using CadMepRevit.Core;

/// <summary>
/// CAD-REV Tuberías (pruebas en Revit del 14-12-2026): injertos a 45° girados a 90° antes del colector y «V» cerradas
/// (símbolos en la capa de la tubería) que no se modelan. Unidades: mm.
/// </summary>
public static class BranchSquaringTests
{
    private static CadSegment Seg(double ax, double ay, double bx, double by, string layer = "SAN") =>
        new() { Layer = layer, Start = new P3(ax, ay, 0), End = new P3(bx, by, 0) };

    private static double BranchAngle(Junction j, NetworkResult net)
    {
        P3 Out((int Segment, bool AtStart) e)
        {
            var s = net.Segments[e.Segment];
            return (e.AtStart ? s.End - s.Start : s.Start - s.End).Normalized();
        }
        return Math.Acos(Math.Min(1, Math.Abs(Out(j.Ordered[2]).Dot(Out(j.Ordered[0]))))) * 180 / Math.PI;
    }

    public static void Run(Action<bool, string> check)
    {
        Console.WriteLine("2z) Injertos a 45° a 90° antes del colector; «V» cerradas que no son tubería");

        // 1. Colector de 4 m y ramal de 1,5 m que llega a 45°: el ramal gira a 90° y la te queda a 90°.
        var net = NetworkBuilder.Build(new[] { Seg(0, 0, 4000, 0), Seg(2000, 0, 2000 + 1061, 1061) }, new NetworkBuilder.Settings());
        var tee = net.Junctions.Single(j => j.Kind == JunctionKind.Te);
        check(Math.Abs(BranchAngle(tee, net) - 45) < 1, "Injerto: antes, el ramal llega a 45°");
        var done = NetworkBuilder.SquareObliqueTees(net, _ => 110, 10, 50, _ => true);
        var tees = net.Junctions.Where(j => j.Kind == JunctionKind.Te).ToList();
        check(done.Count == 1 && done[0].Stub is not null && tees.Count == 1 && Math.Abs(BranchAngle(tees[0], net) - 90) < 0.5,
            $"Injerto: después, una te a 90° ({string.Join("; ", done.Select(d => d.Note))})");
        check(net.Junctions.Count(j => j.Kind == JunctionKind.Codo) == 1, "Injerto: un codo nuevo en el ramal");
        // El colector sigue recto (y = 0) y entero: la te se mueve aguas arriba, hacia donde se inclina el ramal.
        var main = tees[0].Ordered.Take(2).Select(e => net.Segments[e.Segment]).ToList();
        check(main.All(s => Math.Abs(s.Start.Y) < 0.01 && Math.Abs(s.End.Y) < 0.01) && tees[0].Point.X > 2000 &&
              Math.Abs(main.Sum(s => s.Length) - 4000) < 0.5, $"Injerto: el colector no se desvía ni cambia de largo (te en x = {tees[0].Point.X:0})");

        // 2. Ramal corto (200 mm en diagonal): sale a 90° desde su otro extremo, sin tramo nuevo.
        net = NetworkBuilder.Build(new[] { Seg(0, 0, 4000, 0), Seg(2000, 0, 2000 + 141, 141) }, new NetworkBuilder.Settings());
        done = NetworkBuilder.SquareObliqueTees(net, _ => 40, 10, 50, _ => true);
        tees = net.Junctions.Where(j => j.Kind == JunctionKind.Te).ToList();
        check(done.Count == 1 && done[0].Stub is null && tees.Count == 1 && Math.Abs(BranchAngle(tees[0], net) - 90) < 0.5,
            "Injerto corto: el ramal sale a 90° desde su extremo");

        // 3. Una te ya a 90°: no se toca.
        net = NetworkBuilder.Build(new[] { Seg(0, 0, 4000, 0), Seg(2000, 0, 2000, 1500) }, new NetworkBuilder.Settings());
        done = NetworkBuilder.SquareObliqueTees(net, _ => 110, 10, 50, _ => true);
        check(done.Count == 0, "Te a 90°: no se toca");

        // 4. Colector demasiado corto aguas arriba para mover la te: se deja y se avisa.
        // El ramal se inclina hacia el lado corto del colector (100 mm hasta su final): no cabe mover la te hacia allí.
        net = NetworkBuilder.Build(new[] { Seg(0, 0, 2100, 0), Seg(2000, 0, 3061, 1061) }, new NetworkBuilder.Settings());
        int teesBefore = net.Junctions.Count(j => j.Kind == JunctionKind.Te);
        done = NetworkBuilder.SquareObliqueTees(net, _ => 110, 10, 50, _ => true);
        check(teesBefore == 0 || done.All(d => d.Stub is null), $"Injerto sin sitio: no se fuerza ({string.Join("; ", done.Select(d => d.Note))})");

        // 5. «V» cerrada de 10 cm suelta en la capa de la tubería (un símbolo): no se modela; la tubería de al lado sí.
        net = NetworkBuilder.Build(new[]
        {
            Seg(0, 0, 3000, 0),
            Seg(1000, 603, 1000, 500), Seg(997.2, 603, 985, 500),          // «V» cerrada arriba, abierta abajo
            Seg(2000, 500, 2000, 603), Seg(2003, 500, 2010, 603.5),     // «V» abierta por arriba
        }, new NetworkBuilder.Settings());
        check(net.FoldedSymbolsRemoved == 2 && net.Segments.Count == 1 && net.Junctions.Count == 0,
            $"«V» cerradas: no son tubería ({net.FoldedSymbolsRemoved} quitadas, quedan {net.Segments.Count} tramos: " + string.Join(" | ", net.Segments.Select(x => $"{x.Start}->{x.End}")) + ")");

        // 6. Una vuelta atrás larga (dos tuberías de 2 m casi juntas) no se toca: puede ser una red real superpuesta.
        net = NetworkBuilder.Build(new[] { Seg(0, 0, 2000, 0), Seg(0, 0, 2000, 30) }, new NetworkBuilder.Settings());
        check(net.FoldedSymbolsRemoved == 0 && net.Segments.Count == 2, "Vuelta atrás larga: se deja");

        // 7. Revit 2024 (17-12-2026): con 220 mm entre el codo del ramal y el colector (Ø110 en Ø110) no cabían el codo y la te.
        check(NetworkBuilder.SquaredStubMm(110, 110) >= 440 && NetworkBuilder.SquaredStubMm(40, 125) >= 330,
            $"Injerto: sitio para el codo y la te ({NetworkBuilder.SquaredStubMm(110, 110):0} mm con Ø110 en Ø110)");

        // 8. Dos colectores con pendiente que llegan de frente a la te y salen por el ramal («V» de medio grado): Revit no
        // crea la te. Junto a ella el colector queda horizontal a cada lado y las cotas lejanas no cambian.
        net = NetworkBuilder.Build(new[] { Seg(0, 0, 8000, 0), Seg(8000, 0, 14000, 0), Seg(8000, -6000, 8000, 0) }, new NetworkBuilder.Settings());
        var v = net.Junctions.Single(j => j.Kind == JunctionKind.Te);
        var slopes = new SlopeSolution();
        foreach (var sg in net.Segments)
        {
            // Todo llega a la te (8000, 0) a −1000 mm y sale por el ramal hacia y = −6000.
            double Z(P3 p) => p.X == 8000 && p.Y == 0 ? -1000 : p.Y < 0 ? -1030 : -1000 + 0.005 * Math.Abs(p.X - 8000);
            slopes.Pipes[sg.Index] = new SlopedPipe(sg.Start with { Z = Z(sg.Start) }, sg.End with { Z = Z(sg.End) }, 0.005, 1);
        }
        var far = net.Segments.Select(sg => (slopes.Pipes[sg.Index].Start, slopes.Pipes[sg.Index].End)).ToList();
        var fixedV = TeeMains.Straighten(net, slopes, _ => 160, 50);
        v = net.Junctions.Single(j => j.Kind == JunctionKind.Te);
        P3 Out3((int Segment, bool AtStart) e)
        {
            var sp = slopes.Pipes[e.Segment];
            return (e.AtStart ? sp.End - sp.Start : sp.Start - sp.End).Normalized();
        }
        double mainDeg = Math.Acos(Math.Clamp(Out3(v.Ordered[0]).Dot(Out3(v.Ordered[1])), -1, 1)) * 180 / Math.PI;
        check(fixedV.Splits.Count == 2 && mainDeg > 179.99, $"Te en «V»: el colector sale recto ({mainDeg:0.###}°, {fixedV.Splits.Count} tramos partidos)");
        check(slopes.Pipes.Values.Any(p => p.Start.X == 0 && p.Start.Z == far[0].Start.Z) &&
              slopes.Pipes.Values.Any(p => p.End.X == 14000 && p.End.Z == far[1].End.Z),
            "Te en «V»: las cotas de los extremos lejanos no cambian");

        // 9. Colector recto (la misma pendiente a cada lado): no se toca.
        net = NetworkBuilder.Build(new[] { Seg(0, 0, 8000, 0), Seg(8000, 0, 14000, 0), Seg(8000, -6000, 8000, 0) }, new NetworkBuilder.Settings());
        slopes = new SlopeSolution();
        foreach (var sg in net.Segments)
            slopes.Pipes[sg.Index] = new SlopedPipe(sg.Start with { Z = -0.005 * sg.Start.X }, sg.End with { Z = -0.005 * sg.End.X }, 0.005, 1);
        check(TeeMains.Straighten(net, slopes, _ => 160, 50).Splits.Count == 0, "Te con el colector recto: no se toca");
    }
}
