using Autodesk.Revit.ApplicationServices;

namespace CadMepRevit;

/// <summary>
/// Idioma de la cinta de TraceBIM (16-12-2026): con Revit en español, los nombres y descripciones de los botones van en
/// español; en cualquier otro idioma, en inglés. Las ventanas e informes del complemento siguen en español.
/// </summary>
public static class RibbonLanguage
{
    /// <summary>¿Cinta en inglés? Se fija al arrancar Revit (<see cref="Set"/>).</summary>
    public static bool English { get; private set; }

    /// <summary>Lee el idioma de Revit: español → español; cualquier otro → inglés.</summary>
    public static void Set(LanguageType revitLanguage) => English = revitLanguage != LanguageType.Spanish;

    /// <summary>El texto en el idioma de la cinta.</summary>
    public static string T(string es, string en) => English ? en : es;
}
