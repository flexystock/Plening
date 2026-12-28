using Autodesk.Revit.ApplicationServices;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Mechanical;
using CadMepRevit.Core;

namespace CadMepRevit.Revit;

/// <summary>
/// Rejillas y bocas de TraceBIM (16-12-2026). Las genéricas de la plantilla de Revit («M_Rejilla de escape») no se
/// ajustaban bien a la medida del bloque y su conexión no casaba con el conducto. Cuando el proyecto no tiene la familia
/// del bloque, se crea una sencilla, de la categoría Terminales de aire, desde la plantilla «Modelo genérico métrico» que
/// Revit instala siempre:
/// · una placa de la medida de la cara (la del nombre del bloque, «R5_825x225», o su huella en el plano), de 25 mm de
///   grueso, con su cara vista abajo (el origen de la familia está en ella);
/// · un cuello de la medida de la conexión, 100 mm hacia arriba, con un conector de conducto en su cara de arriba
///   mirando hacia arriba (hacia el conducto).
/// Redonda (boca de extracción, válvula, difusor circular) si el nombre lo dice; si no, rectangular.
/// Se crea en memoria y se carga sin guardar ningún archivo, ANTES de abrir la operación del modelo (cargar desde un
/// documento de familia exige que el proyecto no tenga una transacción abierta; en un Revit sin licencia no se puede guardar).
/// No se guarda en ningún sitio: es contenido de TraceBIM, no de Autodesk.
/// </summary>
public static class OwnGrilles
{
    public const string Prefix = "TraceBIM Rejilla";
    /// <summary>Distancia (mm) de la cara vista al conector: grueso de la placa + alto del cuello.</summary>
    public const double ConnectorOffsetMm = PlateMm + NeckMm;
    private const double PlateMm = 25, NeckMm = 100, NeckMarginMm = 50, NeckMinMm = 60;

    private static readonly string[] TemplateNames = { "Modelo genérico métrico.rft", "Metric Generic Model.rft" };

    /// <summary>¿Es una rejilla o boca propia de TraceBIM?</summary>
    public static bool IsOwn(string familyName) => familyName.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase);

    /// <summary>Redonda si el nombre del bloque lo dice (boca, válvula de extracción, difusor circular…).</summary>
    public static bool IsRound(string blockName)
    {
        string u = BlockNames.Clean(blockName).ToUpperInvariant();
        return new[] { "BOCA", "VALVULA", "VÁLVULA", "REDOND", "CIRCUL", "ROUND", "VALVE", "DISC" }.Any(u.Contains);
    }

    /// <summary>Nombre de la familia propia para un bloque de cara <paramref name="faceW"/> × <paramref name="faceH"/> mm.</summary>
    public static string NameFor(string blockName, double faceW, double faceH)
    {
        double a = Math.Round(Math.Max(faceW, faceH) / 5) * 5, b = Math.Round(Math.Min(faceW, faceH) / 5) * 5;
        return IsRound(blockName) ? $"{Prefix} redonda Ø{a:0}" : $"{Prefix} {a:0}x{b:0}";
    }

    /// <summary>
    /// Carga en el proyecto las rejillas propias que hacen falta (una por forma y medida). Sin ninguna transacción abierta.
    /// <paramref name="blocks"/>: nombre del bloque y su cara (mm); <paramref name="hasFamily"/>: el proyecto ya tiene la
    /// familia del bloque (entonces no hace falta).
    /// </summary>
    public static void Pregenerate(Document doc, IEnumerable<(string BlockName, double FaceW, double FaceH)> blocks,
        Func<string, bool> hasFamily, List<string> log)
    {
        var wanted = blocks.Where(b => !hasFamily(b.BlockName))
            .Select(b => (Name: NameFor(b.BlockName, b.FaceW, b.FaceH), Round: IsRound(b.BlockName),
                          W: Math.Max(b.FaceW, b.FaceH), H: IsRound(b.BlockName) ? Math.Max(b.FaceW, b.FaceH) : Math.Min(b.FaceW, b.FaceH)))
            .GroupBy(w => w.Name).Select(g => g.First()).ToList();
        if (wanted.Count == 0) return;
        var loaded = new HashSet<string>(new FilteredElementCollector(doc).OfClass(typeof(Family)).Cast<Family>().Select(f => f.Name));
        wanted.RemoveAll(w => loaded.Contains(w.Name));
        if (wanted.Count == 0) return;
        string? template = FindTemplate(doc.Application);
        if (template is null)
        {
            log.Add("No se encuentra la plantilla «Modelo genérico métrico» de Revit: las rejillas sin familia usan la genérica de la plantilla del proyecto.");
            return;
        }
        int made = 0;
        foreach (var (name, round, w, h) in wanted)
        {
            Document? fam = null;
            try
            {
                fam = Build(doc.Application, template, round, w, h);
                OwnFamilies.LoadUnsaved(doc, fam, name);
                made++;
            }
            catch (Exception ex) { log.Add($"No se pudo crear la rejilla '{name}': {ex.Message}. Se usa la genérica de Revit."); }
            finally { try { fam?.Close(false); } catch { /* ya cerrada */ } }
        }
        if (made > 0)
            log.Add($"Rejillas y bocas propias de TraceBIM creadas y cargadas: {made} (terminal de aire con la cara del bloque y su conexión arriba; " +
                    "sustitúyalas por las del fabricante cuando las tenga).");
    }

    /// <summary>Familia propia ya cargada para este bloque, o null.</summary>
    public static Family? Find(Document doc, string blockName, double faceW, double faceH)
    {
        string name = NameFor(blockName, faceW, faceH);
        return new FilteredElementCollector(doc).OfClass(typeof(Family)).Cast<Family>().FirstOrDefault(f => f.Name == name);
    }

    private static Document Build(Application app, string template, bool round, double wMm, double hMm)
    {
        var fam = app.NewFamilyDocument(template);
        try
        {
            using var t = new Transaction(fam, "TraceBIM: rejilla");
            t.Start();
            if (Category.GetCategory(fam, BuiltInCategory.OST_DuctTerminal) is { } terminals)
                fam.OwnerFamily.FamilyCategory = terminals;
            var level = SketchPlane.Create(fam, Plane.CreateByNormalAndOrigin(XYZ.BasisZ, XYZ.Zero));
            var plate = new CurveArrArray();
            plate.Append(round ? Circle(Ft(wMm) / 2, 0) : Rectangle(Ft(wMm), Ft(hMm), 0));
            fam.FamilyCreate.NewExtrusion(true, plate, level, Ft(PlateMm));
            double neckW = Math.Max(NeckMinMm, wMm - NeckMarginMm), neckH = Math.Max(NeckMinMm, hMm - NeckMarginMm);
            neckW = Math.Min(neckW, wMm); neckH = Math.Min(neckH, hMm);
            var top = SketchPlane.Create(fam, Plane.CreateByNormalAndOrigin(XYZ.BasisZ, new XYZ(0, 0, Ft(PlateMm))));
            var neckProfile = new CurveArrArray();
            neckProfile.Append(round ? Circle(Ft(neckW) / 2, Ft(PlateMm)) : Rectangle(Ft(neckW), Ft(neckH), Ft(PlateMm)));
            var neck = fam.FamilyCreate.NewExtrusion(true, neckProfile, top, Ft(NeckMm));
            fam.Regenerate();
            var face = TopFace(neck) ?? throw new InvalidOperationException("no se encontró la cara del cuello para el conector");
            var connector = ConnectorElement.CreateDuctConnector(fam, DuctSystemType.Global,
                round ? ConnectorProfileType.Round : ConnectorProfileType.Rectangular, face.Reference);
            if (round) connector.get_Parameter(BuiltInParameter.CONNECTOR_RADIUS)?.Set(Ft(neckW) / 2);
            else
            {
                connector.get_Parameter(BuiltInParameter.CONNECTOR_WIDTH)?.Set(Ft(neckW));
                connector.get_Parameter(BuiltInParameter.CONNECTOR_HEIGHT)?.Set(Ft(neckH));
            }
            t.Commit();
            return fam;
        }
        catch
        {
            fam.Close(false);
            throw;
        }
    }

    private static PlanarFace? TopFace(Extrusion neck)
    {
        var options = new Options { ComputeReferences = true, DetailLevel = ViewDetailLevel.Fine };
        PlanarFace? best = null;
        foreach (var obj in neck.get_Geometry(options))
            if (obj is Solid solid)
                foreach (Face f in solid.Faces)
                    if (f is PlanarFace pf && pf.FaceNormal.Z > 0.99 && (best is null || pf.Origin.Z > best.Origin.Z)) best = pf;
        return best;
    }

    private static string? FindTemplate(Application app)
    {
        var folders = new List<string>();
        void Add(string? f) { if (!string.IsNullOrWhiteSpace(f) && Directory.Exists(f) && !folders.Contains(f!)) folders.Add(f!); }
        Add(app.FamilyTemplatePath);
        if (Directory.GetParent(app.FamilyTemplatePath ?? "")?.FullName is string parent && Directory.Exists(parent))
            foreach (var sub in new[] { "Spanish", "English" }.Select(l => Path.Combine(parent, l)).Concat(Directory.GetDirectories(parent)))
                Add(sub);
        Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Autodesk", $"RVT {app.VersionNumber}", "Family Templates", "English"));
        foreach (var folder in folders)
            foreach (var n in TemplateNames)
                if (File.Exists(Path.Combine(folder, n))) return Path.Combine(folder, n);
        return null;
    }

    private sealed class KeepProjectOptions : IFamilyLoadOptions
    {
        public bool OnFamilyFound(bool familyInUse, out bool overwriteParameterValues) { overwriteParameterValues = false; return false; }
        public bool OnSharedFamilyFound(Family sharedFamily, bool familyInUse, out FamilySource source, out bool overwriteParameterValues)
        { source = FamilySource.Project; overwriteParameterValues = false; return false; }
    }

    private static double Ft(double mm) => mm / 304.8;

    /// <summary>Rectángulo centrado de a × b (pies) a la cota z: en el plano de su boceto.</summary>
    private static CurveArray Rectangle(double a, double b, double z)
    {
        var p = new[] { new XYZ(-a / 2, -b / 2, z), new XYZ(a / 2, -b / 2, z), new XYZ(a / 2, b / 2, z), new XYZ(-a / 2, b / 2, z) };
        var c = new CurveArray();
        for (int i = 0; i < 4; i++) c.Append(Line.CreateBound(p[i], p[(i + 1) % 4]));
        return c;
    }

    private static CurveArray Circle(double r, double z)
    {
        var c = new CurveArray();
        var center = new XYZ(0, 0, z);
        c.Append(Arc.Create(center, r, 0, Math.PI, XYZ.BasisX, XYZ.BasisY));
        c.Append(Arc.Create(center, r, Math.PI, 2 * Math.PI, XYZ.BasisX, XYZ.BasisY));
        return c;
    }
}
