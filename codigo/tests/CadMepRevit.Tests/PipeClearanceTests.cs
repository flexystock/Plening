using CadMepRevit.Core;

/// <summary>Tuberías de redes distintas que se cruzan a la misma cota (15-12-2026). Unidades: mm.</summary>
public static class PipeClearanceTests
{
    private static NetSegment Pipe(int index, double ax, double ay, double bx, double by) =>
        new() { Layer = "SAN", Index = index, Start = new P3(ax, ay, 0), End = new P3(bx, by, 0) };

    public static void Run(Action<bool, string> check)
    {
        Console.WriteLine("2ab) Cruces de tuberías a la misma cota: la red de altura supuesta baja lo justo");

        var a = Pipe(0, -3000, 0, 3000, 0);
        var bb = Pipe(1, 0, -3000, 0, 3000);

        SlopeSolution Solution(string refA, string refB)
        {
            var s = new SlopeSolution();
            s.Pipes[0] = new SlopedPipe(new P3(-3000, 0, -600), new P3(3000, 0, -660), 0.01, 1);   // en el cruce, −630
            s.Pipes[1] = new SlopedPipe(new P3(0, -3000, -600), new P3(0, 3000, -720), 0.02, 2);   // en el cruce, −660
            s.Networks.Add(new SlopeNetwork(1, new[] { 0 }, refA, -600, -600, -660, false));
            s.Networks.Add(new SlopeNetwork(2, new[] { 1 }, refB, -600, -600, -720, false));
            return s;
        }

        // 1. Las dos de altura supuesta: baja la que ya va más baja (la 2) hasta 110 + 50 mm por debajo de la otra.
        var sol = Solution("SUPUESTA, eje más alto de red enterrada; revisar", "SUPUESTA, eje más alto de red enterrada; revisar");
        var res = PipeClearance.Resolve(new[] { a, bb }, sol, _ => 110, 10);
        double zb = (sol.Pipes[1].Start.Z + sol.Pipes[1].End.Z) / 2, za = (sol.Pipes[0].Start.Z + sol.Pipes[0].End.Z) / 2;
        check(res.Moves.Count == 1 && res.Moves[0].Network == 2 && Math.Abs((za - zb) - 160) < 0.5 &&
              Math.Abs(sol.Pipes[1].End.Z - sol.Pipes[1].Start.Z + 120) < 0.01,
            $"Cruces: la red más baja baja entera hasta pasar por debajo con 5 cm de holgura (separación {za - zb:0} mm, pendiente igual)");

        // 2. Con cota escrita en la más baja: se mueve la otra, que pasa por debajo.
        sol = Solution("SUPUESTA, eje más alto de red enterrada; revisar", "cota escrita en el plano");
        res = PipeClearance.Resolve(new[] { a, bb }, sol, _ => 110, 10);
        za = (sol.Pipes[0].Start.Z + sol.Pipes[0].End.Z) / 2; zb = (sol.Pipes[1].Start.Z + sol.Pipes[1].End.Z) / 2;
        check(res.Moves.Count == 1 && res.Moves[0].Network == 1 && Math.Abs((zb - za) - 160) < 0.5,
            "Cruces: si la más baja tiene cota en el plano, la otra pasa por debajo de ella");

        // 3. Las dos con cota en el plano: no se mueve nada y se avisa.
        sol = Solution("cota escrita en el plano", "cota escrita en el plano");
        res = PipeClearance.Resolve(new[] { a, bb }, sol, _ => 110, 10);
        check(res.Moves.Count == 0 && res.Notes.Count == 1, "Cruces: con las dos cotas del plano se avisa y no se cambia nada");
    }
}
