using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Tables;
using CadMepRevit.Core;
using CSMath;

/// <summary>
/// ISO-REV con dibujos de otras oficinas (sintéticos):
/// <list type="bullet">
/// <item>El mismo isométrico de saneamiento dibujado en milímetros y en metros se lee igual (antes, en metros, la tolerancia
/// de unión era de 2 m y se fundían todos los puntos a menos de 2 m).</item>
/// <item>Dos isométricos con el mismo título son dos isométricos, «… (1)» y «… (2)», cada uno con lo suyo.</item>
/// </list>
/// Escribe «isometrico_saneamiento_mm.dxf», «isometrico_saneamiento_m.dxf» e «isometrico_saneamiento_dos_titulos.dxf».
/// </summary>
public static class IsoRobustnessTests
{
    public static void Run(Action<bool, string> check, string folder)
    {
        Console.WriteLine("2w4) ISO-REV: dibujos en metros y títulos repetidos");
        var mm = Read(Draw(folder, "isometrico_saneamiento_mm.dxf", 1, copies: 1));
        var m = Read(Draw(folder, "isometrico_saneamiento_m.dxf", 0.001, copies: 1));
        string Summary(List<IsoView> views) => string.Join(" | ", views.Select(v =>
            $"{v.Title}: {v.Pipes.Count} tramos, {v.TotalLengthMm:0} mm, {string.Join("/", v.Stacks.Select(s => $"{s.Name} Ø{s.DiameterMm}"))}, " +
            $"{string.Join("/", v.Fixtures.Select(f => $"{f.Name} h{f.HeightMm}"))}"));
        check(mm.Count == 1 && mm[0].Pipes.Count >= 3 && mm[0].Stacks.Any(s => s.DiameterMm == 110) && mm[0].Fixtures.Any(f => f.HeightMm == 450),
            $"ISO-REV saneamiento en milímetros: bajante Ø110, ramal y lavabo a 0,45 m ({Summary(mm)})");
        bool same = m.Count == 1 && mm.Count == 1 && m[0].Pipes.Count == mm[0].Pipes.Count && Math.Abs(m[0].TotalLengthMm - mm[0].TotalLengthMm) < 1 &&
                    m[0].Stacks.Select(s => s.DiameterMm).SequenceEqual(mm[0].Stacks.Select(s => s.DiameterMm)) &&
                    m[0].Fixtures.Select(f => f.HeightMm).SequenceEqual(mm[0].Fixtures.Select(f => f.HeightMm)) &&
                    m[0].Pipes.Zip(mm[0].Pipes).All(x => x.First.Start.DistanceTo(x.Second.Start) < 1 && x.First.End.DistanceTo(x.Second.End) < 1);
        check(same, $"ISO-REV: el mismo isométrico dibujado en metros se lee igual que en milímetros (en metros: {Summary(m)})");

        var two = Read(Draw(folder, "isometrico_saneamiento_dos_titulos.dxf", 1, copies: 2));
        check(two.Count == 2 && two.Select(v => v.Title).SequenceEqual(new[] { "ISOMÉTRICO DE SANEAMIENTO - VIVIENDA (1)", "ISOMÉTRICO DE SANEAMIENTO - VIVIENDA (2)" }) &&
              two.All(v => v.Pipes.Count == mm[0].Pipes.Count && Math.Abs(v.TotalLengthMm - mm[0].TotalLengthMm) < 1),
            $"ISO-REV: dos isométricos con el mismo título son dos, «(1)» y «(2)», cada uno con lo suyo ({Summary(two)})");
    }

    private static List<IsoView> Read(string file) => IsometricReader.Read(CadReader.Read(file), k => k == MepKind.Tuberia);

    /// <summary>
    /// Bajante BF-1 Ø110 con su llegada a −450, un colector de 2 m y un ramal de 0,8 m que sube a un lavabo a h=0,45 (en mm del
    /// isométrico); <paramref name="scale"/> = unidades del dibujo por mm (0,001: dibujado en metros); <paramref name="copies"/>
    /// isométricos iguales uno al lado de otro, con el mismo título.
    /// </summary>
    internal static string Draw(string folder, string name, double scale, int copies)
    {
        var doc = new CadDocument();
        doc.Header.InsUnits = scale < 0.01 ? ACadSharp.Types.Units.UnitsType.Meters : ACadSharp.Types.Units.UnitsType.Millimeters;
        var layers = new Dictionary<string, Layer>();
        Layer L(string n)
        {
            if (!layers.TryGetValue(n, out var l)) { l = new Layer(n); doc.Layers.Add(l); layers[n] = l; }
            return l;
        }
        for (int c = 0; c < copies; c++)
        {
            double shift = c * 8000;
            (double U, double V) P(double x, double y, double z)
            {
                var (u, v) = IsometricReader.Project(new P3(x, y, z));
                return ((u + shift) * scale, v * scale);
            }
            void Line(string layer, (double U, double V) a, (double U, double V) b) =>
                doc.Entities.Add(new Line { Layer = L(layer), StartPoint = new XYZ(a.U, a.V, 0), EndPoint = new XYZ(b.U, b.V, 0) });
            void Text(string layer, string value, (double U, double V) at, double height = 50) =>
                doc.Entities.Add(new TextEntity { Layer = L(layer), Value = value, InsertPoint = new XYZ(at.U, at.V, 0), Height = height * scale });
            (double U, double V) Off((double U, double V) p, double du, double dv) => (p.U + du * scale, p.V + dv * scale);

            Line("VERTICALES FECALES", P(0, 0, -1000), P(0, 0, 1500));
            Line("SANEAMIENTO RESIDUALES", P(0, 0, -450), P(2000, 0, -450));
            Line("SANEAMIENTO RESIDUALES", P(2000, 0, -450), P(2000, 800, -450));
            Line("SANEAMIENTO RESIDUALES", P(2000, 800, -450), P(2000, 800, 450));
            var top = P(2000, 800, 450);
            Line("ROTULOS-ISO", top, Off(top, 400, 300));
            Text("ROTULOS-ISO", "Desagüe Ø40  h=0,45 m", Off(top, 400, 300));
            Text("ROTULOS-ISO", "LAVABO", Off(top, 400, 390));
            var arrival = P(0, 0, -450);
            Text("ROTULOS-ISO", "z=-0,45", Off(arrival, 80, -80));
            Text("ROTULOS-ISO", "BF-1  Ø110 PVC", Off(arrival, 150, 900));
            Text("ROTULOS-ISO", "ISOMÉTRICO DE SANEAMIENTO - VIVIENDA", Off(P(1000, 0, 0), -1000, -2500), 100);
        }
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, name);
        using (var w = new DxfWriter(file, doc, false)) w.Write();
        return file;
    }
}
