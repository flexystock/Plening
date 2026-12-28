using Autodesk.Revit.ApplicationServices;
using Autodesk.Revit.DB;
using CadMepRevit.Core;

namespace CadMepRevit.Revit;

/// <summary>
/// Luminarias de TraceBIM: cuando ni el proyecto ni la biblioteca tienen una familia de luminaria para un bloque (la
/// biblioteca que instala Revit no trae ninguna), se crea una familia sencilla con la plantilla de familia «Luminaria
/// métrica» que Revit instala siempre (en 2024 solo en inglés: «Metric Lighting Fixture»), sin anfitrión, con la forma y
/// el tamaño del bloque: redonda (downlights, focos, puntos de luz) o rectangular (paneles, plafones, tiras). Es un
/// elemento de la categoría Luminarias en su sitio, en lugar de una caja. Se crea en un archivo temporal que se borra al
/// cargarla: no se guarda ninguna familia en el programa ni en el equipo. Una familia por forma y tamaño (redondeado a
/// 10 mm); si el proyecto ya la tiene, se reutiliza.
/// </summary>
public static class OwnLuminaires
{
    public const string Prefix = "TraceBIM Luminaria";
    private const double ThicknessMm = 60;

    private static readonly string[] TemplateNames = { "Luminaria métrica.rft", "Metric Lighting Fixture.rft" };

    /// <summary>
    /// Familia para un bloque de luminaria de <paramref name="sizeXmm"/> × <paramref name="sizeYmm"/> (huella del bloque).
    /// Null si no hay plantilla de luminaria instalada o falla la creación (el motivo va a <paramref name="log"/>).
    /// </summary>
    public static Family? Ensure(Document doc, string blockName, double sizeXmm, double sizeYmm, List<string> log)
    {
        var (name, round, a, b) = Describe(blockName, sizeXmm, sizeYmm);
        var existing = new FilteredElementCollector(doc).OfClass(typeof(Family)).Cast<Family>().FirstOrDefault(f => f.Name == name);
        if (existing != null) return existing;

        // Creada antes de abrir la operación (ver Pregenerate): solo se carga.
        string? file = Ready.TryGetValue(name, out var made) && File.Exists(made) ? made : null;
        string folder = file != null ? "" : Path.Combine(Path.GetTempPath(), "TraceBIM_" + Guid.NewGuid().ToString("N"));
        try
        {
            if (file is null)
            {
                string? template = FindTemplate(doc.Application);
                if (template is null)
                {
                    log.Add("No se encuentra la plantilla de familia «Luminaria métrica» de Revit (carpeta Family Templates): las luminarias sin familia quedan como marcador 3D.");
                    return null;
                }
                file = Create(doc.Application, template, folder, name, round, a, b);
            }
            if (!doc.LoadFamily(file, out Family loaded) || loaded is null)
                throw new InvalidOperationException("Revit no cargó la familia creada");
            log.Add($"Bloque '{BlockNames.Clean(blockName)}': sin familia de luminaria en el proyecto ni en la biblioteca; se crea '{name}' " +
                    "(familia sencilla de TraceBIM, categoría Luminarias, sin anfitrión). Sustitúyala por la del fabricante cuando la tenga.");
            return loaded;
        }
        catch (Exception ex)
        {
            log.Add($"No se pudo crear la luminaria '{name}': {ex.Message}. Esas luminarias quedan como marcador 3D.");
            return null;
        }
        finally
        {
            try { if (folder.Length > 0 && Directory.Exists(folder)) Directory.Delete(folder, true); } catch { /* temporal: lo limpia Windows */ }
        }
    }

    /// <summary>Nombre, forma y medida (mm, redondeada a 10) de la familia propia para un bloque de esa huella.</summary>
    public static (string Name, bool Round, double A, double B) Describe(string blockName, double sizeXmm, double sizeYmm)
    {
        // a en el eje X del bloque y b en el Y: la familia se coloca con el giro del bloque.
        double a = sizeXmm, b = sizeYmm;
        if (!(Math.Max(a, b) > 20) || Math.Max(a, b) > 5000) { a = 600; b = 600; }     // huella sin medir o absurda: 600x600
        if (a < 20) a = Math.Min(b, 100);
        if (b < 20) b = Math.Min(a, 100);
        bool round = IsRound(blockName, Math.Max(a, b), Math.Min(a, b));
        if (round) a = b = Math.Max(a, b);
        a = Math.Round(a / 10) * 10;
        b = Math.Round(b / 10) * 10;
        return (round ? $"{Prefix} redonda Ø{a:0}" : $"{Prefix} {a:0}x{b:0}", round, a, b);
    }

    /// <summary>Archivos .rfa ya creados en esta ejecución (nombre de familia → archivo temporal).</summary>
    private static readonly Dictionary<string, string> Ready = new(StringComparer.Ordinal);
    private static string? _readyFolder;

    /// <summary>
    /// Carga en el proyecto las luminarias propias ANTES de abrir la operación del modelo, sin guardar ningún archivo: la
    /// familia se crea en memoria y se carga directamente desde su documento (<c>Document.LoadFamily(proyecto)</c>, que
    /// exige que el proyecto no tenga una transacción abierta). En Revit 2024, guardarla en un archivo temporal fallaba
    /// siempre con «Saving is not allowed in the current application mode», dentro y fuera de la operación, y todas las
    /// luminarias quedaban como caja. Después, <see cref="Ensure"/> las encuentra ya cargadas. Solo las que hacen falta:
    /// bloques sin familia con su nombre en el proyecto (<paramref name="hasFamily"/>).
    /// </summary>
    public static void Pregenerate(Document doc, IEnumerable<(string BlockName, double X, double Y)> blocks, Func<string, bool> hasFamily, List<string> log)
    {
        Cleanup();
        var wanted = blocks.Where(b => !hasFamily(b.BlockName)).Select(b => Describe(b.BlockName, b.X, b.Y))
            .GroupBy(d => d.Name).Select(g => g.First()).ToList();
        if (wanted.Count == 0) return;
        var loaded = new HashSet<string>(new FilteredElementCollector(doc).OfClass(typeof(Family)).Cast<Family>().Select(f => f.Name));
        wanted.RemoveAll(w => loaded.Contains(w.Name));
        if (wanted.Count == 0) return;
        string? template = FindTemplate(doc.Application);
        if (template is null) return;   // Ensure lo dice en el informe
        foreach (var (name, round, a, b) in wanted)
        {
            Document? fam = null;
            try
            {
                fam = Build(doc.Application, template, name, round, a, b);
                OwnFamilies.LoadUnsaved(doc, fam, name);
                log.Add($"Luminaria propia '{name}' creada y cargada en el proyecto (familia sencilla de TraceBIM, categoría Luminarias, sin anfitrión). " +
                        "Sustitúyala por la del fabricante cuando la tenga.");
            }
            catch (Exception ex) { log.Add($"No se pudo crear la luminaria '{name}': {ex.Message}. Esas luminarias quedan como marcador 3D."); }
            finally { try { fam?.Close(false); } catch { /* ya cerrada */ } }
        }
    }

    /// <summary>Opciones de carga: si ya existe, se usa la del proyecto tal cual.</summary>
    private sealed class OverwriteOptions : IFamilyLoadOptions
    {
        public bool OnFamilyFound(bool familyInUse, out bool overwriteParameterValues) { overwriteParameterValues = false; return false; }
        public bool OnSharedFamilyFound(Family sharedFamily, bool familyInUse, out FamilySource source, out bool overwriteParameterValues)
        { source = FamilySource.Project; overwriteParameterValues = false; return false; }
    }

    /// <summary>Borra los archivos temporales de <see cref="Pregenerate"/>.</summary>
    public static void Cleanup()
    {
        Ready.Clear();
        try { if (_readyFolder != null && Directory.Exists(_readyFolder)) Directory.Delete(_readyFolder, true); } catch { /* temporal */ }
        _readyFolder = null;
    }

    /// <summary>Crea la familia desde la plantilla y la guarda en <paramref name="folder"/>. Devuelve el archivo.</summary>
    private static string Create(Application app, string template, string folder, string name, bool round, double a, double b)
    {
        Directory.CreateDirectory(folder);
        string file = Path.Combine(folder, name.Replace("Ø", "D") + ".rfa");
        Document? fam = null;
        try
        {
            fam = Build(app, template, name, round, a, b);
            fam.SaveAs(file, new SaveAsOptions { OverwriteExistingFile = true });
            return file;
        }
        finally
        {
            try { fam?.Close(false); } catch { /* ya cerrada */ }
        }
    }

    /// <summary>Documento de familia nuevo (sin guardar) con el volumen de la luminaria.</summary>
    private static Document Build(Application app, string template, string name, bool round, double a, double b)
    {
        var fam = app.NewFamilyDocument(template);
        try
        {
            using (var t = new Transaction(fam, "TraceBIM: luminaria"))
            {
                t.Start();
                var plane = SketchPlane.Create(fam, Plane.CreateByNormalAndOrigin(XYZ.BasisZ, XYZ.Zero));
                var profile = new CurveArrArray();
                profile.Append(round ? Circle(Ft(a) / 2) : Rectangle(Ft(a), Ft(b)));
                // Hacia abajo desde el punto de colocación: queda pegada bajo el techo o el forjado a la altura que se le da.
                var body = fam.FamilyCreate.NewExtrusion(true, profile, plane, -Ft(ThicknessMm));
                if (body is null) throw new InvalidOperationException("Revit no creó el volumen de la luminaria");
                t.Commit();
            }
            return fam;
        }
        catch
        {
            fam.Close(false);
            throw;
        }
    }

    /// <summary>Redonda si el nombre lo dice (downlight, foco, punto de luz…) o la huella es casi cuadrada y pequeña.</summary>
    public static bool IsRound(string blockName, double a, double b)
    {
        string u = BlockNames.Clean(blockName).ToUpperInvariant();
        if (new[] { "PANEL", "PLACA", "PANTALLA", "REGLETA", "TIRA", "LINEAL", "FLUORESC", "600X600", "1200" }.Any(u.Contains)) return false;
        if (new[] { "DOWNLIGHT", "FOCO", "REDOND", "CIRCUL", "SPOT", "OJO DE BUEY" }.Any(u.Contains)) return true;
        return b > 0.9 * a && a <= 350;
    }

    private static string? FindTemplate(Application app)
    {
        var folders = new List<string>();
        void Add(string? f) { if (!string.IsNullOrWhiteSpace(f) && Directory.Exists(f) && !folders.Contains(f!)) folders.Add(f!); }
        Add(app.FamilyTemplatePath);
        // Las demás carpetas de idioma de la misma instalación (en 2024 la española no trae la de luminaria).
        if (Directory.GetParent(app.FamilyTemplatePath ?? "")?.FullName is string parent && Directory.Exists(parent))
            foreach (var sub in new[] { "Spanish", "English" }.Select(l => Path.Combine(parent, l)).Concat(Directory.GetDirectories(parent)))
                Add(sub);
        Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Autodesk", $"RVT {app.VersionNumber}", "Family Templates", "English"));
        foreach (var folder in folders)
            foreach (var n in TemplateNames)
                if (File.Exists(Path.Combine(folder, n))) return Path.Combine(folder, n);
        // Otro idioma: una plantilla de luminaria sin anfitrión, ni lineal ni de foco.
        foreach (var folder in folders)
        {
            var any = Directory.GetFiles(folder, "*.rft").FirstOrDefault(f =>
            {
                string n = Path.GetFileNameWithoutExtension(f).ToUpperInvariant();
                return (n.Contains("LUMINAIRE") || n.Contains("LIGHTING FIXTURE") || n.Contains("LUMINARIA")) &&
                       !new[] { "BASED", "BASADA", "LINEAR", "LINEAL", "SPOT", "FOCO", "MUR", "WALL", "CEIL", "TECHO" }.Any(n.Contains);
            });
            if (any != null) return any;
        }
        return null;
    }

    private static double Ft(double mm) => mm / 304.8;

    private static CurveArray Rectangle(double a, double b)
    {
        var p = new[] { new XYZ(-a / 2, -b / 2, 0), new XYZ(a / 2, -b / 2, 0), new XYZ(a / 2, b / 2, 0), new XYZ(-a / 2, b / 2, 0) };
        var c = new CurveArray();
        for (int i = 0; i < 4; i++) c.Append(Line.CreateBound(p[i], p[(i + 1) % 4]));
        return c;
    }

    private static CurveArray Circle(double r)
    {
        var c = new CurveArray();
        c.Append(Arc.Create(XYZ.Zero, r, 0, Math.PI, XYZ.BasisX, XYZ.BasisY));
        c.Append(Arc.Create(XYZ.Zero, r, Math.PI, 2 * Math.PI, XYZ.BasisX, XYZ.BasisY));
        return c;
    }
}
