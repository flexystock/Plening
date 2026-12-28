using CadMepRevit.Core;

/// <summary>
/// Arquetas de saneamiento (decisiones del 15-12-2026): los tubos acaban en su pared sin codo ni te dentro, la
/// profundidad sale de los tubos, y una arqueta dibujada con líneas y nombrada con un texto se reconoce. Unidades: mm.
/// </summary>
public static class DrainageChamberTests
{
    private static CadSegment Seg(double ax, double ay, double bx, double by, string layer = "SANEAMIENTO") =>
        new() { Layer = layer, Start = new P3(ax, ay, 0), End = new P3(bx, by, 0) };

    public static void Run(Action<bool, string> check)
    {
        Console.WriteLine("2aa) Arquetas: tubos hasta la pared, profundidad por los tubos, arquetas desde el texto");

        // 1. Medidas escritas: «40x40» en centímetros, «Ø60» redonda, «1000x1000» en milímetros.
        check(DrainageChambers.SizeFromText("Arqueta 40x40") is { X: 400, Y: 400, Round: false }, "Arquetas: «Arqueta 40x40» = 400×400 mm");
        check(DrainageChambers.SizeFromText("Pozo Ø60") is { X: 600, Round: true }, "Arquetas: «Pozo Ø60» = redonda de 600 mm");
        check(DrainageChambers.SizeFromText("Arqueta bombeo 1000x1000") is { X: 1000, Y: 1000 }, "Arquetas: «1000x1000» en milímetros");
        check(DrainageChambers.SizeFromText("Sumidero") is null, "Arquetas: sin medida escrita");

        // 2. Dos tubos que llegan al centro de una arqueta de 400×400 formando un codo: sin codo, cada uno hasta la pared,
        //    con su cota interpolada.
        var net = NetworkBuilder.Build(new[] { Seg(-3000, 0, 0, 0), Seg(0, 0, 0, -3000) }, new NetworkBuilder.Settings());
        check(net.Junctions.Count(j => j.Kind == JunctionKind.Codo) == 1, "Arquetas: antes, un codo en el centro de la arqueta");
        var slopes = new SlopeSolution();
        foreach (var s in net.Segments)
            slopes.Pipes[s.Index] = new SlopedPipe(s.Start with { Z = s.Start.X < -1 ? -500 : -600 }, s.End with { Z = s.End.Y < -1 ? -700 : -600 }, 0.02, 1);
        var chamber = new Footprint(0, 0, 0, 400, 400);
        var cut = DrainageChambers.CutNetwork(net, slopes, new[] { chamber }, _ => 110, _ => true, 10);
        check(cut.JunctionsRemoved == 1 && net.Junctions.Count == 0, "Arquetas: el codo de dentro se quita");
        check(cut.EndsTrimmed == 2 && net.Segments.All(s => !chamber.Contains(s.Start.X, s.Start.Y, -25) && !chamber.Contains(s.End.X, s.End.Y, -25)),
            "Arquetas: los dos tubos acaban en la pared (entran 2 cm para que se vean unidos)");
        var horizontal = net.Segments.First(s => Math.Abs(s.Start.Y) < 1 && Math.Abs(s.End.Y) < 1);
        var hp = slopes.Pipes[horizontal.Index];
        check(Math.Abs(hp.End.X + 180) < 0.5 && Math.Abs(hp.End.Z - (-500 + (-600 + 500) * 2820 / 3000.0)) < 0.5,
            $"Arquetas: el extremo en la pared conserva la pendiente (x {hp.End.X:0.#}, z {hp.End.Z:0.#})");
        // El más bajo: z en la pared −600·… menos el radio; profundidad con 10 cm de holgura.
        double lowest = cut.LowestBottomMm[0];
        check(Math.Abs(DrainageChambers.DepthFor(0, lowest) - Math.Ceiling((-lowest + 100) / 10) * 10) < 0.5 && lowest < -600,
            $"Arquetas: profundidad por el tubo más bajo ({DrainageChambers.DepthFor(0, lowest):0} mm)");

        // 3. Sumidero de 250 dentro de una arqueta de 400: manda la mayor.
        net = NetworkBuilder.Build(new[] { Seg(-3000, 0, 0, 0) }, new NetworkBuilder.Settings());
        cut = DrainageChambers.CutNetwork(net, null, new[] { new Footprint(0, 0, 0, 250, 250), new Footprint(0, 0, 0, 400, 400) }, _ => 110, _ => true, 10);
        check(Math.Abs(net.Segments[0].End.X + 180) < 0.5, $"Arquetas: sumidero dentro de arqueta, el tubo acaba en la pared de la mayor (x {net.Segments[0].End.X:0})");

        // 3b. Tubo que llega en diagonal (45°): entra en la pared lo que separa su borde del eje (r·tan 45° = 55) + 2 cm.
        net = NetworkBuilder.Build(new[] { Seg(-2000, -2000, 0, 0) }, new NetworkBuilder.Settings());
        DrainageChambers.CutNetwork(net, null, new[] { chamber }, _ => 110, _ => true, 10);
        double into = (net.Segments[0].End.X + 200);   // lo que pasa de la pared x = -200 (y igual en y)
        check(Math.Abs(into - 75 / Math.Sqrt(2)) < 1, $"Arquetas: en diagonal toda la sección llega a la pared (entra {into * Math.Sqrt(2):0} mm)");

        // 3c. Tubo suelto que acaba 15 cm antes de la arqueta y apunta a ella: se alarga hasta la pared.
        net = NetworkBuilder.Build(new[] { Seg(-3000, 0, -350, 0) }, new NetworkBuilder.Settings());
        cut = DrainageChambers.CutNetwork(net, null, new[] { chamber }, _ => 110, _ => true, 10);
        check(cut.EndsTrimmed == 1 && Math.Abs(net.Segments[0].End.X + 180) < 0.5, $"Arquetas: el tubo que se quedaba corto llega a la pared (x {net.Segments[0].End.X:0})");

        // 3d. Un tubo suelto que acaba lejos (1 m) de la arqueta no se alarga.
        net = NetworkBuilder.Build(new[] { Seg(-3000, 0, -1200, 0) }, new NetworkBuilder.Settings());
        cut = DrainageChambers.CutNetwork(net, null, new[] { chamber }, _ => 110, _ => true, 10);
        check(cut.EndsTrimmed == 0 && Math.Abs(net.Segments[0].End.X + 1200) < 0.5, "Arquetas: lejos de la arqueta no se alarga");

        // 4. Un tubo lejos de la arqueta no se toca.
        net = NetworkBuilder.Build(new[] { Seg(-3000, 2000, 3000, 2000) }, new NetworkBuilder.Settings());
        cut = DrainageChambers.CutNetwork(net, null, new[] { chamber }, _ => 110, _ => true, 10);
        check(cut.EndsTrimmed == 0 && cut.PassThrough == 0 && Math.Abs(net.Segments[0].Length - 6000) < 0.5, "Arquetas: un tubo que no llega no cambia");

        // 5. El contorno de la arqueta dibujado en la capa de la tubería no es tubo.
        var input = new List<CadSegment> { Seg(-200, -200, 200, -200), Seg(200, -200, 200, 200), Seg(-3000, 0, -200, 0) };
        int removed = DrainageChambers.RemoveOutlines(input, new[] { chamber }, 10);
        check(removed == 2 && input.Count == 1, "Arquetas: el contorno dibujado no se modela como tubo");

        // 6. Arqueta dibujada con cuatro líneas y nombrada con un texto «Arqueta 40x40»: se crea el bloque equivalente.
        var d = new CadDrawing();
        d.Segments.AddRange(new[] { Seg(1000, 1000, 1390, 1000, "A-DETL"), Seg(1390, 1000, 1390, 1390, "A-DETL"),
                                    Seg(1390, 1390, 1000, 1390, "A-DETL"), Seg(1000, 1390, 1000, 1000, "A-DETL") });
        d.Texts.Add(new CadText { Layer = "TEXTOS", Value = "Arqueta 40x40", Position = new P3(1500, 1600, 0) });
        int added = DrainageChambers.AddFromTexts(d, 1);
        var made = d.Blocks.FirstOrDefault();
        check(added == 1 && made?.Footprint is { } mf && Math.Abs(mf.CenterX - 1195) < 1 && Math.Abs(mf.SizeX - 400) < 1 && DrainageChambers.IsChamber(made),
            $"Arquetas: dibujada con líneas + texto → bloque de arqueta ({made?.BlockName})");

        // 7. Con un bloque de arqueta al lado, el texto no crea otra.
        d.Blocks.Clear();
        d.Blocks.Add(new CadBlockRef { Layer = "SANEAMIENTO", BlockName = "Arqueta de paso 400x400", Position = new P3(1195, 1195, 0),
                                       Footprint = new Footprint(1195, 1195, 0, 400, 400) });
        check(DrainageChambers.AddFromTexts(d, 1) == 0, "Arquetas: el texto de una arqueta con bloque no crea otra");

        // 8. Un texto sin nada dibujado cerca no crea nada.
        var empty = new CadDrawing();
        empty.Texts.Add(new CadText { Layer = "TEXTOS", Value = "Sumidero", Position = new P3(0, 0, 0) });
        check(DrainageChambers.AddFromTexts(empty, 1) == 0, "Arquetas: sin dibujo cerca, no se inventa ninguna");
    }
}
