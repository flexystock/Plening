using CadMepRevit.Core;

namespace CadMepRevit.Config;

/// <summary>
/// Regla de colocación vertical de tuberías y conductos. Módulo de CONFIGURACIÓN aislado: aquí solo hay
/// valores y textos; la construcción está en Revit/MepBuilder.cs y Revit/MepBuilder.Ceiling.cs.
/// </summary>
public static class PlacementConfig
{
    /// <summary>
    /// Regla activa (25-11-2026, decisión del usuario): los conductos, las tuberías horizontales sin cota en el plano, las
    /// bandejas y los tubos eléctricos SIGUEN EL TECHO: su parte de arriba queda a <see cref="CeilingClearanceMm"/> bajo la
    /// cara inferior del forjado de encima (proyecto y vínculos). Donde el forjado sube o baja, el tramo sube o baja con
    /// dos codos. La planta es siempre la del CAD. Lo que el plano fija (pendientes, cotas) no se cambia.
    /// Sin forjado encima, el eje queda a la «Altura sobre el nivel» (2500 mm), como antes, y el informe lo dice.
    /// La regla «bajo_forjado» anterior se quitó el 10-12-2026 (no se aplicaba).
    /// </summary>
    public static readonly string PLACEMENT_RULE = RuleFollowCeiling;

    /// <summary>Identificador de la regla del motor de CadMepRevit2: eje a altura fija sobre el nivel.</summary>
    public const string RuleFixedHeight = "altura_fija";

    /// <summary>Identificador de la regla «sigue el techo».</summary>
    public const string RuleFollowCeiling = "sigue_techo";

    public static bool FollowsCeiling => PLACEMENT_RULE == RuleFollowCeiling;

    /// <summary>Separación entre la parte de arriba del tramo y la cara inferior del forjado (decisión del usuario).</summary>
    public const double CeilingClearanceMm = 100;

    /// <summary>Distancia entre puntos de comprobación del forjado a lo largo de cada tramo (mm).</summary>
    public const double CeilingSampleStepMm = 200;

    /// <summary>Descripción de la regla «sigue el techo» para los informes.</summary>
    public const string FollowCeilingText =
        "la parte de arriba de conductos, tuberías horizontales sin cota en el plano, bandejas y tubos eléctricos queda a 100 mm " +
        "bajo la cara inferior del forjado de encima (del proyecto o de los modelos vinculados); donde el forjado sube o baja, " +
        "el tramo sube o baja con dos codos; la planta es la del CAD; en cada unión todos los tramos van a la cota del más bajo; " +
        "sin forjado encima, eje a la «Altura sobre el nivel» (2500 mm); lo que el plano fija (pendientes y cotas) no cambia";

    /// <summary>Descripción de la regla de altura fija para los informes.</summary>
    public const string FixedHeightText =
        "eje de tuberías, conductos, bandejas y tubos a la «Altura sobre el nivel» (2500 mm)";
}
