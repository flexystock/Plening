# CAD-REV: correcciones tras la primera prueba en Revit (14-12-2026)

Primera vuelta de pruebas dentro de Revit (2024) con planos reales. Bien: Preparar proyecto, agua fría y caliente con
bajadas, conductos, bandejas, zona, ISO-REV (salvo Electricidad), Etiquetado y Exportar. Mal: las uniones de
saneamiento, las luminarias y un plano de fontanería con varias plantas. Todo debe funcionar en cualquier PC solo con
lo que instala Revit y lo que genera TraceBIM: nada de bibliotecas ni servidores de una oficina, ni familias de
Autodesk guardadas en el programa.

## 1. Injertos a 45° en saneamiento

**Qué pasaba.** En dos planos de saneamiento se crearon 3 de 90 tes y 3 de 22. Revit respondía «the angle between them
is too small or too large». El análisis fuera de Revit (`Analizar-Codos.ps1`, que ahora lista el ángulo del ramal de
cada te) mostró que 50 de las 90 tes y 12 de las 22 eran **injertos**: ramales que llegan al colector a 45°. Ninguna te
los admite y la plantilla Sistemas no trae una pieza en Y de un ramal (solo una «doble» en 2024).

**Qué se hace (decisión del usuario: girarlos a 90°).** `NetworkBuilder.SquareObliqueTees`, llamado desde `AutoPlanner`
solo para Tuberías desde planta (no ISO-REV, que ya lo hacía con `IsoJoins.SquareObliqueBranches`):

- Un ramal que llega entre 30° y 80° del colector gira a 90° justo antes: un codo en el ramal y la te aguas arriba en el
  colector, a `IsoJoins.StubMm` (dos veces el diámetro mayor, al menos 150 mm).
- El colector no se desvía ni cambia de largo: solo se mueve el punto donde se parte.
- Si lo que queda del ramal en diagonal no da para dos piezas, el ramal sale a 90° desde su otro extremo.
- Si el colector no da para mover la te, se deja como en el plano y el aviso lo dice.
- Los tramos conservan su índice (medidas, sistemas y pendientes siguen valiendo). El tramo nuevo toma la medida del
  ramal. Después se rehacen los encuentros.

Resultado fuera de Revit: red enterrada, 12 de 12 injertos a 90°; red colgada, 28 de 50 (los otros están en zonas con
tramos de pocos centímetros, que siguen en el informe).

## 2. Pieza genérica cuando la del tipo no admite el ángulo

La te sanitaria y el codo de PVC de saneamiento de la plantilla solo admiten ángulos fijos. En `MepBuilder.BuildFittings`,
si Revit rechaza una te o un codo de tubería por el ángulo, se repite esa unión con la te o el codo **genéricos** que
trae la plantilla (`GenericPipeFitting`: familia de su tipo de pieza con «Genéric/Generic» en el nombre), añadiéndolos
como primera regla del tipo solo para esa unión, dentro de la subtransacción. El informe dice «genérica».

## 3. «V» cerradas en la capa de una tubería

Un plano de fontanería tenía en la capa del agua caliente, cada 1,2 m, dos líneas de 10 cm casi juntas unidas por un
extremo: un símbolo. Se leía como tubería que vuelve sobre sí misma (giro de 178°): 22 codos imposibles.
`NetworkBuilder.RemoveFoldedSymbols` quita las parejas de tramos con un giro de 170° o más, de hasta 300 mm y 4 veces
su ancho, con los otros extremos sueltos o unidos solo entre sí. Una vuelta atrás larga no se toca. El informe las
cuenta en UNIONES. En ese plano: 20 quitadas y 0 giros de más de 90°.

## 4. Luminarias sin familia

La biblioteca que instala Revit (2023 a 2027) no trae ninguna luminaria, y la plantilla Sistemas solo un panel de
300×1200. Las 235 luminarias de la prueba salieron como cajas. `OwnLuminaires.Ensure` crea, si no hay familia para el
bloque, una familia «TraceBIM Luminaria redonda Ø…» o «TraceBIM Luminaria …x…» con el tamaño del bloque (redondeado a
10 mm), desde la plantilla de familia «Luminaria métrica» / «Metric Lighting Fixture» que instala Revit (busca en la
carpeta de plantillas de familia del idioma y en las demás: en 2024 la española no la trae). Sin anfitrión, categoría
Luminarias, 60 mm de grueso hacia abajo desde el punto de colocación. Se crea en un archivo temporal que se borra al
cargarla en el proyecto: no se guarda nada en el programa ni en el equipo. Redonda si el nombre lo dice (downlight,
foco…) o la huella es casi cuadrada y de hasta 350 mm.

## 5. Pendiente

- ISO-REV › Electricidad: mecanismos mal girados en la prueba; falta la captura y el isométrico para revisarlo.
- Cruces de tuberías a la misma altura en planta (una tubería atraviesa un codo): siguen sin unir y a la misma cota, como
  hasta ahora; el informe los lista.

## Comprobado

- Fuera de Revit: pruebas automáticas (`BranchSquaringTests`, 9 comprobaciones nuevas), análisis de los planos de la
  prueba y comparación antes/después de todos los planos de CAD-REV de la carpeta de pruebas.
- Dentro de Revit: **sin probar**.
