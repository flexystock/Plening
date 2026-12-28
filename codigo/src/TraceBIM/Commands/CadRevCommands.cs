using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using CadMepRevit.Commands;
using CadMepRevit.Core;

namespace TraceBIM.Addin.Commands.CadRev;

// Botones de CAD-REV. Están en TraceBIM.dll (heredan del motor, CadMepRevit.dll) para que Revit 2026 y 2027 los
// carguen en el mismo contexto aislado que el resto del complemento. Cada uno solo dice qué instalación modela.

/// <summary>CAD-REV · Tuberías: cotas, pendientes, codos, tes, reducciones y accesorios.</summary>
[Transaction(TransactionMode.Manual)]
[Regeneration(RegenerationOption.Manual)]
public sealed class CadRevPipesCommand : ModelFromCadCommand { protected override ModelScope? Scope => ModelScope.Tuberias; }

/// <summary>CAD-REV · Conductos con sus uniones, rejillas, difusores, compuertas y equipos de clima.</summary>
[Transaction(TransactionMode.Manual)]
[Regeneration(RegenerationOption.Manual)]
public sealed class CadRevDuctsCommand : ModelFromCadCommand { protected override ModelScope? Scope => ModelScope.Conductos; }

/// <summary>CAD-REV · Bandejas de cables y tubos eléctricos.</summary>
[Transaction(TransactionMode.Manual)]
[Regeneration(RegenerationOption.Manual)]
public sealed class CadRevTraysCommand : ModelFromCadCommand { protected override ModelScope? Scope => ModelScope.Bandejas; }

/// <summary>CAD-REV · Luminarias, interruptores y detectores de presencia.</summary>
[Transaction(TransactionMode.Manual)]
[Regeneration(RegenerationOption.Manual)]
public sealed class CadRevLightingCommand : ModelFromCadCommand { protected override ModelScope? Scope => ModelScope.Luminarias; }


/// <summary>ISO-REV · Tuberías: la red de tuberías de un isométrico CAD, colocada con un clic en su bajante.</summary>
[Transaction(TransactionMode.Manual)]
[Regeneration(RegenerationOption.Manual)]
public sealed class IsoRevPipesCommand : IsometricCommand { protected override MepKind Kind => MepKind.Tuberia; }

/// <summary>
/// ISO-REV · Conductos (y ventilación): la red de conductos de una línea de un isométrico CAD, con sus montantes, bocas,
/// rejillas y campana; por coordenadas o con un clic en su montante o punto de referencia.
/// </summary>
[Transaction(TransactionMode.Manual)]
[Regeneration(RegenerationOption.Manual)]
public sealed class IsoRevDuctsCommand : IsometricCommand { protected override MepKind Kind => MepKind.Conducto; }

/// <summary>ISO-REV · Climatización: conductos dibujados como cajas, rejillas, fancoil, plénum, agua y termostato.</summary>
[Transaction(TransactionMode.Manual)]
[Regeneration(RegenerationOption.Manual)]
public sealed class IsoRevClimateCommand : IsometricCommand
{
    protected override MepKind Kind => MepKind.Conducto;
    protected override IsoMode Mode => IsoMode.Climatizacion;
}

/// <summary>ISO-REV · Mapeado: reparte las viviendas tipo por el mapeado de una planta entera.</summary>
[Transaction(TransactionMode.Manual)]
[Regeneration(RegenerationOption.Manual)]
public sealed class IsoRevMappingCommand : FloorMappingCommand { }

/// <summary>ISO-REV · Electricidad: tomas, mecanismos, luminarias y cuadro de un isométrico de electricidad.</summary>
[Transaction(TransactionMode.Manual)]
[Regeneration(RegenerationOption.Manual)]
public sealed class IsoRevElectricCommand : IsoElectricCommand { }

/// <summary>Los botones de CAD-REV solo se activan con un proyecto abierto (no en el editor de familias).</summary>
public sealed class CadRevAvailability : IExternalCommandAvailability
{
    public bool IsCommandAvailable(UIApplication applicationData, CategorySet selectedCategories) =>
        applicationData.ActiveUIDocument?.Document is { IsFamilyDocument: false };
}
