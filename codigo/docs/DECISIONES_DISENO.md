# Decisiones de diseño (por qué el código es como es)

Documento pedido en el informe de diseño del 04-12-2026 (propuesta M5) y escrito el 10-12-2026. Recoge las desviaciones
**conscientes** de los principios habituales, para que no se confundan con descuidos. Si una decisión deja de valer, se
cambia aquí antes que en el código.

## 1. El núcleo es estático y no tiene interfaces propias

- **Qué:** `CadMepRevit.Core` son sobre todo clases estáticas con funciones puras (leer, clasificar, planificar), sin
  interfaces ni inyección de dependencias.
- **Por qué:**
  - lo que importa probar es la lógica (geometría, tamaños, pendientes, uniones) y se prueba entera fuera de Revit, con
    planos sintéticos y comparación de planes;
  - las fronteras con Revit ya están separadas por ensamblado (`Core` no referencia Revit).
- **Cuándo cambiarlo:** si una prueba necesitara sustituir el disco, la biblioteca de familias o el informe, añadir una
  interfaz solo en esa frontera (`ICadReader`, `IFamilyLocator`, `IReportSink`), no en todas las clases.

## 2. `MepBuilder` es una clase parcial de unas 2.700 líneas

- **Qué:** la construcción en Revit está repartida en `MepBuilder.cs`, `.Fittings`, `.Accessories`, `.Ceiling`, `.Drops`
  e `.IsoParts`.
- **Por qué:**
  - todas las partes comparten el mismo estado de una construcción (plan, curvas creadas, informe, transacciones);
  - partirla en clases distintas obligaría a pasar ese estado de un lado a otro;
  - los archivos parciales separan los temas sin cambiar el comportamiento.
- **Regla:** no se reescribe porque sea grande. Al tocar una parte por una mejora real, se puede sacar esa parte a un
  colaborador, comparando planes antes y después.

## 3. Herencia de un solo gancho en los comandos

- **Qué:** las clases de la cinta son subclases mínimas:
  - `CadRev*Command` de `ModelFromCadCommand`, que cambia `Scope`;
  - `IsoRev*Command` de `IsometricCommand`, que cambia `Kind` o `Mode`;
  - `FloorMappingCommand` de `IsometricCommand`, para reutilizar `ModelViews`.
- **Por qué:** en Revit 2026 y 2027 cada complemento se carga en un contexto aislado y Revit crea el comando por su
  clase. Las subclases viven en `TraceBIM.dll` para que todos los botones estén en el mismo ensamblado.
- **Límite:** una subclase solo cambia un gancho. Si necesita más, se compone en lugar de heredar.

## 4. Un solo camino para construir el plan

- **Qué:** todos los botones construyen el `BuildPlan` con `AutoPlanner`.
- **Historia:** el asistente antiguo (`ImportCadCommand` + `ImportForm` + `PreviewForm`, fuera de la cinta) lo construía
  por su cuenta. Nadie lo usaba y se retiró el 10-12-2026 (queda en el historial de Git). Lo que compartía con los
  botones pasó a `Revit/PlanChoices.cs` (propuestas por defecto) y `Revit/ReportFiles.cs` (archivos del informe).

## 5. Estado estático de sesión

- **Qué:** `_floorMemory` y `_heightMemory` (`ModelFromCadCommand`) y `UserRules.Current` duran mientras Revit está
  abierto.
- **Por qué:** recuerdan lo que el técnico ya contestó (planta elegida, altura, reglas de capas) para no volver a
  preguntarlo en cada botón.
- **Consecuencia:** el resultado puede depender de lo que se contestó antes en la misma sesión. El informe dice siempre
  lo que se usó.

## 6. Capturas de excepción vacías

- **Regla:** un `catch` vacío solo se admite si es limpieza o «lo mejor posible» (borrar temporales, refrescar la vista,
  una carpeta que ya existe, una configuración ilegible), y lleva en la misma línea un comentario que dice por qué. Un
  error real se muestra con `Messages.Error`, se pone en el informe y el comando devuelve `Result.Failed`, nunca
  `Cancelled`.
- **Estado al 10-12-2026:** ninguna captura vacía sin comentario.

## 7. Código que se conserva sin usar

- **Regla:** no se conserva. Lo que se quita queda en el historial de Git.
- **Quitado el 14-12-2026:** Etiquetado y Exportar PDF/CAD, que venían de un proyecto RevitAutomation anterior de otro
  autor. Las versiones nuevas se escriben desde cero a partir de una especificación, sin abrir ni copiar aquel código.
- **Quitado el 10-12-2026:**
  - herramientas: Equipos y PCI, Salas técnicas, Fontanería, Sectorización y Planos;
  - código muerto: la regla antigua «bajo_forjado» (`UnderSlabPlacer`), los campos del informe que solo usaba esa regla,
    `ModelEquipmentCommand` y un gancho de depuración de `FloorMapping`.
- **Excepción:** `ModelFromCadCommand.BuildWithoutUi` se mantiene como entrada sin ventanas del motor, aunque ya no tiene
  llamador. Es pequeño y es la forma de construir desde otras herramientas.

## 8. Comprobación antes de dar algo por bueno

- Copia de seguridad verificada con `robocopy`.
- Pruebas fuera de Revit (`tests/CadMepRevit.Tests`).
- Compilación de los cinco años sin avisos.
- `Compare-Plans.ps1` con planos reales cuando se toca el motor de CAD-REV.
- Lista de comprobación en Revit por botón (`LISTA_COMPROBACION_REVIT.md`) antes de entregar un instalador.
