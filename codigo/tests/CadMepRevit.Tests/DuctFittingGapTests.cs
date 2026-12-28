using CadMepRevit.Core;

/// <summary>
/// Ventilación exportada de Revit (15-12-2026): rótulos «125 mmø» (el símbolo detrás), conductos de Ø80 (en el límite del
/// ancho mínimo) y piezas de unión dibujadas como bloque que dejan huecos mayores que el normal. Unidades: mm.
/// </summary>
public static class DuctFittingGapTests
{
    private static CadSegment Duct(double ax, double ay, double bx, double by, double w = 80) =>
        new() { Layer = "M-HVAC-DUCT", Start = new P3(ax, ay, 0), End = new P3(bx, by, 0), WidthMm = w };

    private static NetworkBuilder.Settings Settings(IReadOnlyList<P3>? sites) => new()
    {
        GapLayers = new Dictionary<string, (MepKind Kind, double WidthMm)>(StringComparer.OrdinalIgnoreCase) { ["M-HVAC-DUCT"] = (MepKind.Conducto, 80) },
        GapScale = 1,
        FittingSites = sites
    };

    public static void Run(Action<bool, string> check)
    {
        Console.WriteLine("2ad) Ventilación: rótulos «125 mmø», conductos de Ø80 y huecos con la pieza dibujada como bloque");
        var a = SizeAnnotations.ParseLabel("125 mmø");
        var b = SizeAnnotations.ParseLabel("80ø");
        var c = SizeAnnotations.ParseLabel("Ø100");
        check(a is { Readable: true, Shape: SizeShape.Redonda, ValueMm: 125 } && b is { Readable: true, ValueMm: 80 } && c is { Readable: true, ValueMm: 100 },
            "Rótulos: «125 mmø» → Ø125 y «80ø» → Ø80 (como los escribe Revit); «Ø100» sigue igual");
        check(SizeAnnotations.ParseLabel("Ø16 / Ø20") is { Readable: false } && SizeAnnotations.ParseLabel("Ø16 Ø20") is { Readable: false },
            "Rótulos: dos diámetros siguen siendo ilegibles (el Ø detrás no los junta)");

        // Esquina de dos conductos de Ø80 con 200 mm de hueco a cada lado (un codo dibujado como bloque): 200 > 1,5 × 80.
        var ducts = new[] { Duct(-2000, 0, -200, 0), Duct(0, 200, 0, 2000) };
        var without = NetworkBuilder.Build(ducts, Settings(null));
        var with = NetworkBuilder.Build(ducts, Settings(new[] { new P3(0, 0, 0) }));
        check(!without.Junctions.Any(j => j.Kind == JunctionKind.Codo) && with.Junctions.Count(j => j.Kind == JunctionKind.Codo) == 1,
            "Huecos: con el bloque del codo dibujado en la esquina se cierra un hueco de 2,5 anchos; sin él, no");

        // Una pieza dibujada lejos (otra esquina) no vale para este hueco.
        var far = NetworkBuilder.Build(ducts, Settings(new[] { new P3(3000, 3000, 0) }));
        check(!far.Junctions.Any(j => j.Kind == JunctionKind.Codo), "Huecos: un bloque de pieza lejos del hueco no lo cierra");

        // Hueco de más de 5 anchos: tampoco con la pieza dibujada.
        var wide = NetworkBuilder.Build(new[] { Duct(-2000, 0, -500, 0), Duct(0, 500, 0, 2000) }, Settings(new[] { new P3(0, 0, 0) }));
        check(!wide.Junctions.Any(j => j.Kind == JunctionKind.Codo), "Huecos: más de 5 anchos no se cierra aunque haya pieza dibujada");

        // Conducto de Ø80 dibujado con sus dos bordes a 80,0 mm exactos: se empareja (antes quedaba en el límite).
        var outline = OutlineDetector.Detect(new[]
        {
            new CadSegment { Layer = "M-HVAC-DUCT", Start = new P3(0, 0, 0), End = new P3(3000, 0, 0) },
            new CadSegment { Layer = "M-HVAC-DUCT", Start = new P3(0, 79.99999, 0), End = new P3(3000, 79.99999, 0) }
        }, LayerPlanning.OutlineSettings(MepKind.Conducto, 1, PlanDefaults.ToleranceMm));
        // ISO-REV lee igual el diámetro con el Ø detrás; un número seguido de «Ø110» no es el diámetro (16-12-2026).
        check(IsometricReader.ParseDiameter("125 mmø") == 125 && IsometricReader.ParseDiameter("Ø110") == 110 &&
              IsometricReader.ParseDiameter("h=0,45 Ø110") == 110 && SizeAnnotations.ParseLabel("h=0,45 Ø110") is { Readable: true, ValueMm: 110 },
            "Rótulos: ISO-REV lee «125 mmø»; en «h=0,45 Ø110» el diámetro es 110, no 0,45 (CAD-REV e ISO-REV)");

        // Rejilla dibujada encima del conducto (centro dentro de su ancho): va debajo; dibujada al lado: en el costado.
        var trunk = new NetSegment { Index = 0, Layer = "M-HVAC-DUCT", Start = new P3(0, 0, 0), End = new P3(4000, 0, 0), WidthMm = 600 };
        var over = NetworkBlocks.Associate(new P3(2000, 80, 0), NetworkBlockKind.Terminal, 10, new[] { (trunk, 600.0) });
        var beside = NetworkBlocks.Associate(new P3(2000, 450, 0), NetworkBlockKind.Terminal, 10, new[] { (trunk, 600.0) });
        check(over is { Site: NetworkBlockSite.Debajo, Side: 0 } && beside is { Site: NetworkBlockSite.Costado, Side: 1 },
            "Rejillas: dibujada encima del conducto → debajo, mirando abajo; dibujada al lado → en el costado");

        // Bandeja de 60 mm a doble línea: se empareja (el mínimo era 80 mm).
        var tray = OutlineDetector.Detect(new[]
        {
            new CadSegment { Layer = "E-BANDEJA", Start = new P3(0, 0, 0), End = new P3(3000, 0, 0) },
            new CadSegment { Layer = "E-BANDEJA", Start = new P3(0, 60, 0), End = new P3(3000, 60, 0) }
        }, LayerPlanning.OutlineSettings(MepKind.Bandeja, 1, PlanDefaults.ToleranceMm));
        check(tray.Centerlines.Count == 1 && Math.Abs((tray.Centerlines[0].WidthMm ?? 0) - 60) < 0.5, "Bandejas: una de 60 mm a doble línea se empareja");

        // Ø125 (bordes a 0 y 125, largos) junto a un Ø170 paralelo más corto (bordes a 243,7 y 413,7): el borde de 125 queda
        // casi en medio de 0 y 243,7 y se tomaba por eje dibujado → un «conducto» de Ø414. Deben salir los dos.
        Func<double, double, double, CadSegment> L = (y, x0, x1) => new CadSegment { Layer = "M-HVAC-DUCT", Start = new P3(x0, y, 0), End = new P3(x1, y, 0) };
        var pair = OutlineDetector.Detect(new[] { L(0, 0, 4000), L(125, 0, 4000), L(243.7, 300, 2075), L(413.7, 300, 2075) },
            LayerPlanning.OutlineSettings(MepKind.Conducto, 1, PlanDefaults.ToleranceMm));
        var widths = pair.Centerlines.Select(x => Math.Round(x.WidthMm ?? 0)).OrderBy(w => w).ToList();
        check(widths.Count == 2 && widths[0] == 125 && widths[1] == 170,
            $"Conductos: un Ø125 junto a un Ø170 paralelo salen como dos, no como uno de Ø414 ({string.Join(", ", widths)})");

        check(outline.Centerlines.Count == 1 && Math.Abs((outline.Centerlines[0].WidthMm ?? 0) - 80) < 0.5, "Conductos: Ø80 a doble línea se empareja");
    }
}
