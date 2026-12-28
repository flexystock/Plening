# Especificación · Etiquetado (nuevo, 14-12-2026)

Herramienta que se escribirá desde cero a partir de esta especificación. No se usa ni se consulta el código de la
herramienta de etiquetado anterior (retirada el 14-12-2026, venía de otro proyecto). Alcance pedido: **completo**.

## Qué etiqueta

En la **vista activa** (planta, techo o sección), lo **seleccionado** o, si no hay selección, **todo lo visible** de:

| Grupo | Categorías |
|---|---|
| Redes | Tuberías, conductos, bandejas, tubos eléctricos (solo tramos rectos, no uniones) |
| Familias | Luminarias, aparatos sanitarios, terminales de aire, equipos mecánicos y eléctricos, dispositivos (eléctricos, de iluminación, de comunicaciones, de incendios), accesorios de tubería y conducto |

- Etiqueta: la que elija el usuario por categoría entre las **cargadas en el proyecto**; se recuerda por proyecto.
- Lo que ya tiene etiqueta de esa categoría en la vista no se vuelve a etiquetar.
- Tramos más cortos que un mínimo (por defecto 15 cm en el plano real, editable) no se etiquetan.

## Dónde la pone

- **Redes:** en el centro del tramo, paralela a él y leíble (nunca boca abajo), a un lado del eje.
- **Familias:** junto al símbolo, probando posiciones alrededor (derecha, arriba, izquierda, abajo, diagonales).
- **Sin pisar:** otras etiquetas (también las que pone en esta pasada), textos, cotas y el propio elemento o los demás
  elementos modelados de la vista. Si no cabe cerca, se aleja por pasos con **directriz**, hasta una distancia máxima
  (editable). Si no cabe, no se crea y se informa.
- **Tamaño del texto:** el de la familia de etiqueta; no se modifican familias.

## Ventana

Categorías a etiquetar (marcar), etiqueta por categoría, «solo selección / toda la vista», longitud mínima y distancia
máxima de la directriz. Un botón «Etiquetar».

## Al terminar

- Una sola operación: Ctrl+Z lo deshace todo.
- Mensaje e informe (`%LOCALAPPDATA%\CadMepRevit\ultimo_informe_etiquetado.txt`): etiquetados por categoría, con
  directriz, saltados (ya tenían, demasiado cortos) y no colocados (sin sitio), con su Id para buscarlos.

## Pruebas

- Fuera de Revit: la búsqueda de sitio (rectángulos que no se pisan, orden de posiciones, directriz) en
  `CadMepRevit.Tests`, con escenas sintéticas.
- Dentro de Revit: una planta de fontanería y una de electricidad de `TRASPASAR`, con y sin selección.

## Orden de trabajo propuesto

1. Lógica de colocación (pura, con pruebas) y redes.
2. Familias.
3. Ventana, recordar ajustes, informe.
