using CadMepRevit.Core;

/// <summary>Bajadas de aparatos que el plano deja sin unir a su tubo (15-12-2026). Unidades: mm.</summary>
public static class RiserLinkTests
{
    private static CadSegment Seg(double ax, double ay, double bx, double by) =>
        new() { Layer = "SAN", Start = new P3(ax, ay, 0), End = new P3(bx, by, 0) };

    private static SlopeSolution Flat(NetworkResult net, double z = -600)
    {
        var s = new SlopeSolution();
        foreach (var p in net.Segments) s.Pipes[p.Index] = new SlopedPipe(p.Start with { Z = z }, p.End with { Z = z }, 0.02, 1);
        return s;
    }

    public static void Run(Action<bool, string> check)
    {
        Console.WriteLine("2ac) Bajadas de aparatos: el tubo llega al centro del círculo; tramo entre dos lavabos reconstruido");
        bool Same(string a, string b) => a == b;

        // 1. Tubo que acaba en el borde del círculo de un inodoro (Ø110, 15 cm antes del centro, en su dirección): se alarga.
        var net = NetworkBuilder.Build(new[] { Seg(-1000, 0, -150, 0) }, new NetworkBuilder.Settings());
        var slopes = Flat(net);
        var wc = new RiserLinks.Circle(new P3(0, 0, 0), 110, "SAN");
        int n = RiserLinks.ExtendToCircles(net, slopes, new[] { wc }, _ => 110, Same, 15);
        check(n == 1 && net.Segments[0].End.DistanceTo(new P3(0, 0, 0)) < 0.5 && Math.Abs(slopes.Pipes[0].End.X) < 0.5,
            "Bajadas: el tubo que acaba en el borde del círculo llega a su centro");

        // 2. Un círculo de lado (no en la dirección del tubo) no atrae el tubo.
        net = NetworkBuilder.Build(new[] { Seg(-1000, 0, -150, 0) }, new NetworkBuilder.Settings());
        slopes = Flat(net);
        n = RiserLinks.ExtendToCircles(net, slopes, new[] { new RiserLinks.Circle(new P3(-150, 400, 0), 110, "SAN") }, _ => 110, Same, 15);
        check(n == 0, "Bajadas: un círculo a un lado no se une");

        // 3. Dos lavabos (Ø40) a 625 mm con el tubo de la arqueta llegando a la mitad y el tramo dibujado a trozos: se
        //    reconstruye con una te.
        net = NetworkBuilder.Build(new[] { Seg(312, -1400, 312, 0) }, new NetworkBuilder.Settings());
        slopes = Flat(net);
        var circles = new[] { new RiserLinks.Circle(new P3(0, 0, 0), 40, "SAN"), new RiserLinks.Circle(new P3(625, 0, 0), 40, "SAN") };
        var pieces = new List<CadSegment> { Seg(260, 20, 350, 20), Seg(260, -20, 350, -20), Seg(170, 20, 174, 20) };
        var added = RiserLinks.BridgePairs(net, slopes, circles, pieces, Same, 15);
        var tee = net.Junctions.FirstOrDefault(j => j.Kind == JunctionKind.Te);
        check(added.Count == 2 && tee != null && tee.Point.DistanceTo(new P3(312, 0, 0)) < 0.5 &&
              slopes.Pipes[added[0].Segment].Start.Z > slopes.Pipes[added[0].Segment].End.Z,
            "Bajadas: tramo entre dos lavabos reconstruido con te, bajando hacia el tubo que llega");

        // 4. Sin trazos dibujados entre los dos círculos, no se inventa el tramo.
        net = NetworkBuilder.Build(new[] { Seg(312, -1400, 312, 0) }, new NetworkBuilder.Settings());
        slopes = Flat(net);
        added = RiserLinks.BridgePairs(net, slopes, circles, new List<CadSegment>(), Same, 15);
        check(added.Count == 0, "Bajadas: sin nada dibujado entre las dos, no se une");
    }
}
