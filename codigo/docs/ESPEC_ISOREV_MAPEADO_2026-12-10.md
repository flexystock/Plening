# ISO-REV › Mapeado (10-12-2026)

Botón nuevo en el desplegable ISO-REV. Reparte las viviendas tipo (sus isométricos) por el **mapeado de una planta
entera**: busca dónde va cada tipo, girado o en espejo, y modela en 3D cada vivienda encontrada.

## Decisiones del usuario (10-12-2026)

- Resultado: modelo 3D en cada vivienda (no solo marcar el tipo).
- Una instalación cada vez (tuberías, conductos de una línea o climatización); se elige el mapeado de esa instalación y
  los isométricos tipo.
- El tipo de cada vivienda se decide por la **forma de la red**. Si ningún tipo coincide al menos al 80 %, la vivienda no
  se modela y se avisa.
- Debe funcionar con cualquier mapeado y cualquier tipo de viviendas (nada ajustado a un proyecto).

## Cómo encuentra las viviendas (`Core/FloorMapping.cs`)

1. **Mapeado**: líneas y círculos de las capas de la instalación (`MepKinds.Suggest`) y muros (capas con WALL, MURO,
   TABIQUE, PARED, FACHADA o CERRAMIENTO), en mm, tras corregir unidades absurdas.
2. **Red tipo**: tramos no verticales del isométrico en planta (sin el agua del fancoil); verticales (bajantes,
   montantes, bajadas, bocas).
3. **Giros**: dirección dominante del mapeado menos la de la red tipo, en sus 4 orientaciones, sin y con espejo.
4. **Candidatos**: votos de desplazamiento entre extremos de tramos y extremos de líneas, y entre verticales y círculos
   (valen el doble).
5. **Puntuación**: cada tramo de la red tipo pesa lo mismo, sea largo o corto: los ramales cortos, que distinguen una
   vivienda, cuentan tanto como un colector largo, que encaja a lo largo de cualquier tubería del pasillo. Se miden puntos
   cada 100 mm con una transformada de distancia:
   - tramo estrecho: una línea del mapeado a menos de 150 mm;
   - conducto ancho (medio ancho de 150 mm o más): su eje dibujado (mapeado a una línea), o sus **dos caras** dibujadas
     donde van (a menos de 120 mm), si el mapeado lo dibuja a doble línea.
6. **Comprobación inversa**: de lo dibujado en el mapeado junto a la vivienda (a menos de 300 mm de su red), al menos la
   mitad debe estar sobre la red tipo. Así, una red tipo que no es la de esa vivienda no pasa, aunque sus tramos caigan
   cerca de alguna línea (tramos, rejillas o equipos que no explica). Los muros deben quedar a menos de 4 m: más lejos
   están los detalles y leyendas de al lado de la planta.
   Las bajantes en círculos ya no se exigen, solo proponen posiciones: en fontanería los círculos son símbolos de piezas
   y descartaban viviendas bien encajadas.
7. **Ajuste fino**: mínimos cuadrados punto-recta sobre las líneas a menos de 100 mm. Los tramos estrechos se ajustan
   por su eje; los conductos anchos, por sus dos caras.
8. **Reparto**: de mejor a peor; una vivienda que pisa a otra ya colocada (más del 15 % de su red) se descarta.
9. **Zonas sin tipo** (`Uncovered`): red del mapeado a más de 600 mm de toda vivienda colocada, agrupada por metros; las
   de 2 m o más, dentro del edificio, van al informe.

## Modelado (`Commands/FloorMappingCommand.cs`)

- La vivienda en espejo se modela con `IsoView.Mirrored` (y → −y: mismas alturas, diámetros, aparatos y bocas).
- Colocación: mapeado vinculado (`CadPlacement.Find`) ∘ desplazamiento ∘ giro. Si el mapeado no está vinculado, en las
  coordenadas del DWG (se avisa).
- Mismo motor que ISO-REV (`IsometricCommand.ModelViews`, compartido): un solo `TransactionGroup`, informe en
  `%LOCALAPPDATA%\CadMepRevit`, todo lo creado seleccionado.
- Antes de modelar se muestra el reparto (viviendas por tipo, en espejo, tipos que no encajan) y se confirma.

## Comprobado (fuera de Revit)

- Prueba sintética `FloorMappingTests`: una vivienda tipo repetida tal cual, girada 180°, en espejo y girada 90°, y otra
  red distinta. Encuentra las cuatro en su sitio exacto y la quinta queda como zona sin tipo.
- Mapeados reales del usuario (no se guardan en el repositorio), revisados dibujando cada vivienda sobre el mapeado.
  Unos 1–3 s por planta.

  | Instalación | Viviendas encontradas |
  |---|---|
  | Ventilación | 12 (11 de la 2A y 1 de la 1A) |
  | Fontanería | 11 de la 2A, encima de las tuberías dibujadas y en espejo donde toca |
  | Saneamiento | 6 de la 1A: colector por el pasillo y ramal hasta su bajante |
  | Climatización | 5 de la 1A, en las viviendas de los extremos |

  Las viviendas del centro en climatización y las de los extremos en fontanería no encajan con ningún tipo y se avisan.

## Pendiente

- Probar dentro de Revit (colocación sobre el mapeado vinculado, espejo de bocas, rejillas y equipos).
- Viviendas que no encajan: comprobar con el usuario si en el mapeado están dibujadas igual que en sus isométricos.

## Electricidad y varias carpetas (10-12-2026, a petición del usuario)

- Cuarta opción, **Electricidad**. Sus isométricos son puntos (tomas, mecanismos, luminarias, cuadro), no redes.
- `FloorMapping.ElectricSymbols` busca en el mapeado los grupos pequeños (hasta 800 mm) de líneas unidas en capas de
  electricidad (E-…, ELEC, LITE, ILUM, DATA, TOMA, MECAN…) y los círculos de esas capas.
- `FloorMapping.FindDevices` encaja los puntos de cada tipo sobre esos símbolos:
  - giros del edificio por sus muros, en 4 orientaciones y espejo;
  - votos y ajuste por la media de los desplazamientos;
  - comprobación inversa: los símbolos dentro de la vivienda deben ser suyos, al menos la mitad;
  - sin solapes.
- Mínimo del 65 %: el isométrico sitúa cada punto por su vertical, que no cae al milímetro sobre el símbolo dibujado en la
  cara del muro. Con el mapeado real, las viviendas buenas dan 67–70 % y las falsas 50–52 %: salen 9 viviendas de la 2A,
  en los mismos sitios que en fontanería.
- La colocación es la de ISO-REV › Electricidad, compartida con `IsoElectricCommand.PlaceDevices`: familia por el
  rótulo, cara del muro más cercano o techo, altura y circuito en Comentarios. Todo en un solo Ctrl+Z.
- **Isométricos de varias carpetas**: después de elegirlos (varios de la misma carpeta con Ctrl o Mayús), el botón
  pregunta si se añaden más de otra carpeta, hasta que el usuario diga que están todos.
- Prueba sintética: 3 viviendas de 8 puntos (tal cual, 180° y espejo) con 120 mm de error; las tres en su sitio.

## Varios bloques, esquinas y orientación de enchufes (10-12-2026, revisión con el usuario)

- **Varios bloques en un mapeado** (todas las instalaciones). Un mapeado puede traer varios bloques de viviendas
  (1, 2 o 10) y se modelan todos, en el nivel de la vista activa y donde están dibujados. Los mapeados reales traían un
  segundo bloque sin muros dibujados, solo con la instalación. Antes se descartaba por la regla «muros a menos de 4 m», que
  pensaba que era una leyenda. Esa regla se ha quitado en la búsqueda de redes, en la de electricidad y en las zonas sin tipo.
- **Viviendas de esquina.** Su red en el mapeado coincide en un 75–89 % con un tipo, pero tiene más tramos que él (por
  ejemplo, conductos hasta la fachada): son una variante sin isométrico propio. Decisión del usuario: no se modelan, y el
  informe las lista como «SIN TIPO (no modelada)» con su posición. Si se añade su isométrico, se modelan como un tipo más.
- **Enchufes e interruptores de espaldas o girados** (sin muros de Revit, solo con el CAD):
  - Como muro valía la línea más cercana de cualquier capa del CAD, a 1–30 mm del punto, es decir, la del propio símbolo,
    el mueble o el cableado.
  - Ahora `CadWallLines.Collect` solo toma líneas de capas de muros (WALL, MURO, TABIQUE, PARED, FACHADA, CERRAMIENTO).
    Si el CAD no tiene ninguna capa así, toma todas menos las de instalaciones, mobiliario, cotas, textos y rótulos.
  - Con muros de Revit, como antes, el muro de Revit.
  - En el Mapeado, cada punto va sobre su símbolo del mapeado (el más cercano libre, a menos de 400 mm) y mira hacia el
    lado en que está dibujado, que es el de la estancia.
- Resultado con los mapeados reales, en los dos bloques. Las del bloque 2 se revisaron dibujándolas sobre el mapeado.

  | Instalación | Viviendas encontradas |
  |---|---|
  | Ventilación | 31 |
  | Fontanería | 27 |
  | Saneamiento | 22 |
  | Climatización | 5 |
- Prueba sintética de dos bloques sin muros a 100 m: las 4 viviendas.

## 11-12-2026 · Viviendas repetidas, avisos y rejillas sobre plénum

Visto en el informe de climatización (Nivel 2): 71 viviendas en una planta de unas 30.

- **Causa.** El tipo «esquina» de climatización es una red muy pequeña (un fancoil y 4 conductos, 4,1 m en 2,3 × 2,5 m).
  En cada vivienda encajaba al 100 % y, además, girado 90–180° y desplazado 0,7–1,7 m, al 80–96 %. La comprobación de
  solape (`MaxOverlap`) compara puntos de la red tipo; las copias giradas no coinciden punto a punto, así que pasaban.
- **Regla nueva** (`FloorMapping.Find`): cada vivienda guarda las líneas del mapeado que explica. Una candidata se descarta
  si más del 35 % (`MaxClaimed`) de sus líneas ya las explica una vivienda que encaja claramente mejor (2,5 puntos más,
  `ClearlyBetter`). Dos viviendas vecinas en espejo, espalda con espalda, comparten muchas líneas (en ventilación, el 65 %:
  los conductos junto al muro común), pero encajan igual de bien y se quedan las dos.
- **Probado fuera de Revit con los cuatro mapeados reales** (sonda que llama a `FloorMapping.Find` como el botón):

  | Instalación | Antes | Después | Quitadas |
  |---|---|---|---|
  | Fontanería | 29 | 29 | — |
  | Ventilación | 31 | 28 | 3 copias giradas sobre su vivienda (81–89 %) |
  | Saneamiento | 26 | 25 | 1 copia de la esquina a 3 m de ella (82 %) |
  | Climatización | 71 | 48 | 31 copias giradas (80–96 %); aparecen 8 nuevas (80–83 %) que antes tapaban las copias |

  Las copias quitadas compartían entre el 47 y el 100 % de sus líneas con una mejor; las que se quedan, como mucho el 26 %.
- **Lo que no se resolvió (decisión del usuario: umbral del 80 %).** En climatización, cada vivienda del mapeado tiene unos
  17 m de conducto dibujado y los isométricos tipo traen un solo fancoil («UI 2», 4–20 m). El tipo pequeño cubre parte de
  cada vivienda y el resto sale como «SIN TIPO». Ordenar por «encaje × parte explicada» se probó y se descartó: cambiaba los
  tipos de saneamiento y ventilación sin arreglar climatización.
- **Informe.** Las viviendas entre el 80 y el 90 % (`SureScore`) se marcan «REVISAR» y se cuentan en el reparto. Un tipo
  con menos de 6 tramos o 6 m (`IsSmallNetwork`) lleva un aviso: puede encajar dentro de otra vivienda. Las líneas iguales
  en todas las viviendas (biblioteca de familias, posición del mapeado) salen una vez en la cabecera, «COMÚN A TODAS LAS
  VIVIENDAS» (`FloorMappingCommand.Tidy`).
- **Rejillas sobre plénum o fancoil** (`IsoHvacPlacer.BoxUnder`): si la rejilla no tiene conducto a menos de 600 mm y está a
  menos de 300 mm de un plénum o equipo del dibujo (caja genérica sin conectores), el informe dice «va sobre … no lleva
  conducto propio que conectar» en vez de «conéctela a mano». En los isométricos reales, las rejillas de plénum quedan a
  0–233 mm de su caja.
- Sin probar dentro de Revit.
