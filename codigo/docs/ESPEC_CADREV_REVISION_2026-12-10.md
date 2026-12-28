# CAD-REV: revisión con pruebas reales (10-12-2026)

El usuario dejó una lista de cambios y cuatro pruebas reales: saneamiento y fontanería de un sótano, ventilación de un
sótano e iluminación de una planta baja. Los planos y los informes no se guardan en el repositorio.

## Botones quitados (decisión del usuario)

Se han quitado de la cinta y del código:

- CAD-REV › Equipos y PCI;
- Salas técnicas (Contadores de agua, Fontanería, PCI y Electricidad);
- Fontanería (Patinillo, Llaves de local húmedo y Aislamiento RITE);
- Sectorización;
- Planos.

Hay una copia completa de lo quitado (comandos, iconos y pruebas, y la cinta como estaba) en
`Escritorio\eliminado\RevitAutomation_2026-12-10`. También sigue en el historial de Git. (Nota del 16-12-2026: esa copia
se borró el 15-12-2026; lo quitado solo queda en el historial de Git.) El motor de CAD-REV sigue
sabiendo clasificar equipos y PCI; el informe dice que ningún botón los coloca.

## Arreglos

- **Montantes que suben con altura elegida** (prueba 1 y prueba 2: 63 y 15 sin crear). Con la red llevada a la altura
  elegida, el arranque del montante subía con ella, pero su final se quedaba en el nivel de arriba: medía 0 y Revit no lo
  creaba. Ahora llega a la red de la planta de arriba, es decir, al nivel de arriba más la misma altura (decisión del
  usuario). Las bajadas no cambian.
- **Luminarias** (prueba 4). Con una biblioteca sin luminarias redondas, la última genérica era la placa empotrada de
  300x1200, y todos los puntos de luz salían como placas de 1,2 m. Ahora:
  - las genéricas rectangulares solo se usan para placas, pantallas, regletas, 600x600 o 1200;
  - los demás buscan genéricas redondas o focos;
  - si no hay ninguna, quedan como marcador 3D con el tamaño del bloque del CAD, en su sitio (decisión del usuario:
    biblioteca y, si no, caja).
- **Conductos sin rótulo de alto** (prueba 3). Toman el alto del conducto rotulado al que dan continuidad en línea recta.
  Antes llevaban los 200 mm de la capa, y entre un 1300x450 y un 1100x450 salía un 1200x200, con dos reducciones de alto
  sin sentido.
- **Trozos de conducto más cortos que la mitad de su ancho** (cuerpos dibujados de piezas, rejillas o equipos): no se
  modelan como conducto, porque daban codos retorcidos (prueba 3: 3 trozos).
- **Nivel y altura en todos los botones de CAD-REV.**
  - Si se detectan solos (el techo, o el techo para las luminarias), se dice cuáles y se ofrece introducirlos a mano.
  - La altura puesta a mano manda sobre el techo, también para las luminarias de techo.
  - Sin forjado encima, como antes, se pregunta.
- **CAD vinculado o importado.** CAD-REV ya ofrecía la lista de CAD del proyecto con «Otro archivo…»; ahora lo hacen
  también ISO-REV (Tuberías, Conductos, Climatización y Electricidad) y Mapeado. Mapeado deja además elegir el nivel.

- **Accesorio dibujado como caja en mitad de un conducto** (prueba 3, foto «d»).
  - Qué pasaba: los laterales de la caja (compuerta, silenciador…) se leían como dos ramales cortos perpendiculares, y
    un conducto recto de 650 a 700 salía como dos codos solapados y retorcidos.
  - Regla: un trozo perpendicular que cumpla las tres condiciones es el lateral de un accesorio, no un ramal, y no se
    modela:
    - no es más largo que el ancho del conducto;
    - su centro está en la boca del conducto;
    - al otro lado de la caja sigue un conducto en línea.
  - Resultado: el conducto queda recto con su reducción.
  - En la prueba se arreglan tres sitios así.
  - Las conexiones reales a equipos (sin conducto al otro lado) se dejan.

## Revisión de zonas sin modelar (pruebas 1, 2 y 3)

Se dibujó cada plano con lo que la lectura convierte en red. En las tres pruebas, la red cubre todas las tuberías y
conductos del plano. Lo único que queda fuera, a propósito, es esto:

- directrices de rótulos;
- cajas sin rótulo (equipos o plénums);
- la leyenda o cajetín de al lado.

Lo que faltaba en Revit eran los tramos que Revit no pudo crear: los montantes de longitud 0, ya arreglados.

## Comprobado

- 723 pruebas automáticas y los cinco años de Revit sin errores ni avisos.
- Comparación de planos con las cuatro pruebas y los planos sintéticos: solo cambia la de ventilación, que es lo
  buscado. En las otras 34 combinaciones las firmas son idénticas.
- No se ha probado dentro de Revit.

## Pendiente

- Prueba 2 («partes sin modelar y codos innecesarios»). Cada plano trae aparte un dibujo de 8 m de ancho, con leyenda y
  cajetín, que no se modela. Hace falta que el usuario señale qué partes faltan.
- Prueba 3: 7 de 35 rejillas quedan colocadas pero sin conectar.
