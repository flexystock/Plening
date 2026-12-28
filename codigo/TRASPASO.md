# TraceBIM · documento de traspaso

Para quien siga con el proyecto. Escrito el 15-12-2026; sustituye a `docs/historico/TRASPASO_PROYECTO.txt`
(versión del 12-11, que describe el primer «CAD MEP»).

## 1. Qué es

Complemento de Revit 2023, 2024, 2025, 2026 y 2027 con una sola pestaña, **TraceBIM** (se llamó «RevitAutomation»
hasta el 14-12-2026). Convierte planos CAD de instalaciones en modelos de Revit y ayuda a documentarlos.

| Panel | Botón | Qué hace |
|---|---|---|
| Proyecto | Preparar proyecto | Copia de la plantilla «Sistemas» de Revit lo que le falta al proyecto, sin cambiar nada |
| Del CAD a Revit | CAD-REV › Tuberías, Conductos, Bandejas, Luminarias | Del plano en planta (DWG/DXF) al modelo, con uniones, pendientes y familias |
| Del CAD a Revit | ISO-REV › Tuberías, Conductos, Climatización, Electricidad, Mapeado | Del isométrico al modelo; Mapeado reparte las viviendas tipo por una planta |
| Anotación | Etiquetado | Etiqueta la vista sin pisar nada, con directriz si la etiqueta se aleja |
| Documentación | Exportar | Láminas, conjuntos y vistas a PDF (por lámina o combinado), DWG, DXF y DGN |

Autores: Víctor Hipp Murcia (principal) y Santiago Pablo Fragio Moreno. Licencia PolyForm Noncommercial 1.0.0; uso
comercial con licencia de los cotitulares (ver `LICENSE`).

## 2. Estado real (pruebas dentro de Revit)

Primera prueba con planos reales en Revit 2024 el 14-12-2026:

| Botón | Resultado | Notas |
|---|---|---|
| Preparar proyecto | Bien | Proyecto vacío y proyecto empezado |
| CAD-REV Tuberías (agua) | Bien | Agua fría/caliente separadas, bajadas a aparatos |
| CAD-REV Tuberías (saneamiento) | Mal → corregido, sin volver a probar | Injertos a 45° girados a 90°; pieza genérica si la del tipo no admite el ángulo |
| CAD-REV Tuberías (varias plantas) | Mal → corregido, sin volver a probar | Símbolos en «V» en la capa de la tubería |
| CAD-REV Conductos | Bien | |
| CAD-REV Bandejas | Bien | Con el dibujo de ejemplo (no había plano real) |
| CAD-REV Luminarias | Mal → corregido, sin volver a probar | Familia propia creada desde la plantilla de Revit en vez de cajas |
| CAD-REV zona | Bien | |
| ISO-REV (todos salvo Electricidad) | Bien | |
| ISO-REV Electricidad | Mal | Mecanismos mal girados: sin diagnosticar |
| Etiquetado | Bien | |
| Exportar | Bien | Incluido Windows al 150 % |

Sin probar dentro de Revit: Revit 2023, 2025, 2026 y 2027 con planos reales; Mapeado con todas las instalaciones; un
modelo con subproyectos (workshared). Detalle de las correcciones: `docs/ESPEC_CADREV_CORRECCIONES_2026-12-14.md`.

## 3. Pendientes y riesgos

1. Repetir en Revit las pruebas corregidas el 14-12 (saneamiento, varias plantas, luminarias).
2. ISO-REV Electricidad: mecanismos mal girados; y un isométrico de electricidad del que se leen 0 puntos.
3. Mapeado: válvulas colocadas sin conectar; rejillas de climatización que Revit no conecta a 150–180 mm.
4. Cruces de tuberías a la misma altura en planta: se dejan sin unir (una puede atravesar un codo de la otra).
5. Familias: la biblioteca que instala Revit casi no trae familias MEP. TraceBIM usa lo que trae la plantilla
   «Sistemas» y crea las luminarias que faltan. No debe depender de bibliotecas de ninguna oficina.
6. Código grande que conviene partir con calma: `ModelFromCadCommand.Execute` (~580 líneas), `IsometricReader.cs`
   y `MepBuilder.cs` (~1300 cada uno). Hay código sin uso: `BuildWithoutUi`, `Headless.cs`, `HelpCommand`.

## 4. Cómo trabajar

- **Preparar un PC:** `PREPARAR_PC.cmd` (instala los SDK de .NET 10 y 8, .NET Framework 4.8 y Git).
- **Compilar:** órdenes en `CLAUDE.md` (apartado Build), un año de Revit por orden.
- **Probar fuera de Revit:** `dotnet run --project tests/CadMepRevit.Tests -c Release -- <carpeta temporal>`
  (785 comprobaciones, 16-12-2026). Antes de aceptar un cambio del motor, comparar antes/después con
  `tests/CadMepRevit.PlanComparison/Compare-Plans.ps1` sobre planos reales copiados a una carpeta temporal.
- **Analizar un plano sin Revit:** `tests/CadMepRevit.PlanComparison/Analizar-Codos.ps1 -Plano <dwg>` (codos, tes con el
  ángulo del ramal, huecos, encuentros rechazados; `-Boton Conductos|Bandejas|Luminarias`).
- **Instalador:** `CREAR_INSTALADOR.cmd` pasa las pruebas, compila los cinco años y genera `Instalar_TraceBIM.exe`
  en la raíz. Se instala con doble clic, para el usuario, sin administrador; quita versiones anteriores.
- **Informes:** cada botón escribe `%LOCALAPPDATA%\CadMepRevit\ultimo_informe*.txt` y una copia fechada en
  `informes`. Ahí está todo lo que hizo y por qué falló lo que falló.

## 5. Dónde está cada cosa

- `src/CadMepRevit.Core`: el motor, sin Revit (lectura del CAD, red de tramos, uniones, pendientes, isométricos,
  mapeado, etiquetado). Todo se puede probar fuera de Revit.
- `src/CadMepRevit`: lo que habla con Revit (crear tramos, uniones, familias, informes).
- `src/TraceBIM`: la pestaña y los botones (Preparar proyecto, Etiquetado, Exportar y los de CAD-REV/ISO-REV).
- `codigo/docs/ESPEC_*.md`: una especificación por cada cambio importante, con fecha. `DECISIONES_DISENO.md` resume
  las decisiones. `LISTA_COMPROBACION_REVIT.md` es la lista para probar en Revit.
- `docs/es` y `docs/en`: documentación de usuario y de desarrollo, en los dos idiomas.
- `codigo/docs/historico/`: documentos que ya no rigen (traspaso del 12-11, notas de la versión combinada, dudas y
  una inspección antigua).

## 6. Lo que nunca se sube

Planos, modelos e informes de clientes; nombres de proyectos, clientes o personas de esos proyectos; carpetas
`Pruebas/` y `FIRMAS_*.json`; familias de Autodesk (`familias_uniones/*.rfa`); el instalador (`Instalar_TraceBIM.exe`, que
nunca lleva archivos de Autodesk). Las herramientas copiadas de otro proyecto se quitaron el 14-12-2026: no se vuelve a traer ese código.
