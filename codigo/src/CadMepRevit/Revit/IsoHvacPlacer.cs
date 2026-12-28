using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Mechanical;
using Autodesk.Revit.DB.Structure;
using CadMepRevit.Core;

namespace CadMepRevit.Revit;

/// <summary>
/// ISO-REV · Climatización y Ventilación: lo que no es conducto. Rejillas, bocas y difusores (familia de terminal de aire
/// orientada hacia la estancia y conectada al extremo del conducto que le llega), fancoil y campana (familia si la hay;
/// si no, caja genérica con las medidas del dibujo), plénum (caja genérica) y termostato (en la cara del muro más cercano,
/// a su «h»). Las familias se buscan como las válvulas (<see cref="IsoPartFamilies"/>): proyecto, caché de este PC y
/// biblioteca instalada.
/// </summary>
public static class IsoHvacPlacer
{
    private static double Ft(double mm) => mm / 304.8;
    /// <summary>Distancia máxima entre la rejilla y el extremo de su conducto para conectarlas (mm).</summary>
    private const double TerminalReachMm = 600;

    /// <summary>
    /// Plénum o equipo del dibujo sobre el que está la rejilla (su centro a menos de 300 mm de la caja), si lo hay. En los
    /// isométricos reales, las rejillas de un plénum quedan a 0–233 mm de su caja; las de conducto, a más de 450 mm.
    /// </summary>
    private static IsoBoxItem? BoxUnder(IsoView view, IsoTerminal t)
    {
        const double Margin = 300;
        return view.Boxes.FirstOrDefault(b => b.Kind != "termostato" &&
            t.Center.X >= b.Min.X - Margin && t.Center.X <= b.Max.X + Margin &&
            t.Center.Y >= b.Min.Y - Margin && t.Center.Y <= b.Max.Y + Margin &&
            t.Center.Z >= b.Min.Z - Margin && t.Center.Z <= b.Max.Z + Margin);
    }

    public static List<ElementId> Place(Document doc, Level level, IsoView view, Transform placement, FamilyLibrary? library,
        long lastIdBefore, List<string> log)
    {
        var created = new List<ElementId>();
        if (view.Terminals.Count == 0 && view.Boxes.Count == 0) return created;
        XYZ At(P3 p)
        {
            var q = placement.OfPoint(new XYZ(Ft(p.X), Ft(p.Y), 0));
            return new XYZ(q.X, q.Y, level.ProjectElevation + Ft(p.Z));
        }
        XYZ Dir(P3 v) => placement.OfVector(new XYZ(v.X, v.Y, v.Z)).Normalize();
        List<Duct> Ducts() => new FilteredElementCollector(doc).OfClass(typeof(Duct)).Cast<Duct>().Where(d => d.Id.Value > lastIdBefore).ToList();

        using var tx = new Transaction(doc, "ISO-REV: rejillas, bocas y equipos");
        var report = new BuildReport();
        var handling = tx.GetFailureHandlingOptions();
        handling.SetFailuresPreprocessor(new WarningDismisser(report));
        tx.SetFailureHandlingOptions(handling);
        tx.Start();
        try
        {
            // ---- Rejillas y bocas.
            foreach (var t in view.Terminals)
            {
                var kind = t.Kind switch
                {
                    "retorno" => IsoPartKind.RejillaRetorno,
                    "extracción" => IsoPartKind.BocaExtraccion,
                    _ => t.Normal.Z < -0.5 && t.Kind.Length == 0 ? IsoPartKind.BocaExtraccion : IsoPartKind.RejillaImpulsion
                };
                var center = At(t.Center);
                var outward = Dir(t.Normal);
                string what = $"{t.Name} ({t.WidthMm:0}x{t.HeightMm:0}, centro a {t.Center.Z:0} mm del suelo)";
                var symbol = IsoPartFamilies.Find(doc, kind, library, log);
                Element? placed = null;
                if (symbol is not null)
                {
                    if (!symbol.IsActive) { symbol.Activate(); doc.Regenerate(); }
                    using var st = new SubTransaction(doc);
                    st.Start();
                    try
                    {
                        var fi = doc.Create.NewFamilyInstance(center, symbol, StructuralType.NonStructural);
                        Comment(fi, t.Text);
                        SetSize(fi, t.WidthMm, t.HeightMm);
                        // Las genéricas de la plantilla llevan la medida en el TIPO (600 x 600): tipo a medida, como CAD-REV,
                        // con la conexión del conducto más cercano.
                        if (BlockFamilies.IsGenericTerminal(symbol.FamilyName))
                        {
                            var problems = new List<string>();
                            MepBuilder.SizeTerminalMm(doc, fi, t.Name, Math.Max(t.WidthMm, t.HeightMm), Math.Min(t.WidthMm, t.HeightMm),
                                NearestDuctSize(Ducts(), center), problems);
                            log.AddRange(problems.Select(p => "  " + p));
                        }
                        string note = MepBuilder.OrientAndConnectTerminal(doc, fi, outward, center, Ducts(), TerminalReachMm);
                        // Rejilla sobre un plénum o un fancoil del dibujo: esas piezas son cajas genéricas sin conectores, así
                        // que no hay conducto que conectar y no es un fallo.
                        if (note.StartsWith("sin extremo", StringComparison.Ordinal) && BoxUnder(view, t) is { } host)
                            note = $"va sobre «{host.Name}» (caja genérica sin conectores): no lleva conducto propio que conectar";
                        st.Commit();
                        placed = fi;
                        log.Add($"  {what}: «{symbol.FamilyName} : {symbol.Name}», cara hacia {Facing(outward)}; {note}.");
                    }
                    catch (Exception ex)
                    {
                        if (st.HasStarted() && !st.HasEnded()) st.RollBack();
                        log.Add($"  {what}: Revit no admite «{symbol.FamilyName}» ahí ({ex.Message}).");
                    }
                }
                if (placed is null)
                {
                    var half = new P3(t.WidthMm / 2, t.WidthMm / 2, t.WidthMm / 2);
                    int n = Math.Abs(t.Normal.X) > 0.5 ? 0 : Math.Abs(t.Normal.Y) > 0.5 ? 1 : 2;
                    half = n switch
                    {
                        0 => new P3(20, t.WidthMm / 2, t.HeightMm / 2),
                        1 => new P3(t.WidthMm / 2, 20, t.HeightMm / 2),
                        _ => new P3(t.WidthMm / 2, t.HeightMm / 2, 20)
                    };
                    placed = Box(doc, placement, level, t.Center - half, t.Center + half, t.Text);
                    log.Add($"  {what}: {(placed is null ? "no colocada" : "caja genérica con su medida (SUPUESTO)")}" +
                            (symbol is null ? $"; no hay familia de {IsoPartFamilies.Label(kind)} (cargue una desde Insertar › Cargar familia de Autodesk, busque " +
                                              $"{IsoPartFamilies.SearchHint(kind)}: la próxima vez se carga sola)." : "."));
                }
                if (placed is not null) created.Add(placed.Id);
            }

            // ---- Fancoil, plénum, campana, termostato.
            var walls = view.Boxes.Any(b => b.Kind == "termostato") ? WallFaces.Collect(doc) : null;
            var cadWalls = walls is null ? null : CadWallLines.Collect(doc);
            View? planeView = null;
            foreach (var b in view.Boxes)
            {
                string size = $"{b.Size.X:0}x{b.Size.Y:0}x{b.Size.Z:0} mm";
                if (b.Kind == "termostato")
                {
                    var d = new IsoDevice("TERMOSTATO", "", null, b.Center.Z, IsoDeviceKind.Otro, false, null, b.Center, null, b.Text, true);
                    var floor = At(b.Center with { Z = 0 });
                    var chooser = new ElectricFamilies(doc, library, log);
                    var choice = chooser.For(d);
                    Element? done = null;
                    if (choice is { } c && (c.Name.IndexOf("TERMOST", StringComparison.OrdinalIgnoreCase) >= 0 || c.Name.IndexOf("THERMOST", StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        var (fi, how, _) = ElectricPlacer.Place(doc, c.Symbol, d, floor, level, walls!, cadWalls!, null, ref planeView);
                        if (fi is not null) { Comment(fi, b.Text); done = fi; log.Add($"  TERMOSTATO a {b.Center.Z:0} mm: «{c.Name}», {how}."); }
                    }
                    if (done is null)
                    {
                        done = ElectricPlacer.Marker(doc, d, floor, level, walls!);
                        log.Add($"  TERMOSTATO a {b.Center.Z:0} mm: caja genérica (SUPUESTO); no hay familia de termostato en el proyecto ni en la biblioteca.");
                    }
                    if (done is not null) created.Add(done.Id);
                    continue;
                }
                IsoPartKind? kind = b.Kind switch { "fancoil" => IsoPartKind.Fancoil, "campana" => IsoPartKind.Campana, _ => null };
                FamilySymbol? symbol = kind is { } k ? IsoPartFamilies.Find(doc, k, library, log) : null;
                Element? placed = null;
                if (symbol is not null)
                {
                    if (!symbol.IsActive) { symbol.Activate(); doc.Regenerate(); }
                    using var st = new SubTransaction(doc);
                    st.Start();
                    try
                    {
                        var bottom = At(b.Center with { Z = b.Min.Z });
                        var fi = doc.Create.NewFamilyInstance(bottom, symbol, StructuralType.NonStructural);
                        double angle = Math.Atan2(placement.BasisX.Y, placement.BasisX.X);
                        if (Math.Abs(angle) > 1e-6)
                            ElementTransformUtils.RotateElement(doc, fi.Id, Line.CreateUnbound(bottom, XYZ.BasisZ), angle);
                        Comment(fi, b.Text);
                        st.Commit();
                        placed = fi;
                        log.Add($"  {b.Name} ({size}, base a {b.Min.Z:0} mm): «{symbol.FamilyName} : {symbol.Name}». Revise su giro y sus conexiones: " +
                                "las medidas y conectores de la familia no son los del dibujo.");
                    }
                    catch (Exception ex)
                    {
                        if (st.HasStarted() && !st.HasEnded()) st.RollBack();
                        log.Add($"  {b.Name}: Revit no admite «{symbol.FamilyName}» ahí ({ex.Message}).");
                    }
                }
                if (placed is null)
                {
                    placed = Box(doc, placement, level, b.Min, b.Max, b.Text);
                    log.Add($"  {b.Name} ({size}, base a {b.Min.Z:0} mm): {(placed is null ? "no colocado" : "caja genérica con las medidas del dibujo")}" +
                            (kind is { } k2 && symbol is null ? $"; no hay familia de {IsoPartFamilies.Label(k2)} (busque {IsoPartFamilies.SearchHint(k2)} en Insertar › Cargar familia de Autodesk)." : "."));
                }
                if (placed is not null) created.Add(placed.Id);
            }
            tx.Commit();
        }
        catch (Exception ex)
        {
            if (tx.HasStarted() && !tx.HasEnded()) tx.RollBack();
            log.Add("No se pudieron colocar las rejillas y equipos: " + ex.Message);
            created.Clear();
        }
        foreach (var p in report.Problems.Take(10)) log.Add("  " + p);
        return created;
    }

    private static string Facing(XYZ n) => Math.Abs(n.Z) > 0.7 ? (n.Z < 0 ? "abajo (de techo)" : "arriba") : "la estancia (en vertical)";

    /// <summary>Ancho y alto de la rejilla en los parámetros de la familia que los tengan (en ejemplar y editables).</summary>
    /// <summary>Medida (mm) del conducto cuyo extremo libre está más cerca del punto, a menos de <see cref="TerminalReachMm"/>.</summary>
    private static (double Width, double? Height)? NearestDuctSize(IEnumerable<Duct> ducts, XYZ at)
    {
        Connector? best = null;
        double bestFt = TerminalReachMm / 304.8;
        foreach (var d in ducts)
            foreach (Connector c in d.ConnectorManager.Connectors)
            {
                if (c.ConnectorType != ConnectorType.End || c.IsConnected) continue;
                double dist = c.Origin.DistanceTo(at);
                if (dist < bestFt) { bestFt = dist; best = c; }
            }
        if (best is null) return null;
        return best.Shape == ConnectorProfileType.Round ? (2 * best.Radius * 304.8, null) : (best.Width * 304.8, best.Height * 304.8);
    }

    private static void SetSize(FamilyInstance fi, double widthMm, double heightMm)
    {
        void Try(double mm, params string[] names)
        {
            foreach (var name in names)
                try
                {
                    if (fi.LookupParameter(name) is { IsReadOnly: false, StorageType: StorageType.Double } p) { p.Set(Ft(mm)); return; }
                }
                catch { /* el parámetro no admite el valor */ }
        }
        Try(widthMm, "Anchura", "Ancho", "Longitud de rejilla", "Width", "Grille Width", "Length");
        Try(heightMm, "Altura", "Alto", "Altura de rejilla", "Height", "Grille Height");
    }

    private static void Comment(Element e, string text)
    {
        try { if (e.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS) is { IsReadOnly: false } c) c.Set(text); } catch { /* opcional */ }
    }

    /// <summary>Caja genérica (DirectShape) entre dos esquinas del sistema local del isométrico (mm).</summary>
    private static DirectShape? Box(Document doc, Transform placement, Level level, P3 lo, P3 hi, string name)
    {
        try
        {
            double z0 = level.ProjectElevation + Ft(lo.Z), height = Ft(Math.Max(10, hi.Z - lo.Z));
            XYZ P(double x, double y) { var q = placement.OfPoint(new XYZ(Ft(x), Ft(y), 0)); return new XYZ(q.X, q.Y, z0); }
            double x1 = lo.X, x2 = Math.Max(hi.X, lo.X + 10), y1 = lo.Y, y2 = Math.Max(hi.Y, lo.Y + 10);
            var c = new[] { P(x1, y1), P(x2, y1), P(x2, y2), P(x1, y2) };
            var loop = new CurveLoop();
            for (int i = 0; i < 4; i++) loop.Append(Line.CreateBound(c[i], c[(i + 1) % 4]));
            if (!loop.IsCounterclockwise(XYZ.BasisZ)) loop.Flip();
            var solid = GeometryCreationUtilities.CreateExtrusionGeometry(new List<CurveLoop> { loop }, XYZ.BasisZ, height);
            var ds = DirectShape.CreateElement(doc, new ElementId(BuiltInCategory.OST_GenericModel));
            ds.ApplicationId = "CadMepRevit";
            ds.ApplicationDataId = "ISO-REV · " + name;
            ds.SetShape(new GeometryObject[] { solid });
            Comment(ds, name);
            return ds;
        }
        catch { return null; }
    }
}
