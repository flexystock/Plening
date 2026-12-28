# Lista de comprobación en Revit por botón

Pasarla antes de dar por bueno un instalador. Hace falta porque los fallos más graves de diciembre de 2026 solo se veían
dentro de Revit; ninguna prueba fuera de Revit los detectaba:

- montantes de longitud cero;
- el botón por defecto de una ventana que no existía;
- luminarias genéricas de 1,2 m.

**Cómo:**

- Un proyecto vacío creado con la plantilla **Sistemas**, más uno de la oficina ya empezado.
- Revit 2027 siempre; si da tiempo, también 2024 (net48).
- Planos de prueba: los generados en `ejemplos/`, más un plano real de la oficina (no se sube a Git).
- Después de cada botón: **Ctrl+Z** debe deshacerlo todo de una vez.
- Leer el informe en `%LOCALAPPDATA%\CadMepRevit`.

## Proyecto

- [ ] **Preparar proyecto** en un proyecto de arquitectura. Copia tipos y uniones sin cambiar lo que había; el informe
      `preparar_proyecto.txt` lista lo añadido.

## CAD-REV

- [ ] **Tuberías** (`ejemplos/codos/codos_dificiles.dxf` y un saneamiento real):
  - codos, tes y reducciones creados;
  - las pendientes no cambian;
  - los montantes **suben y bajan** también con altura elegida a mano;
  - cruces sin unir.
- [ ] **Conductos** (`ejemplos/conductos/conductos_dificiles.dxf`):
  - reducciones excéntricas rectas;
  - una caja en mitad del conducto no da codos;
  - las rejillas están a la altura del conducto y conectadas.
- [ ] **Bandejas** (`ejemplos/bandejas/bandejas_dificiles.dxf`): codos, tes, cruces y reducciones de bandeja y tubo.
- [ ] **Luminarias** (`ejemplos/luminarias/luminarias_dificiles.dxf`):
  - en su sitio y con su giro;
  - los puntos de luz nunca salen como placas de 1,2 m;
  - sin familia redonda, salen como caja con su tamaño.
- [ ] En los cuatro botones de CAD-REV:
  - sale la lista de CAD vinculados, con «Otro archivo…»;
  - sale la ventana de nivel y altura;
  - «Introducir a mano» cambia la altura.

## ISO-REV

- [ ] **Tuberías** (saneamiento y fontanería): colocación por coordenadas o con un clic, válvulas, llaves de escuadra y
      bomba de calor.
- [ ] **Conductos** (ventilación):
  - bocas y campana;
  - sin bajadas de 100 mm que Revit invierta.
- [ ] **Climatización**: conductos en volumen, rejillas mirando a la estancia, fancoil, plénum y agua.
- [ ] **Electricidad**: tomas e interruptores en la cara del muro y **mirando a la estancia**, con el circuito en
      Comentarios.
- [ ] **Mapeado** (las cinco instalaciones):
  - reparte en **todos los bloques** del mapeado;
  - espejo correcto;
  - el informe lista las viviendas «SIN TIPO».

## Anotación y documentación

- [ ] **Exportar**:
  - láminas, un conjunto y vistas sueltas;
  - PDF uno por lámina y combinado, DWG, DXF y DGN;
  - nombres «{proyecto}_{número} - {nombre}» y la carpeta recordada al volver a abrir;
  - pregunta antes de sobrescribir.

- [ ] **Etiquetado** (una planta de fontanería y una de electricidad de `TRASPASAR`):
  - con selección y en toda la vista;
  - ninguna etiqueta pisa otra, textos, cotas, tramos, muros ni familias;
  - las apartadas llevan directriz; el informe lista las que no cupieron;
  - lo ya etiquetado no se repite; un Ctrl+Z lo deshace todo.

## Registro

Anotar en `docs/es/07-estado-y-limitaciones.md` la fecha, la versión de Revit y lo que se comprobó, aparte de las
pruebas fuera de Revit.
