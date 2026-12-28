# 1. Overview

[← Index](../../README.md) · [Español](../es/01-vision-general.md)

TraceBIM is a C# add-in for Autodesk Revit 2023–2027. When Revit starts, it creates one ribbon tab, **«TraceBIM»**. Each section of the tab is a panel holding a pulldown menu with its buttons.

The add-in is aimed at MEP technicians (plumbing, drainage, HVAC, electrical, lighting and fire protection). Its interface, dialogs and reports are in Spanish.

## 1.1 The ribbon tab

| Panel | Pulldown | Buttons | Source |
|---|---|---|---|
| Proyecto | — | Preparar proyecto (Prepare project) | `src/TraceBIM/Commands/Proyecto/PrepararProyectoCommand.cs` → `src/CadMepRevit/Revit/ProjectPreparer.cs` |
| Del CAD a Revit | CAD-REV | Tuberías · Conductos · Bandejas · Luminarias | `src/TraceBIM/Commands/CadRevCommands.cs` → `src/CadMepRevit` |
| Del CAD a Revit | ISO-REV | Tuberías · Conductos (also ventilation: vents and hood) · Climatización · Electricidad (from isometrics) | `src/TraceBIM/Commands/CadRevCommands.cs` → `src/CadMepRevit/Commands/IsometricCommand.cs`, `IsoElectricCommand.cs` |
| Anotación | Etiquetado | Networks and families, no overlaps | `Commands/Etiquetado` |
| Documentación | Exportar | Sheets, sets and views to PDF, DWG, DXF or DGN | `Commands/Exportar` |

## 1.2 CAD-REV: from a CAD drawing to a Revit model

CAD-REV (formerly «CAD MEP») reads a DWG or DXF drawing and models one building service per button. Each button reads the whole drawing but models **only its own scope**, so several buttons can be run on the same drawing without duplicating elements.

| Button | Models |
|---|---|
| **Tuberías** (Pipes) | Pipes and vertical risers, sanitary fixtures, inspection chambers, water equipment and pipe accessories. Creates elbows, tees and reducers. Reads slopes (`%`, `‰`, arrows, elevation marks). Four-way pipe junctions are reported for the technician to resolve. |
| **Conductos** (Ducts) | Ducts with elbows, tees, crosses and transitions. Grilles, diffusers, dampers and air equipment placed at the duct's elevation and orientation. |
| **Bandejas** (Cable trays) | Cable trays and electrical conduits, both with their fittings (elbows, tees, crosses and reductions). |
| **Luminarias** (Lighting) | Lighting fixtures (downlights, LED strips, emergency lights…), switches and presence detectors, including fixtures drawn with loose lines instead of blocks. |

Key behaviour:

- **Placement over the CAD.** If the same drawing is linked or imported in the project, everything is placed on top of it, even if the link was moved or rotated. If it is missing, the add-in links it.
- **Sizes from the drawing.** Dimensions, `Ø`/`DN` labels, leaders and an optional DWF of the same drawing are used to size runs.
- **Ceiling-following rule.** Suspended ducts, trays, conduits and horizontal pipes without a written elevation keep their top 100 mm below the slab above (including slabs in linked models), stepping up or down with two elbows where the slab changes.
- **No invented values.** When the drawing does not give a value (e.g. the height of a rectangular duct), a default is used and flagged as `SUPUESTO` (assumed) in the report.
- **Learning unknown items.** Unknown layers and blocks trigger a «¿Qué es esto?» dialog; the answers are remembered for future drawings.
- **One undo step and a report.** All edits go into one `TransactionGroup`; a report is shown and saved to `%LOCALAPPDATA%\CadMepRevit\ultimo_informe.txt`.

## 1.3 Other tools

| Tool | What it does |
|---|---|
| **Exportar** (export) | Sheets, sheet sets or views to PDF (one per sheet or combined), DWG, DXF or DGN, with the project number in front of the name. |
| **Etiquetado** (tagging) | Tags pipes, ducts, trays, conduits and families in the active view with the tag chosen per category (the same for all). No tag covers another tag, text, dimension or modelled element; if it does not fit next to its element, it gets a leader. |

## 1.4 Supported Revit versions

| Revit | .NET target | Notes |
|---|---|---|
| 2023, 2024 | .NET Framework 4.8 (`net48`) | Compatibility layer for missing .NET APIs and 32-bit `ElementId` |
| 2025, 2026 | .NET 8 (`net8.0-windows`) | 2026 loads the add-in in an isolated context |
| 2027 | .NET 10 (`net10.0-windows`) | Isolated context |

The tool logic is the same in all five versions. See [Architecture](05-architecture.md) for how this is achieved.
