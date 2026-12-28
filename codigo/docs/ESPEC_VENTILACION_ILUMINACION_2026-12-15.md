# CAD-REV Conductos y Luminarias: ventilación e iluminación (15-12-2026)

## Qué pasaba

En la prueba en Revit 2024 de una ventilación (planta baja y sótano) y una iluminación (planta baja):

- Los rótulos de conducto escritos por Revit, con el símbolo detrás del número («125 mmø»), no se leían.
- Los conductos de Ø80 a doble línea quedaban justo en el ancho mínimo de contorno (80 mm): sus bordes no se
  emparejaban y se emparejaban en cambio bordes de dos conductos vecinos, dando «conductos» de 1,3–2,4 m (los
  «tambores» que se veían en 3D). Quedaban además dos conductos anchos, de Ø414 y Ø430.
- Donde el plano dibuja el codo, la te o la transición como bloque, el hueco entre los conductos quedaba abierto.
- Las rejillas y difusores genéricos de la plantilla salían todos de 600 x 600.
- Las luminarias propias de TraceBIM fallaban con «Saving is not allowed in the current application mode» y quedaban
  como cajas.

## Hallazgo: Revit en modo de demostración

El Revit 2024 de la prueba funciona en **modo de demostración (visor)**: su diario dice «License mode: Demo». En ese
modo Revit no guarda ningún archivo, no exporta y no imprime. Por eso fallaba la familia de luminaria propia, que se
guardaba en un `.rfa` temporal antes de cargarla. Modelar, crear uniones e informes funciona igual.

## Cómo se hace

- **Rótulos «125 mmø».** `SizeAnnotations.TrailingDiameterRx` lee el diámetro con el símbolo detrás del número.
- **Conductos de Ø80.** Los conductos usan un ancho mínimo de contorno de 60 mm (`PlanDefaults.DuctMinWidthMm`), en
  vez de 80.
- **Conductos de Ø414 y Ø430.** `OutlineDetector.BestPairs` tomaba por eje dibujado el borde de un conducto de Ø125
  que caía a 6 mm del centro de una pareja vecina. Ahora una línea cuya extensión coincide con la de uno de sus
  «bordes» solo es eje si está centrada a menos de 1 mm (`AxisCentreMm`).
- **Huecos con pieza dibujada.** En conductos y bandejas, un hueco que tiene dentro un bloque de pieza de unión
  (`LayerPlanning.FittingSites`, `NetworkBuilder.Settings.FittingSites`) se cierra hasta 5 veces el ancho
  (`DrawnFittingGapWidthFactor`). En la planta baja de la prueba: codos 58 → 85, tes 10 → 24, huecos abiertos 43 → 26.
- **Rejillas genéricas a medida.** Cuando una rejilla o difusor se sustituye por el genérico de la plantilla
  (`BlockFamilies.IsGenericTerminal`), `MepBuilder.SizeTerminal` crea un tipo «CAD-REV <id> …» con la cara tomada del
  nombre del bloque («R5_300x150») o de su huella, y la conexión del conducto al que va. Usa los parámetros «Anchura/
  Altura de rejilla|difusor» y «Anchura/Altura/Diámetro de conducto», y sus nombres en inglés. Comparte `ApplySizes`
  con `SizeChamber` (arquetas).
- **Luminarias propias sin guardar.** `ModelFromCadCommand` llama a `OwnLuminaires.Pregenerate` antes del
  `TransactionGroup`: crea en memoria el documento de familia de cada bloque de luminaria sin familia en el proyecto y
  lo carga con `familyDoc.LoadFamily(projectDoc, options)`, que no necesita transacción abierta en el proyecto ni
  escribe ningún archivo. Después `Ensure` la encuentra ya cargada (el camino con `SaveAs` queda como último recurso).
  Estas cargas quedan fuera del único Ctrl+Z.
- **Líneas de circuito.** Los arcos entre luminarias e interruptores (capa de arquitectura o de anotación) son
  cableado de circuitos: anotación, no se modelan. Es a propósito.

## Comprobado

- Fuera de Revit: 782 comprobaciones superadas, 0 fallidas; compila para Revit 2023–2027.
- Comparación de 36 planos reales, antes / después: solo cambian los de ventilación (a mejor) y uno de tubos
  eléctricos (uniones donde hay pieza dibujada).
- Dentro de Revit: **sin probar**.
