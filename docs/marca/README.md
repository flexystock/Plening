# Marca de TraceBIM

Logotipo, icono e iconos de la cinta de Revit. Son obra propia de los autores de TraceBIM (no contenido de Autodesk) y están bajo la misma licencia que el resto del repositorio.

<p align="center"><img src="TraceBIM-logo.svg" alt="TraceBIM" width="420"></p>

## Paleta

| Color | Hex | Uso |
|---|---|---|
| Azul marino | `#10233F` | Fondo del logotipo, cabecera del instalador, fondo de los iconos |
| Crema | `#F5F2E9` | «Trace», capa superior del símbolo |
| Azul grisáceo | `#8FAAC7` | Capa intermedia, pasos hechos del instalador |
| Ámbar | `#FFB450` | «BIM», capa inferior, botones principales |

## Archivos

| Archivo | Qué es | Dónde se usa |
|---|---|---|
| `TraceBIM-logo.svg` / `.png` | Logotipo completo | README, cabecera del instalador (`codigo/instalador`) |
| `TraceBIM-favicon.svg` / `.png` | Símbolo solo (capas) | Origen del icono |
| `TraceBIM.ico` | Icono de Windows (16–256 px) | `Instalar_TraceBIM.exe` y su ventana |
| `TraceBIM-Iconos-es.svg` / `TraceBIM-Icons-en.svg` | Hoja con los 14 iconos de la cinta a 16 y 32 px, en español y en inglés (hecha con los SVG de `iconos/`) | README en español / en inglés |
| `TraceBIM-Iconos.png` | La misma hoja, original del diseño (en español) | Referencia |
| `iconos/*.svg` | Originales de los iconos de la cinta | Los PNG de 16 y 32 px están en `codigo/src/TraceBIM/Icons` |

Para cambiar un icono de la cinta: sustituya `codigo/src/TraceBIM/Icons/<id>-16.png` y `<id>-32.png` (los dos tamaños son obligatorios) y su SVG aquí, y vuelva a crear el instalador.

<p align="center"><img src="TraceBIM-Iconos-es.svg" alt="Iconos de la cinta de TraceBIM" width="760"></p>
