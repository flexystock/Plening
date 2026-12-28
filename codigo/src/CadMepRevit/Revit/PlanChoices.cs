using Autodesk.Revit.DB;
using CadMepRevit.Core;

namespace CadMepRevit.Revit;

/// <summary>
/// Propuestas por defecto del plan: sistema por nombre de capa, categoría y altura de los marcadores de bloque. Estaban
/// en el asistente ImportForm (retirado el 10-12-2026); las usa AutoPlanner.
/// </summary>
internal static class PlanChoices
{
    internal static string? SuggestSystem(string layer, List<string> names)
    {
        if (names.Count == 0) return null;
        string l = layer.ToUpperInvariant();
        (string[] layerKeys, string[] systemKeys)[] rules =
        {
            (new[] { "RACS", "RECIRC", "RETORNO_CALIENTE", "RETORNO CALIENTE" }, new[] { "RETORNO", "RECIRC", "RETURN" }),
            (new[] { "ACS", "CALIENTE", "HOT" }, new[] { "CALIENTE", "HOT" }),
            (new[] { "AF", "FRIA", "FRÍA", "COLD" }, new[] { "FRÍA", "FRIA", "COLD" }),
            (new[] { "SANEAM", "FECAL", "RESIDUAL", "SANIT" }, new[] { "SANIT", "RESIDUAL" }),
            (new[] { "PLUVIAL", "STORM" }, new[] { "PLUVIAL", "STORM", "SANIT" }),
            (new[] { "VENTILACI" }, new[] { "VENTIL", "VENT" }),
            (new[] { "PCI", "BIE", "INCEND", "FIRE", "ROCIA", "SPRINK" }, new[] { "INCEND", "FIRE", "SPRINK", "ROCIA" }),
            (new[] { "IMPUL", "SUPPLY", "IMP" }, new[] { "IMPUL", "SUPPLY", "SUMINISTRO" }),
            (new[] { "RETORNO", "RETURN", "RET" }, new[] { "RETORNO", "RETURN" }),
            (new[] { "EXTRAC", "EXHAUST" }, new[] { "EXTRAC", "EXHAUST", "ESCAPE" }),
            (new[] { "CALEF", "IDA", "HYDRONIC" }, new[] { "IDA", "SUPPLY", "SUMINISTRO HIDR", "HYDRONIC SUPPLY" }),
        };
        foreach (var (lk, sk) in rules)
        {
            if (!lk.Any(k => l.Contains(k))) continue;
            var hit = names.FirstOrDefault(n => sk.Any(k => n.ToUpperInvariant().Contains(k)));
            if (hit != null) return hit;
        }
        return names[0];
    }

    internal static readonly (string Label, BuiltInCategory Cat)[] MarkerCategories =
    {
        ("Equipo mecánico", BuiltInCategory.OST_MechanicalEquipment),
        ("Terminal de aire", BuiltInCategory.OST_DuctTerminal),
        ("Accesorio de conducto", BuiltInCategory.OST_DuctAccessory),
        ("Accesorio de tubería", BuiltInCategory.OST_PipeAccessory),
        ("Aparato eléctrico", BuiltInCategory.OST_ElectricalFixtures),
        ("Luminaria", BuiltInCategory.OST_LightingFixtures),
        ("Dispositivo de iluminación", BuiltInCategory.OST_LightingDevices),
        ("Equipo eléctrico", BuiltInCategory.OST_ElectricalEquipment),
        ("Protección contra incendios", BuiltInCategory.OST_FireProtection),
        ("Dispositivo de alarma de incendios", BuiltInCategory.OST_FireAlarmDevices),
        ("Aparato sanitario", BuiltInCategory.OST_PlumbingFixtures),
        ("Modelo genérico", BuiltInCategory.OST_GenericModel),
    };

    internal static string CategoryFor(BlockRole role) => CategoryFor(role, "");

    /// <summary>Categoría del marcador 3D según la función del bloque (y su nombre, para distinguir cuadros, detectores…).</summary>
    internal static string CategoryFor(BlockRole role, string blockName)
    {
        string u = BlockNames.Clean(blockName ?? "").ToUpperInvariant();
        bool Any(params string[] k) => k.Any(u.Contains);
        return role switch
        {
            BlockRole.Equipo => "Equipo mecánico",
            BlockRole.Terminal => "Terminal de aire",
            BlockRole.Electrico => Any("CUADRO", "CGP", "EMBARRADO", "BORNERO", "_EQE_", "PANEL") ? "Equipo eléctrico" : "Aparato eléctrico",
            BlockRole.Sanitario => "Aparato sanitario",
            BlockRole.Accesorio => BlockNames.IsDuctAccessory(blockName ?? "") ? "Accesorio de conducto" : "Accesorio de tubería",
            BlockRole.Luminaria => "Luminaria",
            BlockRole.MandoIluminacion => "Dispositivo de iluminación",
            BlockRole.Pci => Any("DETECTOR", "_DET_", "PULSADOR", "SIRENA", "AVISADOR", "CENTRAL", "_DAI_", "TERMOVELOCIM")
                ? "Dispositivo de alarma de incendios" : "Protección contra incendios",
            _ => "Modelo genérico"
        };
    }

    /// <summary>Alto del marcador: el escrito en el nombre (600x100 → 100) o un valor supuesto que se marca para revisar.</summary>
    internal static (double Mm, bool Assumed) DefaultMarkerHeight(string blockName, BlockRole role)
    {
        if (BlockNames.SizeInName(blockName) is { } s) return (s.H, false);
        string u = BlockNames.Clean(blockName).ToUpperInvariant();
        return (role switch
        {
            BlockRole.Equipo => 300,
            BlockRole.Conector => 50,
            BlockRole.Pci when u.Contains("EXTINTOR") => 550,
            BlockRole.Pci when u.Contains("BIE") => 800,
            BlockRole.Electrico when u.Contains("CUADRO") || u.Contains("CGP") => 500,
            _ => 100
        }, true);
    }
}
