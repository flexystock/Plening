using Autodesk.Revit.DB;

namespace CadMepRevit.Revit;

/// <summary>
/// Carga en el proyecto una familia propia de TraceBIM creada en memoria (sin guardar), con su nombre.
/// Un documento de familia que nunca se ha guardado se carga con el nombre provisional de Revit («Familia1», «Family1»…):
/// así se cargaban las luminarias el 16-12-2026 y luego no se encontraban por su nombre «TraceBIM Luminaria …» (quedaban
/// como caja). Aquí se renombra al cargarla. Si el proyecto ya tuviera una familia con ese nombre provisional, se aparta un
/// momento para no mezclarlas y se le devuelve su nombre. Necesita que el proyecto NO tenga ninguna transacción abierta.
/// </summary>
internal static class OwnFamilies
{
    public static Family LoadUnsaved(Document project, Document familyDoc, string name)
    {
        string provisional = familyDoc.Title.EndsWith(".rfa", StringComparison.OrdinalIgnoreCase)
            ? familyDoc.Title.Substring(0, familyDoc.Title.Length - 4) : familyDoc.Title;
        Family? clash = Families(project).FirstOrDefault(f => f.Name.Equals(provisional, StringComparison.OrdinalIgnoreCase));
        string? clashName = clash?.Name;
        if (clash != null) Rename(project, clash, clash.Name + " (TraceBIM " + Guid.NewGuid().ToString("N").Substring(0, 6) + ")");
        Family? loaded = null;
        try
        {
            loaded = familyDoc.LoadFamily(project, new KeepExisting())
                     ?? throw new InvalidOperationException("Revit no cargó la familia creada");
            Rename(project, loaded, name);
            return loaded;
        }
        finally
        {
            if (clash != null && clashName != null && clash.IsValidObject)
                try { Rename(project, clash, clashName); } catch { /* se queda con el nombre apartado */ }
        }
    }

    private static IEnumerable<Family> Families(Document doc) =>
        new FilteredElementCollector(doc).OfClass(typeof(Family)).Cast<Family>();

    /// <summary>Renombra la familia y, si tiene un solo tipo, también el tipo (en su propia transacción).</summary>
    private static void Rename(Document doc, Family family, string name)
    {
        using var t = new Transaction(doc, "TraceBIM: nombre de familia propia");
        t.Start();
        family.Name = name;
        var types = family.GetFamilySymbolIds().Select(doc.GetElement).OfType<FamilySymbol>().ToList();
        if (types.Count == 1 && types[0].Name != name)
            try { types[0].Name = name; } catch { /* el nombre del tipo es opcional */ }
        t.Commit();
    }

    private sealed class KeepExisting : IFamilyLoadOptions
    {
        public bool OnFamilyFound(bool familyInUse, out bool overwriteParameterValues) { overwriteParameterValues = false; return false; }
        public bool OnSharedFamilyFound(Family sharedFamily, bool familyInUse, out FamilySource source, out bool overwriteParameterValues)
        { source = FamilySource.Project; overwriteParameterValues = false; return false; }
    }
}
