using CadMepRevit.Core;

/// <summary>Botón Exportar: nombres de archivo (docs/ESPEC_EXPORTAR_2026-12-14.md).</summary>
public static class ExportNamesTests
{
    public static void Run(Action<bool, string> check)
    {
        Console.WriteLine("2x) Exportar: nombres de archivo");
        check(ExportNames.ForSheet("2498-26", "IF-02", "Fontanería planta baja") == "2498-26_IF-02 - Fontanería planta baja",
            "Exportar: lámina con número de proyecto");
        check(ExportNames.ForSheet("", "IF-02", "Fontanería planta baja") == "IF-02 - Fontanería planta baja",
            "Exportar: sin número de proyecto, sin prefijo");
        check(ExportNames.ForSheet("P1", "", "Portada") == "P1_Portada", "Exportar: lámina sin número");
        check(ExportNames.ForView("P1", "Planta 1 - Fontanería") == "P1_Planta 1 - Fontanería", "Exportar: vista suelta");
        check(ExportNames.ForSheet("P/1", "A:01", "Sección \"A\"*?") == "P-1_A-01 - Sección -A---", "Exportar: caracteres no válidos cambiados por «-»");
        check(ExportNames.Clean("  Planta   baja.  ") == "Planta baja", "Exportar: espacios dobles y punto final fuera");
        check(ExportNames.Clean(new string('x', 200)).Length == ExportNames.MaxLength, "Exportar: nombres largos recortados a 150");
        check(ExportNames.ForCombined("P1", "Entrega fontanería", new DateTime(2026, 12, 14)) == "P1_Entrega fontanería",
            "Exportar: PDF combinado con el nombre del conjunto");
        check(ExportNames.ForCombined("P1", null, new DateTime(2026, 12, 14)) == "P1_Láminas 2026-12-14",
            "Exportar: PDF combinado sin conjunto, con la fecha");
        var unique = new ExportNames.Unique();
        check(unique.Take("A") == "A" && unique.Take("a") == "a (2)" && unique.Take("A") == "A (3)",
            "Exportar: nombres repetidos con « (2)», « (3)» (sin distinguir mayúsculas)");
    }
}
