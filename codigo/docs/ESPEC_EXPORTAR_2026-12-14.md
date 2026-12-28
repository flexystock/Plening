# Especificación · Exportar (nuevo, 14-12-2026)

Herramienta escrita desde cero a partir de esta especificación. No se usa ni se consulta el código de la herramienta
Exportar anterior (retirada el 14-12-2026, venía de otro proyecto).

## Qué hace

Un botón **Documentación › Exportar** abre una ventana para exportar, de una vez:

| Qué | Cómo se elige |
|---|---|
| Láminas | Lista de las láminas del proyecto (número y nombre), con buscador y «Marcar todas / ninguna» |
| Conjuntos de láminas | Lista de los conjuntos guardados en Revit (Imprimir › Configuración de vistas/láminas); marcar un conjunto marca sus láminas |
| Vistas sueltas | Plantas, techos, alzados, secciones, 3D y diseños que se pueden imprimir y no son plantillas |

A los formatos que se marquen (uno o varios):

| Formato | Resultado |
|---|---|
| PDF, uno por lámina | Un PDF por lámina o vista |
| PDF combinado | Un solo PDF con todo lo elegido, en el orden de la lista |
| DWG | Un DWG por lámina o vista, con la configuración que se elija: la de Revit, una guardada en el proyecto, o una de las cuatro normas de capas de Revit (AIA, ISO 13567, BS 1192, CP83) |
| DXF | Igual, con la configuración DWG/DXF del proyecto |
| DGN | Igual, con la configuración DGN del proyecto si la hay |

## Nombres y carpeta

- Nombre: **«{número de proyecto}_{número de lámina} - {nombre de lámina}»**; para vistas sueltas,
  **«{número de proyecto}_{nombre de la vista}»**. El número de proyecto sale de Gestionar › Información del proyecto;
  si está vacío, sin prefijo.
- PDF combinado: **«{número de proyecto}_{nombre del conjunto}»** si se eligió un solo conjunto; si no,
  **«{número de proyecto}_Láminas {fecha}»**.
- Caracteres no válidos en Windows (`\ / : * ? " < > |`) se cambian por «-»; espacios repetidos, uno; sin punto ni
  espacio al final; nombres de más de 150 caracteres se recortan. Si dos salen iguales, el segundo lleva « (2)».
- Carpeta: se elige con «Examinar…» y se recuerda **por proyecto** (`%APPDATA%\CadMepRevit\exportar.json`). La primera
  vez, la carpeta del archivo .rvt; si no tiene, Documentos.
- Si ya existen archivos con esos nombres, se pregunta una vez si sobrescribirlos.

## Al terminar

- Mensaje con lo exportado (cuántos archivos de cada formato), lo que falló y por qué, y la carpeta (con botón para
  abrirla).
- Informe en `%LOCALAPPDATA%\CadMepRevit\ultimo_informe_exportar.txt`.
- No cambia el modelo (no abre transacciones).

## Errores

- Nada elegido o ningún formato: no se cierra la ventana y se dice qué falta.
- Carpeta sin permiso de escritura: se dice y se pide otra.
- Si una lámina o vista falla, se sigue con las demás y el informe dice cuál y el mensaje de Revit.

## Pruebas

- Fuera de Revit: los nombres (prefijo, caracteres no válidos, recorte, repetidos) en `CadMepRevit.Tests`.
- Dentro de Revit (lista de comprobación): las tres formas de elegir, los cinco formatos, nombres y carpeta recordada.
