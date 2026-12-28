<h1 align="center"><img src="docs/marca/TraceBIM-logo.svg" alt="TraceBIM" width="480"></h1>

<p align="center"><a href="README.md">English</a> · <b>Español</b></p>

Complemento para **Autodesk Revit 2023, 2024, 2025, 2026 y 2027** que añade una sola pestaña en la cinta, **«TraceBIM»**, con herramientas para el diseño de instalaciones (MEP). Hasta el 14-12-2026 se llamaba «RevitAutomation». Su motor principal, **CAD-REV**, convierte un plano CAD (DWG/DXF) en un modelo de Revit: tuberías, conductos, bandejas, piezas de unión, luminarias y dispositivos.

> **Recomendación: cree los proyectos con la plantilla «Sistemas» de Revit** (Archivo › Nuevo › Proyecto › Sistemas). Viene con Revit y trae los tipos de tubería, conducto, bandeja y tubo con todas sus uniones, así que no hay que descargar ni instalar ninguna familia. Con otras plantillas pueden faltar uniones ([detalles](docs/es/02-instalacion.md#24-uniones-plantilla-sistemas-y-familias-opcionales)).

## Qué hace

| Panel | Desplegable | Botones |
|---|---|---|
| Proyecto | — | Preparar proyecto (completa un proyecto ya iniciado con lo que le falte de la plantilla Sistemas, sin sobrescribir nada) |
| Del CAD a Revit | CAD-REV | Tuberías · Conductos · Bandejas · Luminarias (del plano DWG/DXF a Revit) |
| Del CAD a Revit | ISO-REV | Tuberías · Conductos (también ventilación: bocas y campana) · Climatización · Electricidad (del isométrico CAD a Revit en 3D, con medidas, pendientes y alturas de sus textos) · Mapeado (reparte las viviendas tipo por una planta entera) |
| Anotación | Etiquetado | Tuberías, conductos, bandejas, tubos y familias, sin solapes y con directriz si hace falta |
| Documentación | Exportar | Láminas, conjuntos y vistas a PDF (uno por lámina o combinado), DWG, DXF o DGN |

Cada operación se agrupa en un solo paso de deshacer (**Ctrl+Z** deshace todo) y termina con un informe de lo modelado, lo no modelado y por qué.

<p align="center"><img src="docs/marca/TraceBIM-Iconos-es.svg" alt="Iconos de la cinta de TraceBIM" width="760"></p>

La cinta muestra sus nombres en español si Revit está en español, y en inglés en cualquier otro idioma (las ventanas e informes van en español). Iconos de la cinta, logotipo y paleta (azul marino `#10233F`, crema `#F5F2E9`, azul grisáceo `#8FAAC7`, ámbar `#FFB450`): [docs/marca](docs/marca/README.md).


## Documentación

| | |
|---|---|
| [1. Visión general](docs/es/01-vision-general.md) | Qué hace cada herramienta y cómo encajan las piezas |
| [2. Descarga e instalación](docs/es/02-instalacion.md) | Descargar el proyecto, preparar el PC, crear el instalador; instalar, actualizar y desinstalar el complemento |
| [3. Guía de uso](docs/es/03-guia-de-uso.md) | Cómo usar CAD-REV y las demás herramientas; informes y archivos de ajustes |
| [4. Desarrollo](docs/es/04-desarrollo.md) | Para quien cambia el código: Git, compilar cada versión de Revit, reglas de código |
| [5. Arquitectura](docs/es/05-arquitectura.md) | Proyectos, flujo de procesamiento y mapa del código |
| [6. Pruebas](docs/es/06-pruebas.md) | Pruebas automáticas fuera de Revit, comparación de planes |
| [7. Estado y limitaciones](docs/es/07-estado-y-limitaciones.md) | Qué está verificado, qué falta comprobar en Revit, límites conocidos |
| [8. Propiedad intelectual](docs/es/08-propiedad-intelectual.md) | Derechos de autor, licencia, componentes de terceros y marcas |

Las especificaciones de diseño y el historial de cambios detallados están en [`codigo/docs/`](codigo/docs/), el documento de traspaso [`codigo/TRASPASO.md`](codigo/TRASPASO.md) y, lo que ya no rige, [`codigo/docs/historico/`](codigo/docs/historico/).

## Inicio rápido

1. Instale **Git**: <https://git-scm.com/download/win>.
2. Abra PowerShell en la carpeta donde quiera guardar el proyecto (en el Explorador, escriba `powershell` en la barra de direcciones) y escriba:

   ```powershell
   git clone https://github.com/VictorHipp/TraceBIM.git
   ```

3. En `TraceBIM\codigo`, doble clic en **`PREPARAR_PC.cmd`**: instala los SDK de .NET 10 y 8 y, si faltan, .NET Framework 4.8 y su Developer Pack.
4. Doble clic en **`CREAR_INSTALADOR.cmd`**: crea `Instalar_TraceBIM.exe` junto a la carpeta `codigo`.
5. Cierre Revit y haga doble clic en **`Instalar_TraceBIM.exe`**.
6. En Revit, cree los proyectos con la plantilla **Sistemas**: ya trae las uniones de tubería, conducto, bandeja y tubo que necesita CAD-REV. Las 12 familias de reserva de `codigo\familias_uniones\` son opcionales ([detalles](docs/es/02-instalacion.md#24-uniones-plantilla-sistemas-y-familias-opcionales)).

Paso a paso: [Descarga e instalación](docs/es/02-instalacion.md). Para cambiar el código: [Desarrollo](docs/es/04-desarrollo.md).

## Estructura del repositorio

```
TraceBIM/
├── README.md / README.es.md     Portada (inglés / español)
├── LICENSE                      Licencia PolyForm Noncommercial 1.0.0
├── docs/
│   ├── en/                      Documentación en inglés
│   └── es/                      Documentación en español
└── codigo/                      Código fuente (solución de Visual Studio CadMepRevit.sln)
    ├── src/                     Proyectos del complemento (TraceBIM, CadMepRevit, CadMepRevit.Core)
    ├── tests/                   Programas de prueba de consola (fuera de Revit)
    ├── instalador/              Proyecto del instalador (Instalar_TraceBIM.exe)
    ├── docs/                    Especificaciones y guía para el usuario final
    ├── ejemplos/, samples/      Planos DWG/DXF sintéticos de prueba
    └── familias_uniones/        Familias de uniones de reserva (no están en Git: contenido de Autodesk)
```

## Autores y colaboradores

| Persona | Aportación |
|---|---|
| Víctor Hipp Murcia ([@VictorHipp](https://github.com/VictorHipp)) | Autor principal y cotitular: el motor **CAD-REV** (Tuberías, Conductos, Bandejas, Luminarias), **ISO-REV** (Tuberías, Conductos, Climatización, Electricidad, Mapeado), Preparar proyecto, Etiquetado, Exportar, la pestaña única y el instalador |
| Santiago Pablo Fragio Moreno ([@flexystock](https://github.com/flexystock)) | Coautor y cotitular. Mejoras de CAD-REV: codos de más de 90°, te de bajante, diagnóstico de codos en el informe, reducciones de conductos, cambio de medida por rótulo en bandejas y tubos eléctricos, luminarias en bloques |

Vea también [Contribuciones](docs/es/08-propiedad-intelectual.md#86-contribuciones).

## Cómo colaborar

Lee [CONTRIBUTING.md](CONTRIBUTING.md) antes de abrir una issue o una pull request, y respeta el [código de conducta](CODE_OF_CONDUCT.md). **Nunca adjuntes planos reales ni datos de clientes.** Los problemas de seguridad se avisan en privado como indica [SECURITY.md](SECURITY.md).

## Licencia

Copyright © 2026 Víctor Hipp Murcia y Santiago Pablo Fragio Moreno, cotitulares. Publicado con la [licencia PolyForm Noncommercial 1.0.0](LICENSE): uso **no comercial** permitido; para cualquier **uso comercial** (empresas, oficinas técnicas, proyectos profesionales) hace falta una licencia comercial de los cotitulares — contacto: **victor.hipp@proton.me**. Los componentes de terceros conservan sus propias licencias; vea [Propiedad intelectual](docs/es/08-propiedad-intelectual.md).

*Autodesk, Revit, AutoCAD, DWG y DWF son marcas registradas o marcas comerciales de Autodesk, Inc. Este proyecto no está afiliado, respaldado ni patrocinado por Autodesk.*
