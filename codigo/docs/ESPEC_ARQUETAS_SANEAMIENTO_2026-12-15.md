# CAD-REV Tuberías: arquetas, sumideros y pozos (15-12-2026)

## Qué pasaba

En la prueba en Revit de una red de saneamiento enterrada, los tubos que llegaban a una arqueta se unían en su centro
con un codo o una te (más de 30 arquetas con piezas dentro), las piezas quedaban montadas unas sobre otras y los tubos
atravesaban la caja de la arqueta. La arqueta se colocaba (familia o caja) pero la red no sabía que estaba ahí.

## Decisiones del usuario

1. Un tubo que llega a una arqueta **acaba en su pared**, con su pendiente; los que salen empiezan en ella. Dentro no
   hay codo ni te.
2. Sin profundidad escrita, la arqueta va **de la tapa hasta 10 cm por debajo del tubo más bajo** que llega o sale
   (SUPUESTA en el informe; nunca menos de 30 cm).
3. Un sumidero dentro de una arqueta: **se modelan los dos**; los tubos acaban en la pared de la mayor.
4. Un texto «Arqueta», «Sumidero», «Pozo»… sin bloque al lado: **se crea la arqueta** si hay un cuadrado o un
   círculo dibujado junto al texto o en la punta de su directriz, con la medida del texto si la tiene.
5. **Preparar proyecto** carga las familias de arqueta, sumidero o pozo que haya en las bibliotecas (la de Revit no
   trae ninguna; sí las que el usuario añada en `bibliotecas.txt`).
6. Tiene que valer para planos de cualquier oficina: se reconoce por las palabras y sus derivadas (arqueta, sumidero,
   pozo, bote, sifónica, arenero, separador, canaleta, manhole, floor drain), no por capas ni nombres concretos.

## Cómo se hace

`Core/DrainageChambers.cs`:

- `RemoveOutlines`: antes de construir la red, las líneas de tubería que caen enteras dentro de una arqueta (su
  contorno o la rejilla del sumidero dibujados en la capa del tubo) no son tubo.
- `CutNetwork`: después de resolver las pendientes y las bajantes, se quitan los encuentros que caen dentro de una
  arqueta y cada tubo que acaba dentro se recorta hasta la pared (recorte del segmento contra el rectángulo girado de
  la huella), con la cota interpolada de la solución de pendientes. Los tramos conservan su índice. Las bajantes no se
  recortan; su pie cuenta para la profundidad. Si se solapan dos arquetas, corta la mayor. Los tubos que pasan por
  dentro sin acabar en ella se cuentan en el informe.
- `DepthFor`: profundidad = tapa − fondo del tubo más bajo + 100 mm (redondeada a 10 mm, mínimo 300 mm). Solo cuando
  el nombre del bloque no la dice. Se guarda por arqueta en `BuildPlan.ChamberDepthMm`; `MepBuilder` usa
  `BlockPlan.WithHeight` para colocar cada una con la suya.
- `SizeFromText`: «40x40» (hasta 300 se lee en cm), «Ø60», «1000x1000» (mm).
- `AddFromTexts` (desde `ModelFromCadCommand`, como las válvulas dibujadas): por cada texto de arqueta sin bloque de
  arqueta cerca, busca a menos de 1,5 m (o en la punta de su directriz) un círculo o un rectángulo cerrado de 15 cm a
  2,5 m y añade el bloque «ARQUETA DIBUJADA …» con esa huella.

El informe lo resume en «ARQUETAS Y ELEMENTOS DE DESAGÜE».

## Segunda prueba en Revit (15-12-2026, tarde)

Bien en general. Dos detalles corregidos:

- **Tubos que no llegaban del todo a la arqueta.** En diagonal, el eje acababa en la pared pero un borde del tubo quedaba
  fuera. Ahora el tubo entra en la pared r·tan θ + 2 cm (`Embed`), sin pasar de casi media arqueta. Un extremo suelto
  que acaba hasta 30 cm (o 3 Ø) antes de una arqueta y apunta a ella se alarga hasta su pared.
- **Tubos que se cruzaban a la misma cota.** No era el plano: el plano no da cotas (solo pendientes), y cada una de sus
  22 redes empezaba a la altura SUPUESTA de −600 mm. `Core/PipeClearance.cs`, después de resolver las pendientes: en
  cada cruce en planta de dos redes distintas, la red de altura supuesta que ya va más baja baja entera lo que falte para
  pasar por debajo con 5 cm de holgura entre tubos (las pendientes no cambian). Si la más baja tiene cota en el plano,
  baja la otra; si las dos la tienen, solo se avisa. Se repite hasta que no queda ningún cruce.
  Las redes colgadas horizontales de altura supuesta no se mueven: al modelar siguen el techo (la comparación con los
  planos de fontanería lo mostró: sin esta excepción se movían redes de agua sin necesidad).

## Tercera prueba en Revit (15-12-2026)

Arquetas y cruces bien. Un detalle: en unos aseos, las bajadas de los aparatos (círculos) no quedaban unidas a su tubo y
la vertical bajaba sola hasta la cota supuesta. `Core/RiserLinks.cs`, después de las pendientes y antes de planear las
verticales (vale para cualquier plano):

- El tubo acababa en el borde del círculo, a 15 cm de su centro (la unión pedía 15 mm). Un extremo suelto que apunta al
  círculo (en su prolongación, a menos de su radio + 30 cm o 2 Ø) se alarga hasta el centro, siguiendo su pendiente.
  Los círculos mucho más pequeños que el tubo (símbolos) no cuentan.
- El tramo entre dos lavabos estaba dibujado a doble línea y cortado por los símbolos de las piezas: solo quedaban
  trocitos de 4–88 mm. Dos bajadas sin unir de la misma capa, a menos de 2,5 m, con el extremo suelto de un tubo entre
  ellas en línea recta y al menos un 10 % de la línea dibujado, se unen con dos tramos y una te en ese extremo, con la
  pendiente del tubo que llega (las bajadas, más altas).

## Red colgada (15-12-2026)

Con todo lo anterior, la red colgada de la prueba creaba 6 tes de 88: Revit rechazaba 37 tes y 18 codos por el
ángulo. Motivo: cada etiqueta de pendiente valía solo hasta la siguiente te; desde ahí el colector seguía horizontal
(28 recorridos con pendiente y 189 horizontales), así que a cada lado de la te el colector tenía distinta pendiente y no
seguía recto en 3D. `SlopeSolver`: el recorrido sigue recto por el colector en las tes y cruces (`Continue`: el tramo
que sigue a menos de 3°); el ramal es otro recorrido. Si las flechas del colector van en sentidos contrarios a cada lado
de una te (el agua se reparte desde ella), el recorrido se parte en las tes como antes. Fuera de Revit, en ese plano:
de las 87 tes, 2 quedan con el colector a distinta pendiente a cada lado (`Analizar-Codos.ps1` lo cuenta).

Las bajadas de aparatos (`RiserLinks`) y los cruces (`PipeClearance`) solo actúan en redes con pendiente o enterradas:
en las colgadas horizontales (agua, calefacción) movían o creaban tramos que no tocaban (la comparación con los planos
de fontanería lo mostró).

## Comprobado

- Fuera de Revit, con la red enterrada de la prueba: 77 bloques de arqueta o sumidero; ninguna unión queda dentro de
  una arqueta (antes, más de 30). En ese plano no se crea ninguna arqueta desde un texto: todas tienen bloque.
- `DrainageChamberTests`: 15 comprobaciones (medidas escritas, recorte con pendiente, profundidad, sumidero dentro de
  arqueta, contorno, arqueta dibujada con líneas + texto, texto sin dibujo).
- Dentro de Revit: **sin probar**.
