# ISO-REV · Ventilación y Climatización (09-12-2026)

## Decisiones del usuario

- Dos botones nuevos en el desplegable ISO-REV: **Ventilación** y **Climatización** (además de Tuberías, Conductos y Electricidad).
- Actualización del mismo día: el usuario pidió **unir Ventilación con Conductos** («son lo mismo con distintos nombres»). Ya no hay botón Ventilación: **ISO-REV › Conductos** lee los conductos de una línea y siempre añade bocas, rejillas y campana (`IsoBoxReader.AddSymbols`); si no hay ninguna dibujada, no cambia nada. Si el isométrico de conductos está dibujado en volumen, Conductos lo lee como Climatización (`IsoBoxReader.ReadDucts`); el lector de cajas solo usa capas de conductos, rejillas y bocas, equipos y agua. Comprobado con los isométricos reales: ventilación (3 viviendas, 29 tramos, 6 bocas, 3 campanas), climatización (27 conductos, 16 rejillas y termostatos, 9 equipos, 6 tubos de agua) y nada en saneamiento, fontanería y electricidad.
- Climatización: conductos rectangulares con su medida, rejillas a su altura, fancoil y plénum (familia si existe; si no, caja genérica), agua (ida y retorno) y termostato.
- Montantes de ventilación: solo el tramo de la planta (como las bajantes; al repetir en todas las plantas quedan continuos).
- Familias: igual que las válvulas: proyecto → caché de este PC (`%APPDATA%\CadMepRevit\familias_autodesk`) → biblioteca instalada → caja genérica.

## Ventilación, dentro de Conductos (`IsoRevDuctsCommand`, `IsoMode.Conductos`)

- Conductos de una línea: `IsometricReader` como Conductos.
  - `IsometricReader.KindOf`: una capa «…CAMPANA/HOOD» sin otra instalación es el conducto de la campana. No se cambia `MepKinds` para CAD-REV.
  - La capa principal es siempre una que el motor reconoce.
- Montantes «CONDUCTO VERTICAL Ø200»: `StackName` los reconoce y su Ø se lee del rótulo.
- `IsoBoxReader.AddSymbols` añade a la vista las bocas y la campana:
  - Bocas (caras en capas BOCA/REJILLA/DIFUSOR): en el extremo de su conducto (el aparato «h=» que ya leía `IsometricReader`), mirando hacia abajo.
  - Campana (caja en su capa): por su plomada o por la «h» de su rótulo, que es la de su salida (arriba).

## Climatización (`IsoRevClimateCommand`, `IsoMode.Climatizacion`, `Core/IsoBoxReader.cs`)

1. **Caras**: paralelogramos con lados en dos ejes del isométrico.
2. **Cajas**: tres o cuatro aristas iguales y paralelas en las esquinas de un rectángulo, o una cara con sus aristas de extrusión.
   - Con solo dos aristas, la tapa del otro lado tiene que estar dibujada.
   - No valen las aristas que son lados de las tapas de dos conductos vecinos, salvo que la caja tenga su propia tapa.
3. **Alturas**:
   - Una plomada es una discontinua vertical hasta una cruz en el suelo; su longitud es la altura de lo más bajo del elemento del que cuelga.
   - El resto se sitúa por votos: esquinas de una pieza sobre las aristas o las caras de otra (mismo punto 3D).
   - Se descartan las soluciones que meten una pieza dentro de otra.
   - Se aplica una unión por vuelta, la más votada.
   - Las líneas sueltas entre piezas (transiciones) se suponen horizontales.
   - Sin nada de lo anterior, la «h» del rótulo; si tampoco hay rótulo, SUPUESTO.
4. **Conductos**: cada caja da un eje con su ancho y alto. Una caja corta (menos larga que ancha) a menos de 150 mm de una rejilla es su plénum: caja «PLÉNUM DE REJILLA» con lo dibujado, no conducto (unirla como conducto obligaba a mover uno de los dos hasta 22 cm).
   - Vale el rótulo «AxB» cercano que coincide con lo dibujado.
   - Un rótulo distinto solo manda si está a ≤ 120 mm del conducto (los de conductos paralelos quedan cerca de los dos).
5. **Uniones** (`JoinDucts`): se recorre desde el conducto mayor.
   - En línea: transición en medio del hueco. El conducto se alinea con el anterior, así que las transiciones excéntricas quedan concéntricas.
   - En esquina: codo en el cruce de los ejes.
   - En T: el principal se parte ahí.
6. **Rejillas**: caras en capa REJILLA o con rótulo «REJILLA…».
   - Miran al contrario de su conducto.
   - El rótulo da su tipo (impulsión o retorno) y su medida.
7. **Equipos**:
   - Por su propio rótulo (primera línea): fancoil, plénum o campana.
   - Termostato: cara pequeña en la capa de equipos o con rótulo «TERMOSTATO».
8. **Agua**: líneas en capas AGUA/IDA/RETORNO de agua.
   - Si no tocan nada, van a la altura de su pareja.
   - Ø20 SUPUESTO si no lo pone.
   - Se modelan aparte (`IsoView.WaterView`) con su sistema.

En Revit (`Revit/IsoHvacPlacer.cs`):

- Rejillas y bocas: familia de terminal de aire (`IsoPartKind` RejillaImpulsion, RejillaRetorno, BocaExtraccion), girada hacia la estancia con `MepBuilder.OrientAndConnectTerminal`.
  - Se conectan al extremo libre de conducto que haya a menos de 600 mm.
  - Sin familia, caja genérica.
- Fancoil y campana: familia (`IsoPartKind.Fancoil`, `Campana`) apoyada en su base; si no hay familia, caja genérica con las medidas del dibujo. El plénum va siempre como caja.
- Termostato: `ElectricFamilies` y `ElectricPlacer`, en la cara del muro a su altura; sin familia de termostato, caja genérica.
- Preparar proyecto (`IsoPartFamilies.EnsureLoaded`) carga también estas familias si están en la caché o en la biblioteca.

## Comprobaciones (09-12-2026)

- Isométricos reales de 3 viviendas tipo, fuera de Revit:
  - Ventilación: 7–13 tramos, montantes Ø160 y Ø200, 2 bocas y la campana por vivienda.
  - Climatización: 7–11 conductos, 6 rejillas, fancoil, plénum, termostato e ida y retorno de agua por vivienda, con alturas por plomadas.
  - Las cajas leídas, proyectadas otra vez sobre el dibujo, coinciden con él.
  - Queda un tramo corto de retorno junto a una rejilla con la medida de un rótulo cercano: el informe lo dice.
- `IsoHvacTests`: dos dibujos sintéticos («isometrico_climatizacion.dxf», «isometrico_ventilacion.dxf»). Pasan 656 pruebas; los 5 fallos del buscador de plantillas ya estaban antes en este PC.
- Compila en 2023–2027 con 0 errores. Comparación de planes con los planos de ventilación y climatización: firmas idénticas antes y después.
- **Sin probar dentro de Revit**: familias, orientación y conexión de rejillas, agua del fancoil y termostato.
