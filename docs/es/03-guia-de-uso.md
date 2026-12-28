# 3. Guía de uso

[← Índice](../../README.es.md) · [English](../en/03-user-guide.md)

La guía rápida que se instala con el complemento es [`codigo/docs/Guia_CadMepRevit.txt`](../../codigo/docs/Guia_CadMepRevit.txt). Esta página la resume y añade las demás herramientas.

## 3.1 Antes de empezar

**Orden de trabajo recomendado:**

1. **Preparar el proyecto** (solo si no se creó con la plantilla Sistemas): TraceBIM › Proyecto › **Preparar proyecto**.
2. **Vincular el CAD** (Insertar › Vincular CAD).
3. **Modelar** con los botones de CAD-REV.
4. **Revisar el informe** (`ultimo_informe.txt`).

- **Cree el proyecto con la plantilla «Sistemas» de Revit** (Archivo › Nuevo › Proyecto › Sistemas). Es la recomendada: trae los tipos de tubería, conducto, bandeja y tubo, sus sistemas y todas sus uniones, sin descargar nada. Con otras plantillas pueden faltar tipos o uniones («Fontanería» no trae uniones de conducto; «Arquitectura» o ninguna no trae nada MEP). Ver [Instalación § 2.4](02-instalacion.md#24-uniones-plantilla-sistemas-y-familias-opcionales).
- **Proyecto ya empezado con otra plantilla** (de arquitectura, de construcción o de la oficina): pulse **TraceBIM › Proyecto › Preparar proyecto**. La plantilla Sistemas de Revit se busca sola, esté en C:, en D: o en la carpeta de plantillas de la oficina (si no la encuentra, la pide una vez y la recuerda). Copia de ella lo que le falte al proyecto (tipos y sistemas de tubería, conducto, bandeja y tubo con sus uniones, accesorios, familias de luminarias y equipos, etiquetas, cajetines, plantillas de vista y aislamientos) y añade las uniones a los tipos del proyecto que no las tengan. **No sobrescribe nada**: lo que ya existe con el mismo nombre se conserva. Un solo Ctrl+Z lo deshace y el informe queda en `%LOCALAPPDATA%\CadMepRevit\preparar_proyecto.txt`. Si no lo pulsa, los botones de Tuberías, Conductos y Bandejas lo ofrecen solos cuando falta algo.
- En el CAD, cada red en su propia capa (`AF`, `ACS`, `SANEAMIENTO`, `P-PIPE`, `M-HVAC-DUCT`, `E-POWR-CNDT`…), dibujada con LÍNEA o POLILÍNEA en el espacio modelo. Si el plano se pegó con «Pegar como bloque» de AutoCAD (todo queda en un bloque «A$C…»), se lee igual: no hace falta descomponerlo.
- Recomendado: vincule el mismo DWG en el proyecto (Insertar › Vincular CAD) para que el modelo quede alineado con la arquitectura.

## 3.2 Usar un botón de CAD-REV

1. Pulse el botón de la instalación (TraceBIM › CAD-REV › …).
2. **Elija el plano.** Si el proyecto tiene CAD vinculados o importados, sale la lista de todos, con su nivel o vista, si se ven en la vista activa y si su archivo se encuentra. Primero aparece el que tenga seleccionado en la vista y después los visibles. Todo se coloca encima del CAD elegido aunque esté movido o girado (línea `Posición` del informe).
   - **Modelar solo una zona** (casilla): al aceptar, dibuje un rectángulo en la vista (clic en una esquina y en la opuesta). Solo se modela lo que cae dentro: los tramos se cortan en el borde y las bajantes, bloques y luminarias entran si su centro está dentro. Los textos y cotas de todo el plano se siguen usando para leer medidas. La vista activa tiene que ser una planta. En el informe, lo que queda fuera aparece como «Fuera de la zona elegida».
   - **Otro archivo…** abre el cuadro de elegir archivo. También sale solo si el proyecto no tiene ningún CAD o si el elegido es un CAD importado (Revit no guarda su ruta): elija **el mismo archivo** que está en el proyecto.
3. Solo en Tuberías, Conductos y Bandejas: puede elegir también el **DWF del mismo plano** (Cancelar si no lo tiene). Sus textos se suman a los del DWG para leer las medidas escritas. Solo DWF 6 del espacio modelo (no DWFx).
4. Si el proyecto tiene varios niveles, elija la **planta**. Solo en Luminarias, si el plano trae varias plantas enteras metidas en bloques y el nivel no dice cuál es, se pregunta qué bloque va en el nivel (o «Todas», si son zonas de la misma planta). Los bloques de habitaciones o zonas tipo (insertados varias veces, con nombre como «HAB TIPO A» o de 12 m o menos) no son plantas: se colocan todas sus luminarias, en cada inserción.
   - **Plano con varias plantas** (dibujadas en el mismo CAD, apiladas o en fila, a menudo con esquemas y leyendas al lado): CAD-REV las separa por el espacio vacío entre ellas, les pone nombre por su título («Baja», «Primera», «Planta 2», «Sótano», «Cubierta»…) y pregunta **qué planta va en el nivel**, proponiendo la que se llama como él (el nivel «Planta 1» propone «Primera»). También pregunta **dónde colocarla**: *donde está dibujada* (si el vínculo de ese nivel ya está movido para esa planta) o *encima de la planta que está sobre el edificio* (un solo vínculo para todo el edificio: se alinea por los ejes de la rejilla o por el marco). Lo elegido se recuerda para ese plano. Los **esquemas, leyendas y cuadros** que estén aparte nunca se modelan; con una sola planta de al menos 20 m también se dejan fuera. El informe lo lista todo.
5. Al terminar verá un informe y los elementos creados quedan seleccionados. **Ctrl+Z** lo deshace entero.

Si el plano tiene capas o bloques que el programa no reconoce, la ventana «¿Qué es esto?» pregunta qué es cada uno. Las respuestas se guardan en `%APPDATA%\CadMepRevit\reglas_reconocimiento.json` y sirven para los planos siguientes.

### ISO-REV: del isométrico a Revit

**TraceBIM › ISO-REV › Tuberías**, **Conductos** (también ventilación), **Climatización**, **Electricidad** o **Mapeado** (toda una planta) modela lo dibujado en un **isométrico** CAD, sin necesidad de un plano de la red en planta. Cada botón lee solo lo de su instalación: Tuberías (saneamiento; fontanería con agua fría y caliente), Conductos (clima, ventilación… a una línea), Ventilación (además bocas y campana), Climatización (conductos en volumen, rejillas, fancoil, agua y termostato) y Electricidad (tomas, mecanismos, luminarias y cuadro; ver más abajo).

1. Abra la **planta** del nivel donde va la red y pulse el botón. Elija el DWG o DXF.
2. Elija el isométrico de la lista (se nombran por su título, por ejemplo «Vivienda tipo 1A»). Debajo se ve lo leído: tramos, diámetros, bajantes, aparatos con su altura y lo **SUPUESTO**. Marque los **niveles** donde se repite (por defecto, el de la vista).
   **Varios isométricos a la vez:** si el plano tiene varios (por ejemplo, las viviendas tipo), marque **«Modelar todos los isométricos de la lista»**: los que tienen rejilla de coordenadas van solos a su sitio y los que no, piden un clic cada uno (el aviso dice cuál). Todo queda en un solo Ctrl+Z. Si dos isométricos tienen el mismo título, se distinguen como «… (1)», «… (2)».
3. **Si el isométrico tiene rejilla de coordenadas** (líneas rotuladas «X=-25», «Y=40»… en el suelo del dibujo), **se coloca solo**: cada punto va a sus coordenadas de la planta, girado según el lado desde el que esté dibujado el isométrico. Las coordenadas son las de donde está el CAD 2D: si el plano de planta de la instalación está vinculado (o importado) en su sitio, la red cae encima de él; si se vinculó en otra posición, se lleva encima de él con su desplazamiento. Si no hay ningún CAD con el que comprobarlo, las coordenadas se toman como las del proyecto (origen interno de Revit). No hay que hacer clic. Las bajantes sueltas (por ejemplo una BF-2 sin unir a la principal) también van a su sitio.
   **Sin rejilla**, **haga clic en la bajante** sobre el isométrico dibujado en el CAD vinculado, **en cualquier punto de ella**: la red se coloca en la llegada de la bajante tal como está dibujada. También puede hacer clic donde vaya la bajante en la planta (fuera del isométrico se usa el clic tal cual).
4. La red se modela, en los niveles marcados, y **queda seleccionada**. Si hace falta, encájela con el ratón sin deseleccionarla:
   - **Desplazar** (`DE`, o `MV` en inglés): clic en un punto de la red (la bajante) y clic donde va.
   - **Girar**: **Ctrl + rueda del ratón**, 1° por muesca (**Ctrl + Mayús + rueda**: 15°), alrededor de la bajante, a cualquier ángulo (el isométrico está dibujado a mano y casi nunca encaja con giros exactos de 90°). Funciona mientras la red siga seleccionada; al deseleccionarla, la rueda vuelve a hacer zoom. Cada giro se deshace con Ctrl+Z; con la rueda se gira siempre la red entera, aunque solo quede seleccionada una parte. También sirve **Girar** (`GI`, o `RO`) de Revit.

   Las cotas, las pendientes y los diámetros no cambian al moverla o girarla. **Mueva o gire siempre la red entera, tal como queda seleccionada**: si deja algo fuera de la selección (o la selecciona con una ventana que no lo coge todo), Revit estira los tubos unidos a lo que no se mueve y aparecen tubos larguísimos en diagonal; Ctrl+Z lo deshace. Sin rejilla, si el isométrico tiene otra bajante sin unir a la principal (por ejemplo BF-2), queda donde la estima el dibujo: selecciónela y muévala a su sitio. Para otra vivienda igual, cópiela (`CO`) o pulse otra vez el botón. Un **Ctrl+Z** deshace el modelado entero.

Si al proyecto le faltan tipos de tubería o conducto con sus uniones (codos, tes, transiciones), antes de colocar se ofrece **Preparar proyecto**, como en CAD-REV: sin eso no se crea ninguna unión.

Cómo se lee el isométrico:

- Líneas a 30° y 150° del papel = los dos ejes horizontales; a 90° = verticales; una horizontal del papel = un tubo a 45° en planta. Las longitudes son las del dibujo (escala real).
- **Los textos mandan**: `z=-0,45` fija la cota del punto rotulado (junto a la bajante, la de la llegada); `h=0,45 m` la altura del desagüe de cada aparato (con su nombre encima y una directriz a su bajada); `2 %` la pendiente; `Ø110` el diámetro; `PVC` el tipo de tubería si hay uno con ese nombre. En saneamiento las pendientes suben desde la bajante hacia los aparatos.
- La **bajante** se reconoce por su capa (VERTICAL, BAJANTE, MONTANTE…) o por su rótulo («BF-1 Ø110»). Se modela solo el trozo de la planta: desde 300 mm bajo la llegada más baja y con la altura hasta el nivel de encima, así que al repetir en todas las plantas queda continua.
- **Rejilla de coordenadas**: rótulos «X=…» e «Y=…» junto al extremo de cada línea (o tras una marca corta en su prolongación), en cualquier capa; sus líneas nunca se toman por tubos. La rejilla está en el suelo de la planta: con la cota real de cada punto se sabe dónde cae en planta. El informe dice la rejilla leída y sobre qué CAD se ha colocado.
- **Fontanería con agua fría y caliente** (capas con AF/AFS y ACS, o FRÍA y CALIENTE): son dos redes que no se unen entre sí aunque se toquen en el papel, cada una con su sistema. Un rótulo «AFS Ø16 / ACS Ø16 h=0,55 m» da la toma de cada una al pie de su bajada (la de su capa más cercana a la directriz) con su diámetro. Si están dibujadas a la misma altura, la caliente sube **100 mm** sobre la fría (el retorno, 200 mm), salvo las tomas, que siguen a la altura del rótulo; después se comprueba que ningún tubo de una toca uno de la otra, y los choques que queden se listan en el informe con sus coordenadas. Las válvulas, las llaves de escuadra y la bomba de calor se colocan (ver el punto siguiente).
- **Válvulas, llaves de escuadra y bomba de calor** (fontanería):
  - **Válvulas de corte**: cada símbolo de dos triángulos unidos por la punta sobre un tubo se coloca en su punto, **cortando el tubo y conectada**, con el diámetro del tubo. El rótulo que la señala («LLAVE DE CORTE GENERAL AFS», «VÁLVULAS DE CORTE BAÑO / COCINA / BOMBA DE CALOR») va en Comentarios. Es la misma familia para todas: Autodesk no tiene una distinta para cada uso.
  - **Caja empotrada**: el cuadrado dibujado alrededor de la llave general se modela como caja genérica alrededor de la válvula, con el lado del dibujo y 100 mm de fondo (SUPUESTO).
  - **Llave de escuadra** al final de cada bajada a un aparato, a la altura del rótulo. La tubería acaba en ella y la salida queda perpendicular al muro más cercano, hacia la estancia.
  - **Bomba de calor**: en su sitio, con el diámetro y la altura del dibujo y la base en el suelo (SUPUESTO). Sus conectores no coinciden con los tubos dibujados: conéctela a mano.
  - **Agua caliente por encima de la fría** (CTE), 100 mm entre ejes, aunque el dibujo las ponga a otra altura.
  - **Familias**: la API de Revit no puede descargarlas del catálogo «Cargar familia de Autodesk» de la nube. Se buscan en el proyecto, en la caché de este PC (`%APPDATA%\CadMepRevit\familias_autodesk`, fuera del repositorio) y en la biblioteca instalada. **Cárguelas una vez** desde Insertar › Cargar familia de Autodesk (busque «válvula de bola», «válvula de ángulo» y «bomba de calor»): TraceBIM las guarda en la caché y, a partir de entonces, **Preparar proyecto** e ISO-REV las cargan solas en cualquier proyecto. De las 626 plantillas de Revit instaladas, la única que trae una válvula de corte es la alemana «BIM_Gebaudetechnik» («Kugelhahn», válvula de bola): si no hay otra, Preparar proyecto e ISO-REV la copian de ahí, si está instalada en el PC. Ninguna plantilla trae llave de escuadra ni bomba de calor. Si falta alguna, el informe dice cuál y cómo cargarla.
- **Conductos**: medida «400x300» (ancho x alto) o «Ø250» (redondo), cada uno con el tipo de conducto de su forma; sin pendiente; «h=» da la altura de rejillas y difusores; los montantes se reconocen por su capa o por su rótulo («M-1 600x400», «MONTANTE…»).
- **Uniones de saneamiento que Revit no hace tal como están dibujadas** (Revit no une cuatro tubos en un punto ni hace una te a 45° con una te normal):
  - **Dos colectores que llegan a la bajante en el mismo punto**: entra a su cota el de mayor Ø; el otro baja con toda su red (dos veces el Ø de la bajante, 220 mm con Ø110; sus bajadas a los aparatos se alargan y los aparatos no se mueven) y entra con su propia te.
  - **Bote sifónico** (desagües, salida y tapa al suelo en un mismo punto): se coloca la pieza (la familia de bote sifónico si la hay; si no, un cilindro genérico de Ø110, SUPUESTO, desde 60 mm bajo los tubos hasta la tapa) y los tubos acaban en su pared.
  - **Ramales que llegan a 45°** (lavadora, lavavajillas, inodoro…): con una familia de **injerto en Y** en el proyecto, la caché o la biblioteca (busque «conexión en Y», «wye» o «injerto» de PVC en Insertar › Cargar familia de Autodesk; la «conexión en Y doble» de la plantilla Sistemas no sirve, es una cruz), la te se hace con ella. Sin ella, el ramal **gira a 90°** justo antes del colector (un codo y una te normal, a dos veces el Ø mayor del colector, al menos 150 mm); si el ramal es tan corto que no caben dos codos, sale a 90° desde el pie de la bajada de su aparato. El colector no se mueve; solo la te sube un poco aguas arriba. Cada cambio queda en el informe.
- Tuberías no coloca los aparatos sanitarios; Conductos y Climatización sí colocan las rejillas y bocas dibujadas.
- Si el lector no puede abrir el DWG, guárdelo como DXF en AutoCAD y elija el DXF.

Informe en `%LOCALAPPDATA%\CadMepRevit\ultimo_informe_isometrico.txt`, con una copia fechada de cada uno en `%LOCALAPPDATA%\CadMepRevit\informes`.

#### ISO-REV › Conductos (y ventilación) y Climatización

Ventilación y conductos generales son el mismo botón, **Conductos**: lee los conductos de una línea y, si están dibujadas, las bocas, rejillas y la campana. Si los conductos están dibujados en volumen, los lee como Climatización.

- **Conductos** (de una línea, también ventilación y extracción): además de los conductos con su «Ø» o «ancho x alto», lee los montantes rotulados «CONDUCTO VERTICAL Ø200» (se modelan en la planta, como las bajantes), el conducto de la campana aunque vaya en su propia capa («…_CAMPANA»), las **bocas de extracción** dibujadas como un cuadro en el techo (familia de terminal de aire en el extremo de su conducto, mirando hacia abajo, a la «h» del rótulo, y conectada) y la **campana** dibujada como caja (familia si la hay; si no, caja genérica con sus medidas).
- **Plénum de rejilla:** una caja corta (menos larga que ancha) pegada a una rejilla se modela como caja con su medida dibujada, no como conducto: el conducto acaba contra ella y no hay que mover nada para unirlos.
- **Climatización** (conductos dibujados **en volumen**, con sus aristas en los tres ejes): cada caja de conducto se convierte en un conducto rectangular con su ancho y alto (manda el rótulo «200x150» que coincide con lo dibujado; uno distinto solo si está pegado al conducto), unidos con codos, tes y transiciones. Las **alturas salen de las plomadas**: las líneas discontinuas verticales que bajan de una rejilla, del fancoil o del termostato a una cruz en el suelo; el resto se sitúa por las piezas que toca. Coloca las **rejillas** de impulsión y retorno orientadas hacia la estancia (al contrario de su conducto) y conectadas si su conducto acaba en ellas, el **fancoil** (familia o caja con sus medidas), el **plénum** (caja), la **ida y retorno de agua** del fancoil (tuberías con su sistema; Ø20 SUPUESTO si no lo pone) y el **termostato** en la cara del muro más cercano a su «h».
- Las transiciones excéntricas se modelan concéntricas (el conducto se mueve unos mm y el informe lo dice). Las familias se buscan como las válvulas (proyecto, caché de este PC, biblioteca); busque una vez en Insertar › Cargar familia de Autodesk «rejilla de suministro», «rejilla de retorno», «boca de extracción», «fancoil» y «campana extractora».

#### ISO-REV › Mapeado (toda una planta)

**Mapeado** reparte las viviendas tipo por el mapeado de una planta entera. Usa sus isométricos: busca dónde encaja cada tipo, girado o en espejo, y modela en 3D cada vivienda.

1. Abra la planta del nivel, con el mapeado vinculado.
2. Pulse **Mapeado** y elija:
   - la instalación (tuberías, conductos de una línea, climatización o electricidad);
   - el **mapeado** de esa instalación (DWG o DXF);
   - los **isométricos** de las viviendas tipo: varios archivos a la vez con Ctrl o Mayús; si están en otra carpeta, al terminar pulse «Añadir isométricos de otra carpeta».
3. Revise el reparto propuesto (cuántas viviendas de cada tipo y cuántas en espejo) y pulse **Modelar**.

Se compara la red de cada tipo vista en planta con la dibujada en el mapeado. Una vivienda que no coincide al menos al 80 % con algún tipo no se modela; el informe la lista como «SIN TIPO», con su posición. Todo se deshace con un solo Ctrl+Z.

En el informe:

- **«REVISAR»:** la vivienda encaja solo entre el 80 y el 90 %. Compruebe en la planta que es de ese tipo.
- **«Su red es pequeña»:** el tipo tiene menos de 6 tramos o de 6 m (por ejemplo, un fancoil con cuatro conductos). Una red así también cabe dentro de la red de una vivienda de otro tipo; compruebe que cada una es una vivienda distinta.
- **«COMÚN A TODAS LAS VIVIENDAS»:** lo que es igual en todas (biblioteca de familias, posición del mapeado) aparece una sola vez, en la cabecera.

Una misma red tipo no se coloca dos veces en la misma vivienda: si una copia girada o desplazada cae sobre las líneas de otra que encaja claramente mejor, se descarta.

#### ISO-REV › Electricidad

Coloca los puntos de un **isométrico de electricidad**: cada toma, mecanismo o luminaria está dibujada como una **vertical desde el suelo** hasta su altura, con un rótulo junto a su extremo de arriba, por ejemplo **«TC SALÓN · C2 · h 0,30»** (qué es y dónde, circuito, altura en m). No hace falta que sean bloques ni que estén en una capa concreta.

1. Abra la **planta** del nivel de la vivienda, pulse el botón y elija el DWG o DXF; si tiene varios isométricos, elija cuál.
2. Con rejilla de coordenadas, cada punto va a sus coordenadas: encima del plano de planta de electricidad vinculado si coincide con él (y si sus coordenadas están giradas o desplazadas respecto al plano, a cualquier ángulo, se encaja por los mecanismos sobre sus bloques y el informe da el giro y el error para que lo compruebe) o, si no, en las coordenadas del proyecto. Sin rejilla, haga clic donde va el cuadro y el resto se coloca respecto a él.
3. Qué se coloca y cómo:
   - **TC** (toma), **I / IC / IX** (interruptor, conmutador, cruce), **AP** (aplique), los **aparatos** con nombre (horno, placa, lavadora, campana, termo…) y el **cuadro**: en la **cara del muro más cercano** (también de la arquitectura vinculada) a la altura del rótulo, mirando hacia la estancia. Si no hay muro a menos de 700 mm, queda suelto a su altura y el informe lo marca SUPUESTO.
   - **PL** (punto de luz) y **DL** (downlight): a la **altura del rótulo** (no se busca el techo).
   - **Familia**: la cargada en el proyecto cuyo nombre encaja con el rótulo («toma», «conmutador», «horno», «downlight»…); si no hay, la de la biblioteca de familias o la genérica de Revit de su clase; un aparato sin familia propia usa una toma (marcada genérica en el informe).
   - Si al proyecto le faltan familias eléctricas, se ofrece **Preparar proyecto** (la plantilla Sistemas trae «M_Toma doble», «M_Toma de datos», «M_Toma de teléfono» y «M_Luminarias empotradas lisas»; no trae interruptores ni cuadros). Lo que siga sin familia se coloca como **caja genérica** en su sitio y a su altura (SUPUESTO), para sustituirla después.
   - **Sin muros de Revit** (la arquitectura es un CAD vinculado, o viene dentro del propio isométrico): la línea del CAD más cercana (a menos de 350 mm) hace de muro. El punto va sobre ella **mirando hacia su estancia**: las estancias rotuladas en el suelo del isométrico («COCINA», «SALÓN-COMEDOR»…) se asocian a cada punto por su rótulo («TC SALÓN» al salón; horno, placa, encimera, campana, frigorífico, lavavajillas y lavadora a la cocina; cabecero al dormitorio más cercano). Sin estancia, mira hacia el lado en que está dibujado.
   - Interruptores: el simple (I) busca el tipo «unipolar», el conmutado (IC) el «tridireccional» y el de cruce (IX) el de «cuatro direcciones», que es como los nombra Autodesk.
   - Para situarlo nunca se usa el propio isométrico vinculado (sus líneas casan con cualquier punto): solo el plano de planta u otro CAD.
   - El **circuito y el rótulo** van en **Comentarios**, y el circuito también en el parámetro «Circuito» de la familia si lo tiene.
4. Todo queda seleccionado: Desplazar (`DE`) y Ctrl + rueda si hiciera falta. Un Ctrl+Z lo deshace.

El isométrico no dibuja tubos ni canalizaciones: solo se colocan los puntos (los tubos dibujados en el plano de planta, con **CAD-REV › Bandejas**). Informe en `%LOCALAPPDATA%\CadMepRevit\ultimo_informe_isometrico_electricidad.txt`: cada punto con su familia, cómo se colocó y sus coordenadas, y los no colocados con el motivo.

## 3.3 Alturas

- **Tuberías:** pendientes y cotas escritas en el plano, relativas al nivel elegido. Las cotas C.I., solera o fondo se convierten a cota de eje con el radio exterior. Sin ninguna cota escrita, el punto más alto queda a +2500 mm (red colgada) o −600 mm (enterrada), marcado `SUPUESTO`.
- **Conductos, bandejas y tubos eléctricos:** eje a 2500 mm sobre el nivel y, después, la **regla «sigue el techo»** deja su parte superior 100 mm bajo el forjado de encima.
- **Sin forjado encima** (el proyecto no tiene forjados sobre el nivel ni en los vínculos): Tuberías, Conductos y Bandejas preguntan **el nivel y la altura** de las redes sin cota en el plano: **a la cota a la que está el CAD en Revit** (así quedan en el mismo plano que el CAD y se ven en la planta sin tocar el rango de vista) o a una altura sobre el nivel. Lo elegido se recuerda mientras Revit siga abierto; lo que el plano fija (cotas y pendientes) se conserva.
- **Rejillas, accesorios y equipos:** a la cota de su red.
- **Resto de dispositivos:** alturas habituales marcadas `SUPUESTO`: luminarias 2700 mm (apliques y emergencias 2200), interruptores 1100, detectores de presencia 2700, tomas 300, cuadros 1500, extintores 1000, BIE 1500, pulsadores 1200, sirenas 2300, señales 2100, detectores de incendio 2700.

**Uniones y cruces.** Tuberías: codos, tes y reducciones (las cruces de cuatro tubos quedan para el técnico). Conductos, bandejas y tubos eléctricos: codos, tes, cruces y reducciones. En los planos exportados de Revit, un tubo cortado donde pasa otro es un cruce a distinta cota: se modela recto y sin unir, y el informe lo dice. Las bajantes dibujadas con círculos toman el diámetro de su tubo; un círculo más pequeño que su tubo sin rótulo SUBE o BAJA cerca no se modela y aparece en el informe como «REVISAR».

**Agua fría y caliente en viviendas.** Para que no se solapen, la red de agua caliente (ACS y su retorno) va **100 mm por encima** de la de agua fría (bajo el forjado, la fría queda 100 mm más abajo). Las tuberías van por el techo y **bajan a las tomas de los aparatos**: los aparatos sanitarios (lavabo, inodoro, ducha, fregadero…), también los que vienen dentro de la arquitectura exportada de Revit, traen dibujadas sus tomas (un lazo de dos triángulos y una flecha). Cada toma se une a la tubería de agua más cercana (a menos de 600 mm): si la tubería acaba junto a ella, la bajada va en el extremo con un codo; si pasa por delante, con una te. El inodoro, la lavadora y el lavavajillas solo llevan agua fría. La bajada llega a la altura escrita junto a la toma o, si no hay, a la estándar del aparato, marcada `SUPUESTO` para que la ajuste: lavabo y fregadero 550 mm, bidé 250, inodoro 200, ducha 1000, bañera 700, lavadora 800, lavavajillas 500, otros 600. Si una toma no tiene tubería cerca, no se inventa la bajada y el informe lo dice. Las **llaves de corte** dibujadas sobre la tubería (dos triángulos rellenos) se colocan como válvula en línea si hay familia de válvula de tubería; si no, la tubería sigue entera y el informe lo dice. Todo aparece en el apartado «AGUA FRÍA Y CALIENTE» del informe. Si una te de bajada no cabe en su punto, se prueba 12 y 24 cm a cada lado o, si la tubería acaba cerca, en su extremo con codo.

**Escalones y trocitos imposibles (solo Tuberías).** Donde no cabe ninguna pieza, el CAD a veces tiene quiebros de pocos centímetros: un **escalón en Z** de hasta 75 mm entre dos tramos paralelos se endereza (el tramo más corto se alinea con el otro, moviéndose esa distancia en planta), y un **trocito de hasta 75 mm que une dos tuberías dibujadas a pocos centímetros** (dos codos o dos tes pegados, una U pequeña) se quita, dejando esas tuberías sin unir. El informe lista los dos casos con su sitio para revisarlos.

**Tuberías frigoríficas.** En los planos de climatización (VRF, splits) cada línea es el par de tubos de cobre y su rótulo da las medidas en pulgadas: «3/8:5/8» (líquido y gas) o «1/2:3/4:7/8» (líquido, aspiración y descarga). Tuberías modela UN tubo por línea con el diámetro exterior del mayor (el de gas); el de líquido no se modela, y el informe lo dice. Las capas de rótulos con su línea de referencia (`…_INDEX`, `…_IDX`, `…_LABEL`) no son tubería. Las unidades exteriores (bloques «…_ODU_…», «UNIDAD EXTERIOR», «CONDENSADORA») las coloca también Tuberías.

## 3.4 Pendientes

Dibuje la pendiente con texto (`2 %`, `i=1,5 %`, `2 ‰`…) y una flecha hacia donde baja el agua. Se reconocen flechas de líneas, triángulos, rellenos, polilíneas de ancho variable, directrices y bloques. Una etiqueta vale para todo el recorrido, y en una te o una cruz sigue recto por el colector (el ramal es otro recorrido): así el colector tiene la misma pendiente a los dos lados de la te, que Revit necesita para crearla. Si las flechas del colector van en sentidos contrarios a cada lado de una te, cada lado es su propio recorrido. **Arquetas, sumideros y pozos**: los tubos que llegan acaban en su pared (entran lo justo para que toda su sección la toque, también en diagonal; si el plano los deja unos centímetros antes y apuntan a ella, se alargan), con su pendiente, sin codo ni te dentro; sin profundidad escrita, la arqueta llega hasta 10 cm por debajo del tubo más bajo (SUPUESTO). Un sumidero dentro de una arqueta se modelan los dos. Una arqueta dibujada solo con líneas se reconoce por su texto («Arqueta 40x40», «Sumidero», «Pozo»…). Preparar proyecto carga las familias de arqueta que haya en sus bibliotecas. **Bajadas de aparatos**: si el tubo acaba en el borde del círculo de la bajada (o poco antes) y apunta a él, llega hasta su centro y se une; dos bajadas seguidas (dos lavabos) con el tramo entre ellas dibujado a trozos y el tubo que llega en medio se unen con una te. Sin trazos dibujados entre ellas no se inventa nada. **Cruces a la misma cota**: sin cotas en el plano, cada red empieza a su altura supuesta y dos redes pueden cruzarse a la misma cota; la que ya va más baja baja entera lo justo para pasar por debajo con 5 cm de holgura (sus pendientes no cambian). Si las dos tienen cota en el plano, solo se avisa. **Injertos a 45°** (ramales que llegan al colector en ángulo, habituales en saneamiento): Revit no tiene te para ellos y la plantilla no trae pieza en Y de un ramal, así que el ramal gira a 90° justo antes del colector (un codo y una te normal); el informe dice cada uno y los que no caben. Si la te o el codo del tipo de tubería (por ejemplo los de PVC de saneamiento, de ángulo fijo) no admiten el ángulo, se usa la te o el codo genéricos de la plantilla solo en esa unión. Sin etiqueta válida, o con empates o votos contrarios, el recorrido queda horizontal y el informe dice qué revisar y dónde.

## 3.5 Familias de los bloques CAD

1. La familia con el nombre del bloque (los planos exportados de Revit se llaman «Familia - Tipo-…»), del proyecto o de las bibliotecas.
2. **Rejillas, bocas y difusores** sin su familia: TraceBIM crea una propia («TraceBIM Rejilla 825x225» o «… redonda Ø…»), terminal de aire con la medida del bloque y su conexión. Dibujada encima del conducto, va debajo mirando hacia abajo; al lado, en el costado; en la punta, en el extremo. Si no puede crearla, usa la genérica de Revit (siguiente punto). Para el resto de bloques sin familia, una familia **genérica** de Revit de su clase (rejilla, foco empotrado, interruptor, extintor, detector de humos…), prefiriendo las que no necesitan anfitrión. Las **rejillas y difusores** genéricos se ajustan a su bloque: la cara con la medida de su nombre («R5_300x150») o, si no la lleva, la de su huella en el plano, y la conexión con la del conducto al que se unen (en un tipo nuevo «CAD-REV …»; antes salían todas con la cara de 600 x 600 de la plantilla).
3. **Luminarias** sin familia (la biblioteca que instala Revit no trae ninguna): TraceBIM crea una familia sencilla «TraceBIM Luminaria …», redonda (downlights, focos, puntos de luz) o rectangular (paneles, plafones, tiras), con el tamaño del bloque, desde la plantilla de familia «Luminaria métrica» que instala Revit. Es de la categoría Luminarias y no necesita techo. No se guarda en ningún sitio: se crea en memoria y se carga directamente en el proyecto antes de modelar, sin escribir ningún archivo (así funciona también en un Revit sin licencia en modo de visualización, que no deja guardar). Esas cargas quedan fuera del Ctrl+Z único de la operación. Cámbiela por la del fabricante cuando la tenga (clic derecho › Seleccionar todos los ejemplares y cambie el tipo).
4. Si no hay ninguna, un marcador 3D (`DirectShape`) con la huella del CAD y sin conectores.

Los bloques **dinámicos** estirados o con otra visibilidad (AutoCAD los guarda como «*U…») se reconocen por el nombre de su bloque original. Los bloques en **simetría** se colocan en su sitio y girados para que su frente quede como en el plano (Revit no refleja la familia); el informe los cuenta.

Las bibliotecas se indican en `%APPDATA%\CadMepRevit\bibliotecas.txt` (una carpeta por línea).

## 3.6 Reconocimiento de capas

| La capa contiene | Se construye como |
|---|---|
| AF, ACS, RACS, SANEAMIENTO, PLUVIALES, FONTANERÍA, PCI, P-PIPE | Tubería (Tuberías) |
| CONDUCTO, CLIMA, IMPULSIÓN, RETORNO, EXTRACCIÓN, VENTILACIÓN, M-HVAC-DUCT | Conducto |
| BANDEJA, TRAY, E-CABL-TRAY | Bandeja de cables |
| CONDUIT, CORRUGADO, E-POWR-CNDT, FUERZA | Tubo eléctrico |
| -IDEN, -ANNO, -NOTE, TEXTOS, COTAS, -RISE | No se construye (anotaciones) |

Una capa llamada `0`, o con un nombre que no dice lo que es, no se construye: renómbrela. Los dibujos a doble línea (contorno) se detectan solos y se modelan como un tramo por el eje con el ancho dibujado.

## 3.7 El informe

Se muestra después de cada botón y se guarda en `%LOCALAPPDATA%\CadMepRevit\ultimo_informe.txt`, con una copia con fecha en `informes\`:

1. Elementos modelados, por sistema, con su familia y tipo.
2. Elementos no modelados, con el motivo (incluido «lo modela el botón …»).
3. Avisos: uniones fallidas, medidas no aplicadas, DWF no usado…
4. Decisiones por defecto y valores `SUPUESTO`.
5. Cuadre: entidades del plano = modeladas + no modeladas.

Secciones útiles para revisar un resultado: `Posición`, `UNIONES`, «Pendiente antes y después», «Huecos cerrados», `PENDIENTES`, «ALTURA SEGÚN EL TECHO» y «ACCESORIOS, TERMINALES Y EQUIPOS DE RED».

## 3.8 Las demás herramientas

La cinta sigue el orden de trabajo: **Proyecto** (Preparar proyecto) → **Del CAD a Revit** (CAD-REV e ISO-REV) → **Anotación** (Etiquetado) → **Documentación** (Exportar). Los botones se desactivan solos en el editor de familias.

- **Etiquetado** (Anotación): abra la planta, techo o sección y pulse el botón. Marque las categorías (tuberías, conductos, bandejas, tubos, luminarias, aparatos, equipos, terminales…) y elija para cada una la etiqueta, entre las cargadas en el proyecto: se usa la misma para todos (para tramos se propone primero una de tamaño o diámetro). Elija **solo lo seleccionado** o **toda la vista**. La etiqueta va junto a su elemento (los tramos, paralela y en el centro; si no cabe, se desliza o cambia de lado); **nunca pisa** otras etiquetas, textos, cotas, tramos, muros ni familias. Si junto al elemento no hay sitio, se aparta con **directriz**, hasta la separación máxima (20 mm en el plano, editable); si tampoco, no se pone y el informe dice cuál (con su Id). Lo que ya tiene etiqueta en la vista y los tramos más cortos del mínimo (15 cm) se saltan. Un solo Ctrl+Z lo deshace. Informe en `%LOCALAPPDATA%\CadMepRevit\ultimo_informe_etiquetado.txt`.
- **Exportar** (Documentación): elija qué exportar (láminas, conjuntos de láminas o vistas; con buscador y «Marcar todas»), los formatos (PDF uno por lámina, PDF combinado, DWG, DXF, DGN), la configuración DWG del proyecto y la carpeta. Los archivos se llaman «{número de proyecto}_{número} - {nombre}» (el número de proyecto, de Gestionar › Información del proyecto). La carpeta y los formatos se recuerdan por proyecto. Si ya hay archivos con esos nombres, pregunta antes de sobrescribirlos. No cambia el modelo. Informe en `%LOCALAPPDATA%\CadMepRevit\ultimo_informe_exportar.txt`.


## 3.9 Problemas frecuentes

| Mensaje o síntoma | Solución |
|---|---|
| «En este plano no hay nada que modele el botón …» | El plano es de otra instalación; el detalle dice qué botón modela cada capa y cada bloque. |
| «El proyecto no tiene tipos de …» | Use la plantilla «Sistemas» o Gestionar › Transferir normas de proyecto. |
| Todo sale diminuto o enorme | Corrija las unidades del archivo (UNIDADES / INSUNITS). |
| Fallan las uniones | El informe dice qué familia de unión le falta al tipo. Lo más sencillo: crear el proyecto con la plantilla **Sistemas** o pasarle sus tipos con **Gestionar › Transferir normas de proyecto** ([Instalación § 2.4](02-instalacion.md#24-uniones-plantilla-sistemas-y-familias-opcionales)). |
