# 1. Visión general

[← Índice](../../README.es.md) · [English](../en/01-overview.md)

TraceBIM es un complemento de Autodesk Revit 2023–2027 escrito en C#. Al arrancar Revit crea una sola pestaña en la cinta, **«TraceBIM»**. Cada sección de la pestaña es un panel con un desplegable que contiene sus botones.

Está pensado para técnicos de instalaciones (fontanería, saneamiento, climatización, electricidad, iluminación y protección contra incendios). La interfaz, las ventanas y los informes están en español.

## 1.1 La pestaña de la cinta

| Panel | Desplegable | Botones | Código |
|---|---|---|---|
| Proyecto | — | Preparar proyecto | `src/TraceBIM/Commands/Proyecto/PrepararProyectoCommand.cs` → `src/CadMepRevit/Revit/ProjectPreparer.cs` |
| Del CAD a Revit | CAD-REV | Tuberías · Conductos · Bandejas · Luminarias | `src/TraceBIM/Commands/CadRevCommands.cs` → `src/CadMepRevit` |
| Del CAD a Revit | ISO-REV | Tuberías · Conductos (también ventilación: bocas y campana) · Climatización · Electricidad (desde isométricos) | `src/TraceBIM/Commands/CadRevCommands.cs` → `src/CadMepRevit/Commands/IsometricCommand.cs`, `IsoElectricCommand.cs` |
| Anotación | Etiquetado | Redes y familias, sin solapes | `Commands/Etiquetado` |
| Documentación | Exportar | Láminas, conjuntos y vistas a PDF, DWG, DXF o DGN | `Commands/Exportar` |

## 1.2 CAD-REV: del plano CAD al modelo de Revit

CAD-REV (antes «CAD MEP») lee un plano DWG o DXF y modela una instalación por botón. Cada botón lee el plano entero pero modela **solo lo suyo**, así que se pueden pulsar varios con el mismo plano sin duplicar elementos.

| Botón | Qué modela |
|---|---|
| **Tuberías** | Tuberías y bajantes, aparatos sanitarios, arquetas, equipos de agua y accesorios de tubería. Crea codos, tes y reducciones. Lee las pendientes (`%`, `‰`, flechas, cotas). Los encuentros de cuatro tubos se señalan para que los resuelva el técnico. |
| **Conductos** | Conductos con codos, tes, cruces y transiciones. Rejillas, difusores, compuertas y equipos de aire a la cota y con el giro de su conducto. |
| **Bandejas** | Bandejas de cables y tubos eléctricos, los dos con sus uniones (codos, tes, cruces y reducciones). |
| **Luminarias** | Luminarias (downlights, tiras LED, emergencias…), interruptores y detectores de presencia, también las dibujadas con líneas sueltas en vez de bloques. |

Comportamiento principal:

- **Encima del CAD.** Si el mismo plano está vinculado o importado en el proyecto, todo se coloca encima, aunque el vínculo esté movido o girado. Si falta, el complemento lo vincula.
- **Medidas del plano.** Las cotas, los rótulos `Ø`/`DN`, las directrices y un DWF opcional del mismo plano dan el tamaño de los tramos.
- **Regla «sigue el techo».** Los conductos, bandejas, tubos eléctricos y tuberías horizontales sin cota escrita dejan su parte superior 100 mm por debajo del forjado de encima (también en modelos vinculados) y suben o bajan con dos codos donde cambia el forjado.
- **No se inventan valores.** Si el plano no da un dato (p. ej. el alto de un conducto rectangular), se usa un valor por defecto marcado como `SUPUESTO` en el informe.
- **Aprende lo desconocido.** Las capas y bloques que no reconoce abren la ventana «¿Qué es esto?»; las respuestas se recuerdan para los planos siguientes.
- **Un solo Ctrl+Z y un informe.** Todo va en un `TransactionGroup`; el informe se muestra y se guarda en `%LOCALAPPDATA%\CadMepRevit\ultimo_informe.txt`.

## 1.3 Las demás herramientas

| Herramienta | Qué hace |
|---|---|
| **Exportar** | Láminas, conjuntos de láminas o vistas a PDF (uno por lámina o combinado), DWG, DXF o DGN, con el número de proyecto delante del nombre. |
| **Etiquetado** | Etiqueta en la vista activa tuberías, conductos, bandejas, tubos y familias con la etiqueta elegida por categoría (la misma para todos). Ninguna etiqueta pisa otra, textos, cotas ni lo modelado; si no cabe junto a su elemento, con directriz. |

## 1.4 Versiones de Revit

| Revit | Plataforma .NET | Notas |
|---|---|---|
| 2023, 2024 | .NET Framework 4.8 (`net48`) | Capa de compatibilidad para las API de .NET que faltan y el `ElementId` de 32 bits |
| 2025, 2026 | .NET 8 (`net8.0-windows`) | 2026 carga el complemento en un contexto aislado |
| 2027 | .NET 10 (`net10.0-windows`) | Contexto aislado |

La lógica de las herramientas es la misma en las cinco versiones. Cómo se consigue: [Arquitectura](05-arquitectura.md).
