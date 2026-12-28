using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Tables;
using CadMepRevit.Core;
using CSMath;

/// <summary>
/// ISO-REV › Mapeado (sintético): una vivienda tipo de saneamiento (colector de 2 m, ramal de 0,8 m, bajante y desagüe)
/// repetida en el mapeado de una planta tal cual, girada 180°, en espejo y girada 90°, cada una con sus muros y los círculos
/// de sus verticales; y otra vivienda con una red distinta. Se deben encontrar las cuatro, cada una con su giro y su espejo,
/// y la quinta debe quedar como zona sin tipo. Escribe «mapeado_planta.dxf».
/// </summary>
public static class FloorMappingTests
{
    public static void Run(Action<bool, string> check, string folder)
    {
        Console.WriteLine("2w5) ISO-REV › Mapeado: viviendas tipo repartidas por la planta");
        var type = IsometricReader.Read(CadReader.Read(IsoRobustnessTests.Draw(folder, "isometrico_tipo_mapeado.dxf", 1, copies: 1)), k => k == MepKind.Tuberia);
        check(type.Count == 1, $"Mapeado: el isométrico tipo se lee ({type.Count})");
        if (type.Count != 1) return;
        var view = type[0];
        var stack = view.Stacks.FirstOrDefault()?.Point ?? new P3(0, 0, 0);

        // Viviendas: (giro, espejo, desplazamiento) del punto local del isométrico al mapeado.
        var homes = new (double Angle, bool Mirror, double Dx, double Dy)[]
        {
            (0, false, 10000, 5000), (180, false, 32000, 6000), (0, true, 10000, 20000), (90, false, 32000, 18000)
        };
        var doc = new CadDocument();
        doc.Header.InsUnits = ACadSharp.Types.Units.UnitsType.Millimeters;
        var layers = new Dictionary<string, Layer>();
        Layer L(string n) { if (!layers.TryGetValue(n, out var l)) { l = new Layer(n); doc.Layers.Add(l); layers[n] = l; } return l; }
        void Line(string layer, (double X, double Y) a, (double X, double Y) b) =>
            doc.Entities.Add(new Line { Layer = L(layer), StartPoint = new XYZ(a.X, a.Y, 0), EndPoint = new XYZ(b.X, b.Y, 0) });
        void Walls(double cx, double cy)
        {
            var c = new[] { (cx - 3500, cy - 3000), (cx + 3500, cy - 3000), (cx + 3500, cy + 3000), (cx - 3500, cy + 3000) };
            for (int i = 0; i < 4; i++) Line("A-WALL", c[i], c[(i + 1) % 4]);
        }
        foreach (var h in homes)
        {
            var m = new FloorMatch(0, "", h.Mirror, h.Angle, h.Dx, h.Dy, 1);
            foreach (var p in view.Pipes.Where(p => !p.IsVertical))
                Line("SANEAMIENTO RESIDUALES", m.Apply(p.Start.X, p.Start.Y), m.Apply(p.End.X, p.End.Y));
            foreach (var p in view.Pipes.Where(p => p.IsVertical))
            {
                var c = m.Apply(p.Start.X, p.Start.Y);
                doc.Entities.Add(new Circle { Layer = L("SANEAMIENTO RESIDUALES"), Center = new XYZ(c.X, c.Y, 0), Radius = 55 });
            }
            var center = m.Apply(1000, 400);
            Walls(center.X, center.Y);
        }
        // Otra vivienda con otra red (una U de 3 m): sin tipo.
        Line("SANEAMIENTO RESIDUALES", (50000, 5000), (53000, 5000));
        Line("SANEAMIENTO RESIDUALES", (53000, 5000), (53000, 7500));
        Line("SANEAMIENTO RESIDUALES", (53000, 7500), (50000, 7500));
        Walls(51500, 6250);
        string file = Path.Combine(folder, "mapeado_planta.dxf");
        using (var w = new DxfWriter(file, doc, false)) w.Write();

        var floor = FloorMapping.ReadFloor(CadReader.Read(file), MepKind.Tuberia);
        var notes = new List<string>();
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var found = FloorMapping.Find(floor, type, notes);
        string Describe(FloorMatch m) => $"{(m.Mirrored ? "espejo " : "")}{m.AngleDeg:0}° bajante en ({m.Apply(stack.X, stack.Y).X:0}, {m.Apply(stack.X, stack.Y).Y:0}) {m.Score:P0}";
        check(found.Count == homes.Length, $"Mapeado: las {homes.Length} viviendas iguales se encuentran ({found.Count}: {string.Join(" | ", found.Select(Describe))}) en {sw.Elapsed.TotalSeconds:0.0} s");
        foreach (var h in homes)
        {
            var expected = new FloorMatch(0, "", h.Mirror, h.Angle, h.Dx, h.Dy, 1).Apply(stack.X, stack.Y);
            var hit = found.FirstOrDefault(m => Math.Abs(m.Apply(stack.X, stack.Y).X - expected.X) < 60 && Math.Abs(m.Apply(stack.X, stack.Y).Y - expected.Y) < 60);
            // Comprobación con dos puntos más de la red: la vivienda queda entera en su sitio (giro y espejo correctos).
            bool whole = hit is not null && view.Pipes.All(p =>
            {
                var a = hit.Apply(p.End.X, p.End.Y);
                var b = new FloorMatch(0, "", h.Mirror, h.Angle, h.Dx, h.Dy, 1).Apply(p.End.X, p.End.Y);
                return Math.Abs(a.X - b.X) < 60 && Math.Abs(a.Y - b.Y) < 60;
            });
            check(whole, $"Mapeado: vivienda {(h.Mirror ? "en espejo" : $"girada {h.Angle:0}°")} en su sitio, con la red entera bien orientada " +
                         $"({(hit is null ? "no encontrada" : Describe(hit))})");
        }
        var uncovered = FloorMapping.Uncovered(floor, found, type);
        check(uncovered.Count == 1 && Math.Abs(uncovered[0].X - 51900) < 1500 && Math.Abs(uncovered[0].Y - 6250) < 1500,
            $"Mapeado: la vivienda con otra red queda como zona sin tipo ({string.Join(" | ", uncovered.Select(u => $"({u.X:0}, {u.Y:0}) {u.LengthMm:0} mm"))})");

        // La vivienda en espejo, modelada: la red tipo con la y cambiada de signo (mismas alturas y diámetros).
        var mirrored = view.Mirrored("espejo");
        check(mirrored.Pipes.Count == view.Pipes.Count && mirrored.Pipes.Zip(view.Pipes).All(x => x.First.Start.Y == -x.Second.Start.Y &&
              x.First.Start.Z == x.Second.Start.Z && x.First.DiameterMm == x.Second.DiameterMm) && mirrored.Fixtures.Count == view.Fixtures.Count,
            "Mapeado: la vivienda en espejo conserva tramos, alturas, diámetros y aparatos");
        RunElectric(check, folder);
        RunBlocks(check, folder, view);
    }

    /// <summary>
    /// Mapeado de dos bloques de viviendas separados 100 m, sin muros dibujados (solo la instalación): las viviendas de los
    /// dos bloques se encuentran donde están dibujadas.
    /// </summary>
    private static void RunBlocks(Action<bool, string> check, string folder, IsoView view)
    {
        var homes = new (double Angle, bool Mirror, double Dx, double Dy)[] { (0, false, 10000, 5000), (0, true, 10000, 15000), (90, false, 110000, 5000), (0, false, 112000, 15000) };
        var doc = new CadDocument();
        doc.Header.InsUnits = ACadSharp.Types.Units.UnitsType.Millimeters;
        var layer = new Layer("SANEAMIENTO RESIDUALES"); doc.Layers.Add(layer);
        foreach (var h in homes)
        {
            var m = new FloorMatch(0, "", h.Mirror, h.Angle, h.Dx, h.Dy, 1);
            foreach (var p in view.Pipes.Where(p => !p.IsVertical))
            {
                var a = m.Apply(p.Start.X, p.Start.Y); var b = m.Apply(p.End.X, p.End.Y);
                doc.Entities.Add(new Line { Layer = layer, StartPoint = new XYZ(a.X, a.Y, 0), EndPoint = new XYZ(b.X, b.Y, 0) });
            }
        }
        string file = Path.Combine(folder, "mapeado_dos_bloques.dxf");
        using (var w = new DxfWriter(file, doc, false)) w.Write();
        var found = FloorMapping.Find(FloorMapping.ReadFloor(CadReader.Read(file), MepKind.Tuberia), new[] { view }, new List<string>());
        check(found.Count == 4 && found.Count(m => m.Center.X > 100000) == 2,
            $"Mapeado: dos bloques de viviendas sin muros, a 100 m uno de otro: las 4 viviendas, 2 en cada bloque ({string.Join(" | ", found.Select(m => $"({m.Center.X / 1000:0.0}; {m.Center.Y / 1000:0.0}) m"))})");
    }

    /// <summary>
    /// Electricidad: 8 puntos de una vivienda tipo (con 120 mm de error, como un isométrico real) repetidos en un mapeado tal
    /// cual, girados 180° y en espejo, cada uno dibujado como un cuadradito en una capa de electricidad, con sus muros.
    /// </summary>
    private static void RunElectric(Action<bool, string> check, string folder)
    {
        var type = new List<(double X, double Y)> { (0, 0), (1500, 0), (3000, 200), (3000, 2500), (800, 3200), (0, 2000), (2200, 1200), (400, 3600) };
        var homes = new (double Angle, bool Mirror, double Dx, double Dy)[] { (0, false, 10000, 5000), (180, false, 30000, 9000), (0, true, 10000, 20000) };
        var doc = new CadDocument();
        doc.Header.InsUnits = ACadSharp.Types.Units.UnitsType.Millimeters;
        var layers = new Dictionary<string, Layer>();
        Layer L(string n) { if (!layers.TryGetValue(n, out var l)) { l = new Layer(n); doc.Layers.Add(l); layers[n] = l; } return l; }
        void Line(string layer, (double X, double Y) a, (double X, double Y) b) =>
            doc.Entities.Add(new Line { Layer = L(layer), StartPoint = new XYZ(a.X, a.Y, 0), EndPoint = new XYZ(b.X, b.Y, 0) });
        foreach (var h in homes)
        {
            var m = new FloorMatch(0, "", h.Mirror, h.Angle, h.Dx, h.Dy, 1);
            int i = 0;
            foreach (var p in type)
            {
                var q = m.Apply(p.X + (i % 2 == 0 ? 120 : -80), p.Y + (i % 3 == 0 ? -100 : 60));
                i++;
                var c = new[] { (q.X - 100, q.Y - 100), (q.X + 100, q.Y - 100), (q.X + 100, q.Y + 100), (q.X - 100, q.Y + 100) };
                for (int k = 0; k < 4; k++) Line("E-ELEC-FIXT", c[k], c[(k + 1) % 4]);
            }
            var w = new[] { m.Apply(-500, -500), m.Apply(3500, -500), m.Apply(3500, 4000), m.Apply(-500, 4000) };
            for (int k = 0; k < 4; k++) Line("A-WALL", w[k], w[(k + 1) % 4]);
        }
        string file = Path.Combine(folder, "mapeado_electricidad.dxf");
        using (var wr = new DxfWriter(file, doc, false)) wr.Write();
        var floor = CadReader.Read(file);
        var symbols = FloorMapping.ElectricSymbols(floor);
        var walls = FloorMapping.ReadFloor(floor, MepKind.Tuberia).Walls;
        var found = FloorMapping.FindDevices(symbols, walls, new List<(string, List<(double X, double Y)>)> { ("TIPO E", type) }, new List<string>(), FloorMapping.MinDeviceScore);
        check(symbols.Count == 24, $"Mapeado electricidad: los 24 símbolos dibujados se reconocen ({symbols.Count})");
        bool all = found.Count == 3 && homes.All(h =>
        {
            var e = new FloorMatch(0, "", h.Mirror, h.Angle, h.Dx, h.Dy, 1).Apply(3000, 2500);
            return found.Any(m => m.Mirrored == h.Mirror && Math.Abs(m.Apply(3000, 2500).X - e.X) < 200 && Math.Abs(m.Apply(3000, 2500).Y - e.Y) < 200);
        });
        check(all, $"Mapeado electricidad: las 3 viviendas (tal cual, girada 180° y en espejo) en su sitio ({string.Join(" | ", found.Select(m => $"{(m.Mirrored ? "espejo " : "")}{m.AngleDeg:0}° ({m.Dx:0}, {m.Dy:0}) {m.Score:P0}"))})");
    }
}
