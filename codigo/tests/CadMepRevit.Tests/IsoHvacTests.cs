using ACadSharp;
using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Tables;
using CadMepRevit.Core;
using CSMath;

/// <summary>
/// ISO-REV · Climatización y Ventilación (dibujos sintéticos):
/// <list type="bullet">
/// <item>Climatización dibujada en volumen: fancoil, plénum, dos conductos 300x200 en esquina (tres aristas y su tapa),
/// rejilla de impulsión en el extremo, termostato e ida y retorno de agua; alturas por plomadas discontinuas al suelo.</item>
/// <item>Ventilación de una línea: montantes «CONDUCTO VERTICAL Ø200/Ø160», conducto Ø80 a una boca de techo a h=2,40 y
/// conducto de campana (capa «…_CAMPANA») a una campana dibujada como caja.</item>
/// </list>
/// Escribe «isometrico_climatizacion.dxf» e «isometrico_ventilacion.dxf».
/// </summary>
public static class IsoHvacTests
{
    public static void Run(Action<bool, string> check, string folder)
    {
        Console.WriteLine("2w3) ISO-REV: climatización en volumen y ventilación");
        RunClimate(check, folder);
        RunVentilation(check, folder, grid: true);
        RunVentilation(check, folder, grid: false);
        RunGrillePlenum(check, folder);
        RunLarge(check, folder);
    }

    private sealed class Sheet
    {
        public readonly CadDocument Doc = new();
        /// <summary>Desplazamiento en el papel de todo lo que se dibuja (para repetir el mismo isométrico varias veces).</summary>
        public (double U, double V) Shift;
        public Sheet() => Doc.Header.InsUnits = ACadSharp.Types.Units.UnitsType.Millimeters;
        private readonly Dictionary<string, Layer> _layers = new();
        private Layer L(string name)
        {
            if (!_layers.TryGetValue(name, out var l)) { l = new Layer(name); Doc.Layers.Add(l); _layers[name] = l; }
            return l;
        }
        public void Line(string layer, (double U, double V) a, (double U, double V) b) =>
            Doc.Entities.Add(new Line { Layer = L(layer), StartPoint = new XYZ(a.U + Shift.U, a.V + Shift.V, 0), EndPoint = new XYZ(b.U + Shift.U, b.V + Shift.V, 0) });
        public void Text(string layer, string value, (double U, double V) at, double height = 50) =>
            Doc.Entities.Add(new TextEntity { Layer = L(layer), Value = value, InsertPoint = new XYZ(at.U + Shift.U, at.V + Shift.V, 0), Height = height });
        public string Save(string folder, string name)
        {
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, name);
            using (var w = new DxfWriter(file, Doc, false)) w.Write();
            return file;
        }
    }

    /// <summary>Punto del papel de un punto de la planta (m) a una cota (mm); rejilla con origen en (0, 0).</summary>
    private static (double U, double V) P(double xm, double ym, double zmm) => IsometricReader.Project(new P3(xm * 1000, ym * 1000, zmm));

    private static void Grid(Sheet s, string layer, int x0, int x1, int y0, int y1)
    {
        for (int x = x0; x <= x1; x++) { s.Line(layer, P(x, y0, 0), P(x, y1, 0)); s.Text(layer, $"X={x}", P(x, y0 - 0.25, 0), 40); }
        for (int y = y0; y <= y1; y++) { s.Line(layer, P(x0, y, 0), P(x1, y, 0)); s.Text(layer, $"Y={y}", P(x0 - 0.25, y, 0), 40); }
    }

    /// <summary>Plomada: discontinua vertical desde el punto (m, mm) hasta el suelo, con una cruz al pie.</summary>
    private static void Plumb(Sheet s, string layer, double xm, double ym, double zmm)
    {
        var foot = P(xm, ym, 0);
        for (double z = 0; z < zmm - 30; z += 100) s.Line(layer, (foot.U, foot.V + z), (foot.U, foot.V + Math.Min(z + 50, zmm)));
        s.Line(layer, (foot.U, foot.V + zmm - 40), (foot.U, foot.V + zmm));
        s.Line(layer, (foot.U - 50, foot.V - 30), (foot.U + 50, foot.V + 30));
        s.Line(layer, (foot.U - 50, foot.V + 30), (foot.U + 50, foot.V - 30));
    }

    /// <summary>Caja entre dos esquinas (m, m, mm): las 12 aristas.</summary>
    private static void Box(Sheet s, string layer, (double X, double Y, double Z) lo, (double X, double Y, double Z) hi)
    {
        var xs = new[] { lo.X, hi.X }; var ys = new[] { lo.Y, hi.Y }; var zs = new[] { lo.Z, hi.Z };
        foreach (var y in ys) foreach (var z in zs) s.Line(layer, P(lo.X, y, z), P(hi.X, y, z));
        foreach (var x in xs) foreach (var z in zs) s.Line(layer, P(x, lo.Y, z), P(x, hi.Y, z));
        foreach (var x in xs) foreach (var y in ys) s.Line(layer, P(x, y, lo.Z), P(x, y, hi.Z));
    }

    /// <summary>Rótulo con directriz: texto (y segunda línea debajo) y línea desde el texto hasta el punto.</summary>
    private static void Label(Sheet s, string layer, (double U, double V) target, (double U, double V) at, string first, string? second = null)
    {
        s.Line(layer, at, target);
        s.Text(layer, first, at);
        if (second is not null) s.Text(layer, second, (at.U, at.V - 70));
    }

    // ---------------------------------------------------------------- climatización

    private static void RunClimate(Action<bool, string> check, string folder)
    {
        var s = new Sheet();
        DrawClimate(s);
        var file = s.Save(folder, "isometrico_climatizacion.dxf");
        CheckClimate(check, file);
    }

    /// <summary>El isométrico de climatización de prueba (en el desplazamiento de la hoja).</summary>
    private static void DrawClimate(Sheet s)
    {
        const string coord = "CLIMA_ISO_COORDENADAS", text = "CLIMA_ISO_TEXTOS";
        Grid(s, coord, 0, 4, 0, 3);
        // Fancoil 700x1100x250, base a 2,20 m.
        Box(s, "CLIMA_ISO_EQUIPOS", (1.0, 0.5, 2200), (1.7, 1.6, 2450));
        Plumb(s, coord, 1.35, 0.5, 2200);
        Label(s, text, P(1.7, 1.6, 2450), (P(1.7, 1.6, 2450).U + 600, P(1.7, 1.6, 2450).V + 500), "FANCOIL DE CONDUCTOS", "en falso techo · h=2,20 m");
        // Plénum de retorno 300x1100x450 junto al fancoil.
        Box(s, "CLIMA_ISO_RETORNO", (0.7, 0.5, 2000), (1.0, 1.6, 2450));
        Label(s, text, P(0.7, 0.5, 2000), (P(0.7, 0.5, 2000).U - 900, P(0.7, 0.5, 2000).V - 400), "PLENUM DE RETORNO", "aspiración del fancoil");
        // Impulsión 300x200: por +X desde el fancoil (eje y=1,05, z=2,325) y en esquina por +Y hasta la rejilla.
        foreach (var (y, z) in new[] { (0.9, 2225.0), (1.2, 2425.0), (0.9, 2425.0) }) s.Line("CLIMA_ISO_IMPULSION", P(1.7, y, z), P(3.65, y, z));
        foreach (var (x, z) in new[] { (3.35, 2425.0), (3.65, 2425.0), (3.65, 2225.0) }) s.Line("CLIMA_ISO_IMPULSION", P(x, 1.2, z), P(x, 2.5, z));
        // Tapa del final: 300x200 en el plano y=2,5.
        s.Line("CLIMA_ISO_IMPULSION", P(3.35, 2.5, 2225), P(3.65, 2.5, 2225)); s.Line("CLIMA_ISO_IMPULSION", P(3.65, 2.5, 2225), P(3.65, 2.5, 2425));
        s.Line("CLIMA_ISO_IMPULSION", P(3.65, 2.5, 2425), P(3.35, 2.5, 2425)); s.Line("CLIMA_ISO_IMPULSION", P(3.35, 2.5, 2425), P(3.35, 2.5, 2225));
        s.Text(text, "300x200", P(2.6, 0.9, 2425));
        s.Text(text, "300x200", P(3.65, 1.9, 2425));
        // Rejilla de impulsión 400x100 en el extremo, mirando a +Y; plomada desde su borde de abajo.
        foreach (var (a, b) in new[] { ((3.3, 2275.0), (3.7, 2275.0)), ((3.7, 2275.0), (3.7, 2375.0)), ((3.7, 2375.0), (3.3, 2375.0)), ((3.3, 2375.0), (3.3, 2275.0)) })
            s.Line("CLIMA_ISO_REJILLAS", P(a.Item1, 2.5, a.Item2), P(b.Item1, 2.5, b.Item2));
        for (int i = 1; i <= 3; i++) s.Line("CLIMA_ISO_REJILLAS", P(3.32, 2.5, 2275 + 25 * i), P(3.68, 2.5, 2275 + 25 * i));
        Plumb(s, coord, 3.5, 2.5, 2275);
        Label(s, text, P(3.7, 2.5, 2375), (P(3.7, 2.5, 2375).U + 500, P(3.7, 2.5, 2375).V + 400), "REJILLA DE IMPULSIÓN 400x100", "salón · h=2,33 m");
        // Termostato 80x100 en la pared x=0,2, a h=1,50.
        foreach (var (a, b) in new[] { ((2.0, 1450.0), (2.08, 1450.0)), ((2.08, 1450.0), (2.08, 1550.0)), ((2.08, 1550.0), (2.0, 1550.0)), ((2.0, 1550.0), (2.0, 1450.0)) })
            s.Line("CLIMA_ISO_EQUIPOS", P(0.2, a.Item1, a.Item2), P(0.2, b.Item1, b.Item2));
        Plumb(s, coord, 0.2, 2.04, 1450);
        Label(s, text, P(0.2, 2.08, 1550), (P(0.2, 2.08, 1550).U - 700, P(0.2, 2.08, 1550).V + 300), "TERMOSTATO", "h=1,50 m");
        // Ida y retorno de agua desde el borde de abajo del fancoil, 450 mm por -Y.
        s.Line("CLIMA_ISO_AGUA_IDA", P(1.2, 0.5, 2200), P(1.2, 0.05, 2200));
        s.Line("CLIMA_ISO_AGUA_RETORNO", P(1.3, 0.5, 2200), P(1.3, 0.05, 2200));
        s.Text(text, "ISOMÉTRICO DE CLIMATIZACIÓN - VIVIENDA TIPO X", (P(2, 0, 0).U - 1000, P(2, 0, 0).V - 1500), 100);
    }

    private static void CheckClimate(Action<bool, string> check, string file)
    {
        var drawing = CadReader.Read(file);
        var views = IsoBoxReader.Read(drawing);
        check(views.Count == 1, $"ISO-REV climatización: un isométrico dibujado en volumen ({views.Count})");
        var asDucts = IsoBoxReader.ReadDucts(drawing);
        check(asDucts.Count == 1 && asDucts[0].BoxDrawn && asDucts[0].Pipes.Count == 2 && asDucts[0].Terminals.Count == 1,
            $"ISO-REV › Conductos con un isométrico dibujado en volumen: lo lee como Climatización, no cada arista como un conducto " +
            $"({string.Join(" | ", asDucts.Select(x => $"{x.Title}: {x.Pipes.Count} tramos, en volumen={x.BoxDrawn}"))})");
        if (views.Count != 1) return;
        var v = views[0];
        (double X, double Y) Plan(P3 p) { var c = v.PlanPoint(p.X, p.Y)!.Value; return (c.X / 1000, c.Y / 1000); }
        bool Near((double X, double Y) a, double x, double y, double tol = 0.02) => Math.Abs(a.X - x) <= tol && Math.Abs(a.Y - y) <= tol;
        var ducts = v.Pipes;
        check(ducts.Count == 2 && ducts.All(d => d.DiameterMm == 300 && d.HeightMm == 200 && Math.Abs(d.Start.Z - 2325) < 2 && Math.Abs(d.End.Z - 2325) < 2),
            $"ISO-REV climatización: dos conductos 300x200 con su eje a 2325 mm (de las plomadas del fancoil y de la rejilla) " +
            $"({string.Join(" | ", ducts.Select(d => $"{d.DiameterMm}x{d.HeightMm} {d.Start}->{d.End}"))})");
        var ends = ducts.SelectMany(d => new[] { d.Start, d.End }).ToList();
        bool corner = ends.Count(e => Near(Plan(e), 3.5, 1.05)) == 2;
        check(corner, $"ISO-REV climatización: los dos conductos acaban en su cruce (codo en X=3,5, Y=1,05) ({string.Join(", ", ends.Select(e => Plan(e).ToString()))})");
        check(ends.Any(e => Near(Plan(e), 1.7, 1.05)) && ends.Any(e => Near(Plan(e), 3.5, 2.5)),
            "ISO-REV climatización: el conducto sale de la cara del fancoil (X=1,7) y llega a la rejilla (Y=2,5)");
        var grille = v.Terminals.FirstOrDefault();
        check(v.Terminals.Count == 1 && grille is { Kind: "impulsión", WidthMm: 400, HeightMm: 100 } && grille.Normal.Y > 0.9 &&
              Near(Plan(grille.Center), 3.5, 2.5) && Math.Abs(grille.Center.Z - 2325) < 2,
            $"ISO-REV climatización: rejilla de impulsión 400x100 en X=3,5, Y=2,5, centro a 2325 mm, mirando a +Y (al contrario de su conducto) " +
            $"({string.Join(" | ", v.Terminals.Select(t => $"{t.Name} {t.Kind} {t.WidthMm}x{t.HeightMm} {t.Center} n{t.Normal}"))})");
        var fancoil = v.Boxes.FirstOrDefault(b => b.Kind == "fancoil");
        var plenum = v.Boxes.FirstOrDefault(b => b.Kind == "plenum");
        var thermostat = v.Boxes.FirstOrDefault(b => b.Kind == "termostato");
        check(fancoil is not null && Math.Abs(fancoil.Min.Z - 2200) < 2 && Math.Abs(fancoil.Size.X - 700) < 2 && Math.Abs(fancoil.Size.Y - 1100) < 2 && Math.Abs(fancoil.Size.Z - 250) < 2,
            $"ISO-REV climatización: fancoil 700x1100x250 con la base a 2,20 m ({fancoil?.Min}..{fancoil?.Max})");
        check(plenum is not null && Math.Abs(plenum.Min.Z - 2000) < 2 && Math.Abs(plenum.Size.Z - 450) < 2,
            $"ISO-REV climatización: el plénum se reconoce aunque su rótulo diga «fancoil» en la segunda línea ({plenum?.Min}..{plenum?.Max})");
        check(thermostat is not null && Math.Abs(thermostat.Center.Z - 1500) < 2 && Near(Plan(thermostat.Center), 0.2, 2.04),
            $"ISO-REV climatización: termostato a 1,50 m en X=0,2, Y=2,04 ({thermostat?.Center})");
        check(v.Water.Count == 2 && v.Water.All(w => Math.Abs(w.Start.Z - 2200) < 2 && Math.Abs(w.Length - 450) < 2) && v.WaterView() is { SeveralServices: true },
            $"ISO-REV climatización: ida y retorno de agua, 450 mm a 2,20 m, cada una en su sistema ({string.Join(" | ", v.Water.Select(w => $"{w.Layer} {w.Start}->{w.End}"))})");
        check(v.Assumed.All(a => !a.Contains("sin plomada")),
            $"ISO-REV climatización: nada a una altura supuesta ({string.Join(" | ", v.Assumed)})");
    }

    // ---------------------------------------------------------------- ventilación

    private static void RunVentilation(Action<bool, string> check, string folder, bool grid)
    {
        var s = new Sheet();
        DrawVentilation(s, grid);
        var file = s.Save(folder, grid ? "isometrico_ventilacion.dxf" : "isometrico_ventilacion_sin_rejilla.dxf");
        CheckVentilation(check, file, grid);
    }

    /// <summary>El isométrico de ventilación de prueba (en el desplazamiento de la hoja).</summary>
    private static void DrawVentilation(Sheet s, bool grid)
    {
        const string coord = "VENT_ISO_COORDENADAS", text = "VENT_ISO_TEXTOS";
        if (grid) Grid(s, coord, 0, 3, 0, 3);
        // Montante Ø200 de baño en (0,5, 0,5) y Ø160 de campana en (0,5, 2,0).
        s.Line("VENT_ISO_CONDUCTOS_VERTICALES", P(0.5, 0.5, -300), P(0.5, 0.5, 2850));
        Label(s, text, P(0.5, 0.5, 2700), (P(0.5, 0.5, 2700).U - 900, P(0.5, 0.5, 2700).V + 300), "CONDUCTO VERTICAL Ø200", "baño · sale a cubierta");
        s.Line("VENT_ISO_CONDUCTOS_VERTICALES", P(0.5, 2.0, -300), P(0.5, 2.0, 2850));
        Label(s, text, P(0.5, 2.0, 2800), (P(0.5, 2.0, 2800).U - 900, P(0.5, 2.0, 2800).V + 300), "CONDUCTO VERTICAL Ø160", "campana · sale a cubierta");
        // Extracción Ø80 a la boca del baño (techo, h=2,40).
        s.Line("VENT_ISO_EXTRACCION", P(0.5, 0.5, 2500), P(2.5, 0.5, 2500));
        s.Line("VENT_ISO_EXTRACCION", P(2.5, 0.5, 2500), P(2.5, 0.5, 2400));
        s.Text(text, "Ø80 mm", P(1.5, 0.5, 2550));
        foreach (var (a, b) in new[] { ((2.4, 0.4), (2.6, 0.4)), ((2.6, 0.4), (2.6, 0.6)), ((2.6, 0.6), (2.4, 0.6)), ((2.4, 0.6), (2.4, 0.4)) })
            s.Line("VENT_ISO_BOCAS", P(a.Item1, a.Item2, 2400), P(b.Item1, b.Item2, 2400));
        Label(s, text, P(2.5, 0.5, 2400), (P(2.5, 0.5, 2400).U + 600, P(2.5, 0.5, 2400).V + 500), "BOCA DE EXTRACCIÓN BAÑO", "Ø80 · h=2,40 m");
        // Conducto de la campana (capa propia) hasta la campana, 600x500x150 con la salida arriba a 1,70.
        s.Line("VENT_ISO_CAMPANA", P(0.5, 2.0, 2650), P(2.0, 2.0, 2650));
        s.Line("VENT_ISO_CAMPANA", P(2.0, 2.0, 2650), P(2.0, 2.0, 1700));
        s.Text(text, "Ø160 mm", P(1.2, 2.0, 2700));
        Box(s, "VENT_ISO_BOCAS", (1.75, 1.7, 1550), (2.25, 2.3, 1700));
        Label(s, text, P(2.25, 2.3, 1550), (P(2.25, 2.3, 1550).U + 600, P(2.25, 2.3, 1550).V - 400), "CAMPANA EXTRACTORA", "salida Ø160 · h=1,70 m");
        s.Text(text, "ISOMÉTRICO DE VENTILACIÓN - VIVIENDA TIPO X", (P(1.5, 0, 0).U - 1000, P(1.5, 0, 0).V - 1500), 100);
    }

    private static void CheckVentilation(Action<bool, string> check, string file, bool grid)
    {
        string tag = grid ? "" : " (sin rejilla de coordenadas)";

        var drawing = CadReader.Read(file);
        var views = IsometricReader.Read(drawing, k => k == MepKind.Conducto);
        check(views.Count == 1, $"ISO-REV ventilación{tag}: un isométrico ({views.Count})");
        if (views.Count != 1) return;
        var v = views[0];
        IsoBoxReader.AddSymbols(v, drawing);
        var asDucts = IsoBoxReader.ReadDucts(drawing);
        check(asDucts.Count == 1 && !asDucts[0].BoxDrawn && asDucts[0].Pipes.Count == v.Pipes.Count && asDucts[0].Terminals.Count == 1 && asDucts[0].Boxes.Count == 1,
            $"ISO-REV › Conductos con un isométrico de ventilación{tag}: conductos de una línea con su boca y su campana, como Ventilación " +
            $"({string.Join(" | ", asDucts.Select(x => $"{x.Pipes.Count} tramos, {x.Terminals.Count} bocas, {x.Boxes.Count} equipos"))})");
        check(MepKinds.Suggest(v.Layer) == MepKind.Conducto && v.Pipes.Any(p => p.DiameterMm == 160 && Math.Abs(Math.Min(p.Start.Z, p.End.Z) - 1700) < 2),
            $"ISO-REV ventilación{tag}: el conducto de la campana (capa «…_CAMPANA») se modela, Ø160, y la capa principal es una que el motor reconoce ({v.Layer})");
        var stacks = v.Stacks.Select(x => x.DiameterMm).OrderBy(d => d).ToList();
        check(stacks.Count == 2 && stacks[0] == 160 && stacks[1] == 200,
            $"ISO-REV ventilación{tag}: montantes «CONDUCTO VERTICAL Ø160» y «Ø200» con su diámetro ({string.Join(", ", v.Stacks.Select(x => $"{x.Name} Ø{x.DiameterMm}"))})");
        var boca = v.Terminals.FirstOrDefault();
        // Con rejilla, en sus coordenadas de la planta; sin ella, en el extremo de su conducto (el aparato «h=» de la boca).
        bool bocaAt = boca is not null && (grid
            ? v.PlanPoint(boca.Center.X, boca.Center.Y) is { } bp && Math.Abs(bp.X - 2500) < 20 && Math.Abs(bp.Y - 500) < 20
            : v.Fixtures.Any(f => f.Point.DistanceTo(boca.Center) < 5) && v.Pipes.Any(p => p.End.DistanceTo(boca.Center) < 5 || p.Start.DistanceTo(boca.Center) < 5));
        check(v.Terminals.Count == 1 && boca is { Kind: "extracción" } && boca.Normal.Z < -0.9 && Math.Abs(boca.Center.Z - 2400) < 2 && bocaAt,
            $"ISO-REV ventilación{tag}: boca de extracción de techo (mirando abajo) en el extremo de su conducto, a 2,40 m " +
            $"({string.Join(" | ", v.Terminals.Select(t => $"{t.Name} {t.Kind} {t.Center} n{t.Normal}"))})");
        var hood = v.Boxes.FirstOrDefault(b => b.Kind == "campana");
        check(hood is not null && v.Pipes.Any(p => Math.Abs(Math.Min(p.Start.Z, p.End.Z) - 1700) < 2 &&
                  new[] { p.Start, p.End }.Any(e => Math.Abs(e.Z - 1700) < 2 && e.X >= hood.Min.X && e.X <= hood.Max.X && e.Y >= hood.Min.Y && e.Y <= hood.Max.Y)),
            $"ISO-REV ventilación{tag}: el conducto de la campana baja hasta encima de ella ({hood?.Min}..{hood?.Max})");
        check(v.Boxes.Count == 1 && hood is not null && Math.Abs(hood.Max.Z - 1700) < 5 && Math.Abs(hood.Size.Z - 150) < 2,
            $"ISO-REV ventilación{tag}: campana 600x500x150 con la salida a 1,70 m ({string.Join(" | ", v.Boxes.Select(b => $"{b.Kind} {b.Min}..{b.Max}"))})");
    }

    // ---------------------------------------------------------------- plénum de rejilla

    /// <summary>
    /// Retorno 200x150 que llega a una caja corta de 600 de ancho (el plénum de la rejilla, dibujado como un conducto de 200 mm
    /// de largo) con la rejilla de retorno 600x100 en su cara: la caja es un plénum, no un conducto (si fuera conducto habría
    /// que mover uno de los dos para unirlos).
    /// </summary>
    private static void RunGrillePlenum(Action<bool, string> check, string folder)
    {
        var s = new Sheet();
        const string coord = "CLIMA_ISO_COORDENADAS", text = "CLIMA_ISO_TEXTOS", ret = "CLIMA_ISO_RETORNO";
        Grid(s, coord, 0, 3, 0, 2);
        // Retorno 200x150 por +X de x=0,5 a x=2,0 (eje y=1,0, z=2,725): tres aristas y su tapa del principio.
        foreach (var (y, z) in new[] { (0.9, 2650.0), (1.1, 2800.0), (0.9, 2800.0) }) s.Line(ret, P(0.5, y, z), P(2.0, y, z));
        s.Line(ret, P(0.5, 0.9, 2650), P(0.5, 1.1, 2650)); s.Line(ret, P(0.5, 1.1, 2650), P(0.5, 1.1, 2800));
        s.Line(ret, P(0.5, 1.1, 2800), P(0.5, 0.9, 2800)); s.Line(ret, P(0.5, 0.9, 2800), P(0.5, 0.9, 2650));
        s.Text(text, "200x150", P(1.2, 0.9, 2800));
        // Plénum 200 de largo (x 2,0 a 2,2), 600 de ancho (y 0,7 a 1,3) y 150 de alto, dibujado como un tramo: tres aristas y tapa.
        foreach (var (y, z) in new[] { (0.7, 2650.0), (1.3, 2800.0), (0.7, 2800.0) }) s.Line(ret, P(2.0, y, z), P(2.2, y, z));
        s.Line(ret, P(2.0, 0.7, 2650), P(2.0, 1.3, 2650)); s.Line(ret, P(2.0, 1.3, 2650), P(2.0, 1.3, 2800));
        s.Line(ret, P(2.0, 1.3, 2800), P(2.0, 0.7, 2800)); s.Line(ret, P(2.0, 0.7, 2800), P(2.0, 0.7, 2650));
        // Rejilla de retorno 600x100 en la cara x=2,2 del plénum, mirando a +X.
        foreach (var (a, b) in new[] { ((0.7, 2675.0), (1.3, 2675.0)), ((1.3, 2675.0), (1.3, 2775.0)), ((1.3, 2775.0), (0.7, 2775.0)), ((0.7, 2775.0), (0.7, 2675.0)) })
            s.Line("CLIMA_ISO_REJILLAS", P(2.2, a.Item1, a.Item2), P(2.2, b.Item1, b.Item2));
        Plumb(s, coord, 2.2, 1.0, 2675);
        Label(s, text, P(2.2, 1.3, 2775), (P(2.2, 1.3, 2775).U + 500, P(2.2, 1.3, 2775).V + 400), "REJILLA DE RETORNO 600x100", "salón · h=2,73 m");
        s.Text(text, "ISOMÉTRICO DE CLIMATIZACIÓN - PLENUM", (P(1.5, 0, 0).U - 1000, P(1.5, 0, 0).V - 1500), 100);
        var file = s.Save(folder, "isometrico_plenum_rejilla.dxf");

        var views = IsoBoxReader.Read(CadReader.Read(file));
        var v = views.FirstOrDefault();
        check(views.Count == 1 && v is not null && v.Pipes.Count == 1 && v.Pipes[0].DiameterMm == 200 && v.Pipes[0].HeightMm == 150,
            $"ISO-REV climatización: el retorno 200x150 es el único conducto ({string.Join(" | ", views.SelectMany(x => x.Pipes).Select(p => $"{p.DiameterMm}x{p.HeightMm} {p.Start}->{p.End}"))})");
        var plenum = v?.Boxes.FirstOrDefault(b => b.Name == "PLÉNUM DE REJILLA");
        check(plenum is not null && plenum.Kind == "plenum" && Math.Abs(plenum.Size.X - 200) < 2 && Math.Abs(plenum.Size.Y - 600) < 2 && Math.Abs(plenum.Size.Z - 150) < 2,
            $"ISO-REV climatización: la caja corta de la rejilla es su plénum (200x600x150), no un conducto ({string.Join(" | ", v?.Boxes.Select(b => $"{b.Name} {b.Size}") ?? Array.Empty<string>())})");
        check(v?.Terminals.Count == 1 && v.Terminals[0] is { } t && Math.Abs(t.WidthMm - 600) < 1 && Math.Abs(t.HeightMm - 100) < 1 && t.Normal.X > 0.9,
            $"ISO-REV climatización: rejilla de retorno 600x100 en la cara del plénum, mirando a +X ({string.Join(" | ", v?.Terminals.Select(x => $"{x.WidthMm}x{x.HeightMm} n{x.Normal}") ?? Array.Empty<string>())})");
    }

    // ---------------------------------------------------------------- muchos isométricos

    /// <summary>
    /// 30 viviendas iguales en un mismo plano (con el mismo título): se leen como 30 isométricos («… (1)» a «… (30)»), cada
    /// uno con lo suyo, y en pocos segundos (antes, los mismos títulos se juntaban en uno y la lectura crecía con el cuadrado
    /// o el cubo del número de líneas).
    /// </summary>
    private static void RunLarge(Action<bool, string> check, string folder)
    {
        const int n = 30;
        var clima = new Sheet();
        var vent = new Sheet();
        for (int i = 0; i < n; i++)
        {
            clima.Shift = (i * 10000, 0);
            DrawClimate(clima);
            vent.Shift = (i * 10000, 0);
            DrawVentilation(vent, grid: true);
        }
        var climaFile = clima.Save(folder, "isometrico_climatizacion_x30.dxf");
        var ventFile = vent.Save(folder, "isometrico_ventilacion_x30.dxf");

        var sw = System.Diagnostics.Stopwatch.StartNew();
        var views = IsoBoxReader.Read(CadReader.Read(climaFile));
        double climaSeconds = sw.Elapsed.TotalSeconds;
        var names = views.Select(v => v.Title).ToList();
        check(views.Count == n && names.Distinct().Count() == n && names.Contains("ISOMÉTRICO DE CLIMATIZACIÓN - VIVIENDA TIPO X (1)") &&
              names.Contains($"ISOMÉTRICO DE CLIMATIZACIÓN - VIVIENDA TIPO X ({n})") &&
              views.All(v => v.Pipes.Count == 2 && v.Terminals.Count == 1 && v.Boxes.Count(b => b.Kind == "fancoil") == 1),
            $"ISO-REV: {n} viviendas iguales con el mismo título son {n} isométricos, cada uno con sus 2 conductos, su rejilla y su fancoil " +
            $"({views.Count}: {string.Join(", ", views.Take(3).Select(v => $"{v.Title} {v.Pipes.Count}/{v.Terminals.Count}"))}…)");
        check(climaSeconds < 20, $"ISO-REV: {n} isométricos de climatización en volumen se leen en menos de 20 s ({climaSeconds:0.0} s)");

        sw.Restart();
        var ducts = IsoBoxReader.ReadDucts(CadReader.Read(ventFile));
        double ventSeconds = sw.Elapsed.TotalSeconds;
        check(ducts.Count == n && ducts.All(v => v.Terminals.Count == 1 && v.Boxes.Count == 1 && v.Stacks.Count == 2),
            $"ISO-REV: {n} isométricos de ventilación, cada uno con su boca, su campana y sus dos montantes ({ducts.Count})");
        check(ventSeconds < 20, $"ISO-REV: {n} isométricos de ventilación se leen en menos de 20 s ({ventSeconds:0.0} s)");
    }
}
