# ISO-REV · uniones de saneamiento (09-12-2026)

## Problema

Con los isométricos reales de saneamiento de tres viviendas tipo, el usuario vio en Revit:

1. **Tubos larguísimos en diagonal** después de mover o girar la vivienda. El lector y el constructor de la red dan las
   longitudes del dibujo (comprobado fuera de Revit: ningún tramo más largo que el dibujado). Es el comportamiento de
   Revit: al mover o girar parte de una red, estira los tubos unidos a lo que no se mueve.
2. **Tes no creadas** («the angle between them is too small or too large»): ramales que llegan a 45° al colector. Revit
   no hace esa te con una te normal (la «M_Sanitario con te» de la plantilla Sistemas). La plantilla Sistemas solo trae
   una Y **doble** («M_Conexión en Y 45 grad doble - PVC - Serie 40 - DWV», una cruz), no una Y simple.
3. **Red sin unir a la bajante** en dos de las tres viviendas: dos colectores llegan al mismo punto de la bajante, y con
   la bajante (que sigue arriba y abajo) son cuatro tubos en un nudo, que Revit no une.
4. **Bote sifónico sin unir**: lavabo, bañera, salida y la tapa al suelo en un mismo punto (cuatro tubos).
5. Un **codo no creado** porque el tramo entre dos piezas (148 mm de Ø110) es más corto que ellas.

## Decisiones del usuario (09-12-2026)

- Tubos estirados: los movió o giró él.
- Ramales a 45°: **pieza en Y**; si no hay familia, el ramal gira a 90° justo antes del colector.
- Dos colectores en un punto de la bajante: **el de menor Ø baja un poco** con su red y entra con su propia te.
- Bote sifónico: **la familia si existe; si no, una caja genérica**, y los tubos acaban en ella.

## Solución

### Core (`Core/IsoJoins.cs`, probado fuera de Revit)

Se llama al final de cada isométrico por gravedad (`IsometricReader.BuildView` → `IsoJoins.Apply`):

- `Traps`: un nudo con cuatro o más tubos, uno de ellos vertical hacia arriba con su extremo libre sin aparato (la tapa),
  es un bote sifónico si el isométrico rotula «BOTE» o si la tapa llega al suelo. Se quita la tapa, se añade
  `IsoTrap` (Ø110 SUPUESTO, desde 60 mm bajo los tubos hasta la tapa) y cada tubo acaba en su pared, siguiendo su eje.
- `LowerExtraArrivals`: si dos o más colectores llegan a la misma bajante en el mismo punto, entra a su cota el de
  mayor Ø (a igualdad, la red más larga); cada uno de los demás baja `ArrivalStepMm` (2 × Ø de la bajante, al menos
  150 mm; 220 mm con Ø110) por cada uno, con toda su red: los tramos horizontales enteros y el pie de las bajadas (el
  extremo de arriba de una bajada suelta, el aparato, no se mueve). La bajante empieza 300 mm bajo la llegada más baja.
  Si dos llegadas están unidas entre sí antes de la bajante (un anillo), no se toca y se avisa.

`SquareObliqueBranches` se aplica en Revit solo si no hay familia de injerto en Y:

- Te con tres tramos horizontales, dos en línea (el colector) y el tercero a más de 10° de la perpendicular.
- El ramal gira a 90° a `StubMm` del colector (2 × el Ø mayor, al menos 150 mm): un codo en el ramal y la te en el
  colector, desplazada aguas arriba `StubMm · cot θ` (el colector no se mueve, solo cambia dónde se parte; si sus dos
  lados tienen distinto Ø, la reducción se desplaza lo mismo).
- Si lo que quedaría en diagonal es menor que `max(100, 2 × Ø del ramal)` (no caben dos codos), el ramal sale a 90°
  directamente desde su otro extremo (el pie de la bajada del aparato).
- En saneamiento el tramo nuevo tiene que caer hacia el colector; si no, el ramal queda sin unir y se avisa.

### Revit

- `IsoPartFamilies`: piezas nuevas `InjertoY` (uniones de tubería: «wye», «injerto», «conexión en Y», «_Y »…, nunca
  «doble/double/cruz») y `BoteSifonico` (accesorio o aparato sanitario). Como las demás: proyecto, caché de este PC
  (`Harvest`), biblioteca; Preparar proyecto las carga (sin pedir el bote, que tiene sustituto genérico).
- `IsometricCommand`: busca el injerto en Y antes de modelar (saneamiento). Con él, `BuildPlan.WyeSymbolId` y
  `MepBuilder.BuildFittings` lo ponen como primera regla de tes del tipo de tubería solo para las tes con el ramal en
  ángulo (`ObliqueBranch`), dentro de la subtransacción, y lo quitan después. Sin él, `BuildFromIsometric` aplica
  `SquareObliqueBranches` antes de construir.
- `IsoPartsPlacer`: bote sifónico como familia (con la tapa a su cota) o cilindro genérico (DirectShape).
- `IsoRotateMode.ConnectedClosure`: Ctrl + rueda gira la red entera (todo lo unido a la selección de entre lo creado por
  ISO-REV), aunque solo esté seleccionada una parte. Lo creado se selecciona con todo lo nuevo unido a ello. El mensaje
  final avisa de mover o girar siempre la red entera.
- Cada informe de ISO-REV se guarda también fechado en `%LOCALAPPDATA%\CadMepRevit\informes\isometrico_*.txt`.

## Comprobaciones

- Fuera de Revit, con los tres isométricos reales de saneamiento (lector + arreglos + `NetworkBuilder`, como en Revit):
  ningún nudo de 4 tubos; todas las tes a 90° (las de la bajante, a 89°); 2 o 3 ramales girados por vivienda; un bote
  por vivienda; en dos viviendas, la red de cocina baja 220 mm. Quedan dos tramos cortos que ya estaban en el dibujo
  (148 mm de Ø110 entre dos codos; 77 mm de Ø110 entre un codo y la te de la bajante): el informe los lista.
- Fontanería (tres viviendas): sin cambios (no es por gravedad; sus tes ya eran a 90°).
- `IsoJoinsTests` (16 comprobaciones); 662 en total, 0 fallos.
- Compila en 2023, 2024, 2025, 2026 y 2027 sin errores ni avisos.
- No se ha ejecutado `Compare-Plans.ps1`: los cambios no tocan el motor de CAD-REV (lector de planos, `AutoPlanner`,
  `NetworkBuilder`); la regla de la Y solo actúa con `WyeSymbolId`, que solo pone ISO-REV.
- **Sin probar dentro de Revit**: la Y con regla provisional, el giro a 90°, el bote como familia o cilindro, la
  bajada de la segunda llegada y el giro de la red entera.

## Tramos cortos entre dos uniones (10-12-2026)

En un informe real de Revit 2024, un tramo Ø110 de 148 mm entre un codo de 90° y otro de 45° se quedó en 37 mm y el
segundo codo no se creó: las dos piezas necesitan unos 196 mm. Decisión del usuario: alargarlo lo justo.

- Se aplica con `IsoJoins.LengthenShortLinks` en `BuildFromIsometric` (solo tuberías), después de girar los ramales a 45°.
- Cada pieza ocupa, desde su centro hasta su boca (`TakeoffMm`): 1 diámetro un codo de 60° o más; 0,6 uno menor;
  0,8 una te o cruz. El tramo necesita la suma de sus dos piezas más 20 mm.
- Si el tramo es más corto, se alarga moviendo en bloque el lado libre más corto: todo lo que cuelga de él hasta los
  aparatos. No cambia ningún ángulo, diámetro ni pendiente.
- No se mueve un lado que vuelva al resto, que contenga la bajante o que tenga una válvula. Tampoco si haría falta
  mover más de 100 mm: entonces el tramo se deja y el informe lo avisa.
- Con los isométricos reales solo hay dos casos: el Ø110 del informe (+48 mm) y un Ø20 de fontanería (+7 mm).
- Las tres tes del mismo informe (ramales a 47°) ya se resolvían con `SquareObliqueBranches`, añadido después de ese
  informe. Se comprobó fuera de Revit: las tres quedan a 90°.
