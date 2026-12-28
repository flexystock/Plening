using CadMepRevit.Core;

/// <summary>
/// Uniones de saneamiento del isométrico que Revit no sabe hacer tal como están dibujadas (<see cref="IsoJoins"/>):
/// <list type="bullet">
/// <item>dos colectores que llegan a la bajante en el mismo punto: el pequeño baja con su red y entra con su propia te;</item>
/// <item>el bote sifónico (desagües + salida + tapa al suelo en un punto) pasa a ser una pieza y los tubos acaban en ella;</item>
/// <item>sin injerto en Y, los ramales que llegan a 45° giran a 90° antes del colector (largos) o salen a 90° desde el pie
/// de su bajada (cortos), y la red resultante solo tiene tes a 90°.</item>
/// </list>
/// </summary>
public static class IsoJoinsTests
{
    public static void Run(Action<bool, string> check)
    {
        Console.WriteLine("2w3) ISO-REV saneamiento: llegadas dobles a la bajante, bote sifónico y ramales a 45°");
        RunArrivals(check);
        RunTrap(check);
        RunSquare(check);
        RunShortLinks(check);
    }

    private static IsoPipe P(double x1, double y1, double z1, double x2, double y2, double z2, double d) =>
        new("SAN", new P3(x1, y1, z1), new P3(x2, y2, z2), d, "rótulo", 0.02, false);

    private static void RunArrivals(Action<bool, string> check)
    {
        var view = new IsoView { Title = "prueba", Layer = "SAN", Gravity = true };
        view.Pipes.Add(P(0, 800, 0, 0, 800, -434, 110));          // bajada del inodoro
        view.Pipes.Add(P(0, 800, -434, 0, 0, -450, 110));         // colector del inodoro
        view.Pipes.Add(P(2000, 0, 500, 2000, 0, -410, 50));       // bajada del fregadero
        view.Pipes.Add(P(2000, 0, -410, 0, 0, -450, 75));         // colector de la cocina
        view.Fixtures.Add(new IsoFixture("INODORO", new P3(0, 800, 0), 110, 0, "INODORO"));
        view.Fixtures.Add(new IsoFixture("FREGADERO", new P3(2000, 0, 500), 50, 500, "FREGADERO"));
        view.Stacks.Add(new IsoStack("BF-1", 0, new P3(0, 0, -450), 110, false));
        IsoJoins.Apply(view, false);
        double step = IsoJoins.ArrivalStepMm(110);
        var kitchen = view.Pipes.First(p => p.DiameterMm == 75);
        var toilet = view.Pipes.First(p => p.DiameterMm == 110 && !p.IsVertical);
        var sink = view.Pipes.First(p => p.DiameterMm == 50);
        check(Math.Abs(Math.Min(toilet.Start.Z, toilet.End.Z) + 450) < 1, "llegada doble: el colector mayor (Ø110) entra a su cota");
        check(Math.Abs(Math.Min(kitchen.Start.Z, kitchen.End.Z) + 450 + step) < 1, $"llegada doble: el de Ø75 baja {step:0} mm con su red");
        check(Math.Abs(Math.Max(sink.Start.Z, sink.End.Z) - 500) < 1 && Math.Abs(Math.Min(sink.Start.Z, sink.End.Z) + 410 + step) < 1,
            "llegada doble: la bajada del fregadero se alarga por abajo y el aparato no se mueve");
        check(Math.Abs(view.Stacks[0].Point.Z + 450 + step) < 1, "llegada doble: la bajante empieza bajo la llegada más baja");
        var net = Network(view.Pipes.Concat(view.StackPieces(3000)));
        check(net.Junctions.Count(j => j.Kind == JunctionKind.Te) == 2 && net.Junctions.All(j => j.Kind != JunctionKind.NoAdmitida),
            "llegada doble: dos tes en la bajante, ningún nudo de cuatro tubos");
    }

    private static void RunTrap(Action<bool, string> check)
    {
        var view = new IsoView { Title = "prueba", Layer = "SAN", Gravity = true };
        var t = new P3(0, 1500, -420);
        view.Pipes.Add(P(-600, 1500, -410, t.X, t.Y, t.Z, 40));   // lavabo
        view.Pipes.Add(P(-400, 1900, -405, t.X, t.Y, t.Z, 50));   // bañera (en diagonal)
        view.Pipes.Add(P(t.X, t.Y, t.Z, 600, 1500, -432, 110));   // salida
        view.Pipes.Add(P(t.X, t.Y, t.Z, t.X, t.Y, 0, 50));        // tapa al suelo
        IsoJoins.Apply(view, true);
        check(view.Traps.Count == 1 && view.Traps[0].Point.DistanceTo(t) < 1, "bote sifónico: una pieza en el nudo de cuatro tubos");
        check(view.Pipes.Count == 3 && view.Pipes.All(p => !p.IsVertical), "bote sifónico: la tapa vertical deja de ser un tubo");
        check(view.Pipes.All(p => Math.Abs(Math.Min(Xy(p.Start, t), Xy(p.End, t)) - IsoJoins.DefaultTrapDiameterMm / 2) < 1),
            "bote sifónico: los tubos acaban en su pared");
        check(Math.Abs(view.Traps[0].TopZ) < 1 && view.Traps[0].BottomZ < t.Z, "bote sifónico: del fondo bajo los tubos hasta la tapa en el suelo");
        check(Network(view.Pipes).Junctions.Count == 0, "bote sifónico: ningún nudo sin unir");
    }

    private static void RunSquare(Action<bool, string> check)
    {
        var pipes = new List<IsoPipe>
        {
            P(2400, 0, -402, 1200, 0, -426, 75),                    // colector (aguas arriba)
            P(1200, 0, -426, 600, 0, -438, 75),
            P(600, 0, -438, 0, 0, -450, 75),
            P(1200, 0, -426, 1800, -600, -409, 50),                 // ramal largo a 45°
            P(600, 0, -438, 800, -200, -425, 50),                   // ramal corto a 45°
        };
        var (squared, notes) = IsoJoins.SquareObliqueBranches(pipes, true);
        check(notes.Count == 2, $"ramales a 45°: dos cambios anotados ({notes.Count})");
        check(notes.Any(n => n.Contains("gira a 90°")) && notes.Any(n => n.Contains("sale a 90°")),
            "ramales a 45°: el largo gira antes del colector y el corto sale a 90° desde el pie de su bajada");
        var net = Network(squared);
        var tees = net.Junctions.Where(j => j.Kind == JunctionKind.Te).ToList();
        check(tees.Count == 2 && tees.All(j => Branch(j, net) < 0.02), "ramales a 45°: dos tes, las dos a 90° del colector");
        check(squared.All(p => p.IsVertical || Math.Abs(p.End.Z - p.Start.Z) > 0), "ramales a 45°: ningún tramo horizontal sin pendiente");
        check(squared.Where(p => p.DiameterMm == 50).All(p => Math.Max(p.Start.Z, p.End.Z) > -426),
            "ramales a 45°: los ramales siguen cayendo hacia el colector");
        // Con un ramal que ya llega a 90°, nada cambia.
        var straight = new List<IsoPipe> { P(1200, 0, -426, 0, 0, -450, 75), P(2400, 0, -402, 1200, 0, -426, 75), P(1200, 0, -426, 1200, -600, -414, 50) };
        check(IsoJoins.SquareObliqueBranches(straight, true).Notes.Count == 0, "ramales a 45°: un ramal a 90° no se toca");
    }

    private static NetworkResult Network(IEnumerable<IsoPipe> pipes)
    {
        int i = 0;
        var input = pipes.Select(p => new CadSegment { Layer = "SAN", Start = p.Start, End = p.End, Source = "ISOMETRICO", EntityIndex = i++, WidthMm = p.DiameterMm }).ToList();
        return NetworkBuilder.Build(input, new NetworkBuilder.Settings
        {
            UnitToMm = 1, ToleranceMm = PlanDefaults.ToleranceMm, MinLengthMm = PlanDefaults.MinLengthMm, FlattenZ = false, MaxJogMm = 0
        });
    }

    /// <summary>|cos| entre el ramal y el colector de una te (0 = perpendicular).</summary>
    private static double Branch(Junction j, NetworkResult net)
    {
        P3 Out((int Segment, bool AtStart) e)
        {
            var s = net.Segments[e.Segment];
            return (e.AtStart ? s.End - s.Start : s.Start - s.End).Normalized();
        }
        return Math.Abs(Out(j.Ordered[0]).Dot(Out(j.Ordered[2])));
    }

    private static double Xy(P3 a, P3 b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    /// <summary>
    /// Tramo Ø110 de 148 mm entre un codo de 90° y otro de 45° (como en un isométrico real): las dos piezas ocupan unos
    /// 196 mm y Revit no crea la segunda. Se alarga lo justo moviendo el lado libre más corto, sin cambiar ángulos.
    /// </summary>
    private static void RunShortLinks(Action<bool, string> check)
    {
        double c = Math.Sqrt(0.5);
        var p1 = new IsoPipe("SAN", new P3(0, -425, -400), new P3(0, 0, -400), 110, "", 0, false);
        var p2 = new IsoPipe("SAN", new P3(0, 0, -400), new P3(148, 0, -400), 110, "", 0, false);
        var p3 = new IsoPipe("SAN", new P3(148, 0, -400), new P3(148 + 293 * c, 293 * c, -400), 110, "", 0, false);
        var (pipes, notes) = IsoJoins.LengthenShortLinks(new[] { p1, p2, p3 });
        var q2 = pipes[1]; var q3 = pipes[2];
        bool longer = Math.Abs(q2.Length - 196) < 1;
        bool sameAngles = Math.Abs(q3.Length - 293) < 0.5 && q3.Start.DistanceTo(q2.End) < 0.01 && Math.Abs((q3.End.X - q3.Start.X) - 293 * c) < 0.5 &&
                          pipes[0].Start.DistanceTo(p1.Start) < 0.01;
        check(longer && sameAngles && notes.Count == 1,
            $"ISO-REV: tramo Ø110 de 148 mm entre dos codos se alarga a {q2.Length:0} mm (196) moviendo el ramal libre más corto, mismos ángulos ({string.Join(" | ", notes)})");
        // Con una válvula en el ramal libre, ese lado no se mueve: se mueve el otro.
        var (withValve, _) = IsoJoins.LengthenShortLinks(new[] { p1, p2, p3 }, new[] { new P3(148 + 100 * c, 100 * c, -400) });
        check(withValve[2].Start.DistanceTo(p3.Start) < 0.01 && Math.Abs(withValve[1].Length - 196) < 1 && withValve[0].End.DistanceTo(p1.End) > 40,
            "ISO-REV: con una válvula en un lado, el tramo corto se alarga moviendo el otro");

        // Conductos: bajada Ø80 de 100 mm hasta una boca (el codo no cabe): se quita; una de 600 mm se queda.
        var duct = new IsoPipe("VENT", new P3(0, 0, 2500), new P3(2460, 0, 2500), 80, "", 0, false);
        var shortDrop = new IsoPipe("VENT", new P3(2460, 0, 2400), new P3(2460, 0, 2500), 80, "", 0, false);
        var longDrop = new IsoPipe("VENT", new P3(0, 0, 1900), new P3(0, 0, 2500), 80, "", 0, false);
        var (trimmed, dropNotes) = IsoJoins.TrimShortDrops(new[] { duct, shortDrop, longDrop });
        check(trimmed.Count == 2 && !trimmed.Contains(shortDrop) && trimmed.Contains(longDrop) && dropNotes.Count == 1,
            $"ISO-REV conductos: la bajada de 100 mm a una boca (más corta que su codo) se quita; la de 600 mm se queda ({string.Join(" | ", dropNotes)})");
    }
}
