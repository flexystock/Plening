using CadMepRevit.Core;

/// <summary>Etiquetado nuevo: dónde va cada etiqueta (docs/ESPEC_ETIQUETADO_2026-12-14.md). Unidades: mm.</summary>
public static class TagPlacementTests
{
    private static readonly TagRules Rules = new(Gap: 50, Step: 50, LeaderFrom: 200, MaxDistance: 1000, Clearance: 10);

    private static TagRequest Run(double ax, double ay, double bx, double by, double half, double w = 400, double h = 120)
    {
        double len = Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
        return new TagRequest((ax + bx) / 2, (ay + by) / 2, (bx - ax) / len, (by - ay) / len, len, half, null, w, h);
    }

    private static TagScene SceneWith(params (double Ax, double Ay, double Bx, double By, double Half)[] runs)
    {
        var s = new TagScene(500);
        foreach (var r in runs) s.AddSegment(r.Ax, r.Ay, r.Bx, r.By, r.Half);
        return s;
    }

    public static void Run(Action<bool, string> check)
    {
        Console.WriteLine("2y) Etiquetado: sitio para cada etiqueta, sin pisar nada");

        // 1. Tubería horizontal sola: encima, en el centro, sin directriz.
        var scene = SceneWith((0, 0, 3000, 0, 25));
        var spot = TagPlacer.Place(scene, Run(0, 0, 3000, 0, 25), Rules);
        check(spot is { Leader: false } && Math.Abs(spot.X - 1500) < 1 && spot.Y > 0 && Math.Abs(spot.Y - (25 + 50 + 60)) < 1,
            $"Etiquetado: tubería sola, etiqueta encima y centrada, sin directriz ({spot})");

        // 2. Tubería vertical: a la izquierda.
        scene = SceneWith((0, 0, 0, 3000, 25));
        spot = TagPlacer.Place(scene, Run(0, 0, 0, 3000, 25, w: 120, h: 400), Rules);
        check(spot is { Leader: false } && spot.X < 0 && Math.Abs(spot.Y - 1500) < 1, $"Etiquetado: tubería vertical, a su izquierda ({spot})");

        // 3. Un texto encima del centro: se desliza a lo largo del tramo o pasa debajo, sin directriz.
        scene = SceneWith((0, 0, 3000, 0, 25));
        scene.AddBox(new Box2(1200, 50, 1800, 400));
        spot = TagPlacer.Place(scene, Run(0, 0, 3000, 0, 25), Rules);
        check(spot != null && !spot.Leader && !Box2.Around(spot.X, spot.Y, 400, 120).Overlaps(new Box2(1200, 50, 1800, 400)),
            $"Etiquetado: un texto encima, la etiqueta no lo pisa y sigue sin directriz ({spot})");

        // 4. Dos tuberías paralelas a 150 mm: sus etiquetas no se pisan entre sí ni pisan las tuberías.
        scene = SceneWith((0, 0, 3000, 0, 25), (0, 150, 3000, 150, 25));
        var a = TagPlacer.Place(scene, Run(0, 0, 3000, 0, 25), Rules);
        var b = TagPlacer.Place(scene, Run(0, 150, 3000, 150, 25), Rules);
        bool sinSolape = a != null && b != null && !Box2.Around(a.X, a.Y, 400, 120).Overlaps(Box2.Around(b.X, b.Y, 400, 120)) &&
                         new[] { a, b }.All(p => !TagScene.SegmentHitsBox(0, 0, 3000, 0, Box2.Around(p.X, p.Y, 400, 120).Grow(25)) &&
                                                 !TagScene.SegmentHitsBox(0, 150, 3000, 150, Box2.Around(p.X, p.Y, 400, 120).Grow(25)));
        check(sinSolape, $"Etiquetado: dos tuberías juntas, etiquetas sin pisarse ni pisar las tuberías ({a} | {b})");

        // 5. Todo ocupado cerca: se aleja con directriz.
        scene = SceneWith((0, 0, 1000, 0, 25));
        scene.AddBox(new Box2(-200, -450, 1200, -30));
        scene.AddBox(new Box2(-200, 30, 1200, 450));
        spot = TagPlacer.Place(scene, Run(0, 0, 1000, 0, 25), Rules);
        check(spot is { Leader: true } && spot.Distance > Rules.LeaderFrom, $"Etiquetado: sin sitio cerca, se aleja con directriz ({spot})");

        // 6. Sin sitio en toda la distancia máxima: no se coloca.
        scene = SceneWith((0, 0, 1000, 0, 25));
        scene.AddBox(new Box2(-3000, -3000, 4000, -30));
        scene.AddBox(new Box2(-3000, 30, 4000, 3000));
        check(TagPlacer.Place(scene, Run(0, 0, 1000, 0, 25), Rules) == null, "Etiquetado: sin sitio en la distancia máxima, no se coloca");

        // 7. Familia con algo a su derecha: la etiqueta va encima, sin taparla.
        scene = new TagScene(500);
        var simbolo = new Box2(-150, -150, 150, 150);
        scene.AddBox(simbolo);
        scene.AddBox(new Box2(160, -300, 900, 150));
        spot = TagPlacer.Place(scene, new TagRequest(0, 0, 0, 0, 0, 0, simbolo, 400, 120), Rules);
        check(spot is { Leader: false } && spot.Y > 150 && !Box2.Around(spot.X, spot.Y, 400, 120).Overlaps(simbolo),
            $"Etiquetado: familia con algo a la derecha, etiqueta encima sin taparla ({spot})");

        // 8. Muchas tuberías juntas (rejilla de 6 × 6): ninguna etiqueta pisa a otra ni a ninguna tubería.
        scene = new TagScene(500);
        var runs = new List<(double, double, double, double)>();
        for (int i = 0; i < 6; i++) { runs.Add((0, i * 600, 3000, i * 600)); runs.Add((i * 600 + 100, 3200, i * 600 + 100, 6200)); }
        foreach (var r in runs) scene.AddSegment(r.Item1, r.Item2, r.Item3, r.Item4, 25);
        var cajas = new List<Box2>();
        int colocadas = 0;
        foreach (var r in runs)
        {
            bool vertical = r.Item1 == r.Item3;
            var p = TagPlacer.Place(scene, Run(r.Item1, r.Item2, r.Item3, r.Item4, 25, vertical ? 120 : 400, vertical ? 400 : 120), Rules);
            if (p == null) continue;
            colocadas++;
            cajas.Add(Box2.Around(p.X, p.Y, vertical ? 120 : 400, vertical ? 400 : 120));
        }
        bool limpias = cajas.Select((c, i) => cajas.Skip(i + 1).All(o => !c.Overlaps(o))).All(x => x) &&
                       cajas.All(c => runs.All(r => !TagScene.SegmentHitsBox(r.Item1, r.Item2, r.Item3, r.Item4, c.Grow(25))));
        check(colocadas == runs.Count && limpias, $"Etiquetado: 12 tuberías juntas, {colocadas} etiquetas sin pisarse ni pisar tuberías");
    }
}
