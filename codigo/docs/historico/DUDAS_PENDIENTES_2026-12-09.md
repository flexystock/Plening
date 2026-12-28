# Dudas pendientes (09-12-2026)

Preguntas para el usuario tras la revisión completa del 09-12-2026. Mientras no haya respuesta, el programa hace lo que dice
«ahora»; nada de esto impide usarlo.

## Decisiones

1. **Luminarias de ISO-REV › Electricidad.** La única luminaria de la plantilla Sistemas es un panel de oficina de 300x1200.
   ¿Cargamos familias de vivienda de Autodesk (downlight, plafón, aplique) y las dejamos en la caché, o ponemos un marcador
   pequeño redondo cuando no haya una adecuada? *Ahora:* usa la que haya en el proyecto o en la biblioteca.
2. **Altura de las rejillas de climatización.** El rótulo dice «h=2,55» y el dibujo pone el centro a 2,51 (el borde de arriba
   a 2,56). ¿La «h» de los rótulos de rejilla es el centro, el borde de arriba o el de abajo? *Ahora:* manda el dibujo, que
   la une a su conducto, y el informe avisa si difieren más de 60 mm.
3. **Transiciones excéntricas** (dos conductos de distinto ancho con un lado alineado). *Ahora:* se modelan concéntricas
   moviendo el conducto pequeño hasta 50 mm, con aviso. ¿Vale, o hay que modelarlas excéntricas?
4. **Diámetro del agua del fancoil.** El isométrico no lo pone. *Ahora:* Ø20 SUPUESTO. ¿Qué diámetro usáis normalmente?
5. **Ramales a 45° en fontanería (agua a presión).** Sin injerto en Y se giran a 90° antes de la tubería principal, igual que
   en saneamiento. ¿También en agua fría y caliente, o ahí preferís dejarlos a 45° aunque Revit no cree la te?
6. **Familias de la oficina.** ¿Hay una biblioteca de la oficina (carpeta) con rejillas, fancoils, termostatos, campanas,
   válvulas…? Si me dais la ruta, se añade a `bibliotecas.txt` y ISO-REV las usará antes que las genéricas.
7. **Icono del desplegable Fontanería.** Ahora usa el del patinillo. ¿Queréis uno propio (Codex)? El icono de «Exportar PDF»
   tiene una rayita oscura en el borde izquierdo.
8. **«Modelar todos los isométricos de la lista».** Cuando todos los isométricos del plano tienen coordenadas, la casilla
   viene marcada (se modelan todos de una vez, cada uno en su sitio). ¿Lo dejamos así o prefieres que venga desmarcada y
   elegir uno cada vez?

## Limpieza (con tu permiso)

9. ¿Borro las copias de seguridad del Escritorio? `RevitAutomation_backup_20261203_iso`, `_iso2`, `20261204_valvulas`,
   `20261204_kugelhahn`, `20261209_clima`, `20261209_conductos`, `20261209_cinta`, `20261209_isoopt`, `20261209_isoopt2`.
10. ¿Quito la carpeta `RevitAutomation_tuberias` y la rama `fix/iso-tuberias-uniones`? Su trabajo ya está en `main`.

## Pendiente de arreglar (encontrado al final del 09-12-2026)

Se probaron los isométricos reales dibujados en metros, lejos del origen y dentro de un bloque (copias temporales, ya
borradas). Climatización se lee igual en todos los casos. Queda por arreglar:

1. **Cabecera en mm y dibujo en metros:** ISO-REV no lee nada (CAD-REV sí lo corrige). Arreglo: llamar a
   `LayerPlanning.FixImplausibleUnits` después de `CadReader.Read` en `IsometricCommand` e `IsoElectricCommand`, y poner
   `drawing.UnitCorrection` en el informe.
2. **Isométrico dentro de un bloque con nombre** (no «A$C»): no se lee nada. Propuesta: si no se encuentra ningún
   isométrico, volver a leer abriendo los bloques que son un trozo de dibujo (como `CadReader.IsPastedDrawing`, con
   cualquier nombre), solo en ISO-REV.
3. **Ventilación de una línea dibujada en metros:** se pierde el tramo vertical corto entre una boca y su conducto (su
   rótulo queda «sin aparato») y una vivienda pierde dos tramos. Alguna medida está en unidades del dibujo en vez de mm
   (lectura de bocas o de tramos cortos).
4. **Saneamiento y fontanería en metros o lejos del origen, y electricidad en coordenadas UTM:** la lectura cambia en
   pocas líneas; sin revisar (puede ser redondeo o un fallo real).

## Qué falta probar dentro de Revit

Nada de lo de hoy se ha podido probar dentro de Revit (solo fuera, con los isométricos reales y las pruebas automáticas):

- ISO-REV con «Modelar todos los isométricos de la lista»: las tres viviendas de una vez, cada una en su sitio.
- ISO-REV › Conductos con el isométrico de ventilación: conductos, montantes, bocas conectadas y campana.
- ISO-REV › Climatización: conductos con codos, tes y transiciones; rejillas mirando a la estancia y conectadas; fancoil,
  plénum, termostato en el muro y agua del fancoil.
- ISO-REV › Tuberías (saneamiento): bote sifónico, dos llegadas a la bajante, ramales a 45°.
- Fontanería: válvulas de corte, caja, llaves de escuadra y bomba de calor.
- La cinta nueva (vista ya en Revit por el usuario: bien).
- «Preparar proyecto»: que ya no salen problemas por las piezas de ISO-REV que faltan.

## Revisado y arreglado hoy (para tu información)

- Las 5 «pruebas fallidas» del buscador de plantillas no eran un fallo del programa: salían por lanzar las pruebas desde
  Bash. Ahora pasan las 687 comprobaciones y los 8 bancos de pruebas de las herramientas.
- Conductos intentaba poner llaves de escuadra en las bocas de ventilación.
- Sin rejilla de coordenadas, las bocas y la campana de ventilación caían lejos de sus conductos.
- Una rejilla se «conectaba» a un conducto aunque estuviera a 60 cm.
- El termostato no quedaba seleccionado ni giraba con la red.
- Una familia de la biblioteca de otra categoría se quedaba cargada en el proyecto (ISO-REV y Electricidad).
- «Preparar proyecto» listaba hasta 10 «problemas» por piezas de ISO-REV que solo se usan en ISO-REV.
- Isométricos muy grandes de climatización: el cálculo de alturas ya no es recursivo (no puede cerrar Revit).
