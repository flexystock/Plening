# Hoja de ruta comercial de TraceBIM

Fecha: 17-12-2026 · Autores: Víctor Hipp Murcia y Santiago Pablo Fragio Moreno · Estado: borrador para decidir

Este documento ordena todo lo necesario para pasar de la herramienta actual a un producto que se vende por suscripción. Las fechas son estimaciones con dedicación parcial de dos personas y se revisan al cerrar cada fase. Los precios y costes son orientativos y hay que comprobarlos antes de decidir.

## 1. Resumen

TraceBIM se venderá **por suscripción** a particulares, estudios y empresas, por paquetes de módulos (CAD, ISO o Completa). Se cobrará a través de un **Merchant of Record** (Paddle o LemonSqueezy), que se encarga del IVA internacional y de las facturas al cliente. La infraestructura empieza en el **servidor Proxmox** propio y se diseña para poder pasar a un VPS sin cambios.

La venta no se abre hasta que haya al menos un módulo verificado dentro de Revit en las cinco versiones. Mientras se pule el producto, se construye en paralelo lo que no depende de él: licencias, pagos, web y legal.

| Fase | Objetivo | Periodo estimado | Criterio para pasar a la siguiente |
| --- | --- | --- | --- |
| 0. Cimientos | Acuerdo entre socios, organización y repositorios | Dic 2026 – Ene 2027 | Acuerdo firmado, tablero y flujo de Git en marcha |
| 1. Producto fiable | Verificar y pulir en Revit el primer módulo | Ene – Mar 2027 | Matriz de pruebas en verde para el módulo de la beta |
| 2. Infraestructura | Servidor, licencias, actualizaciones | Feb – Abr 2027 (en paralelo) | Licencia de prueba activada y renovada de punta a punta |
| 3. Beta cerrada | 5–10 usuarios reales, gratis | Abr – May 2027 | Sin errores bloqueantes durante 4 semanas y testimonios |
| 4. Cobro | Forma jurídica, MoR, planes y textos legales | May – Jun 2027 | Primer pago real de prueba y factura correcta |
| 5. Lanzamiento | Web pública, promoción, venta abierta | Jun – Jul 2027 | Venta abierta y soporte funcionando |
| 6. Crecimiento | Más módulos, empresas, Revit 2028 | 2º semestre 2027 | Revisión trimestral de métricas |

## 2. Punto de partida (17-12-2026)

Estado de cada parte según las especificaciones del repositorio. «Verificado en Revit» significa probado dentro de Revit, no solo con pruebas automáticas.

| Parte | Paquete | Estado |
| --- | --- | --- |
| Preparar proyecto (fase 1) | CAD e ISO | Verificado en Revit por el usuario. Falta en otras versiones y en modelos compartidos |
| CAD-REV › Tuberías | CAD | Verificado en Revit 2027 con planos sintéticos. Probado con planos reales en 2024; correcciones sin volver a probar |
| CAD-REV › Conductos | CAD | Verificado en Revit 2027 con planos sintéticos. Correcciones de ventilación sin volver a probar en Revit |
| CAD-REV › Bandejas | CAD | Verificado en Revit 2027 con planos sintéticos |
| CAD-REV › Luminarias | CAD | Verificado en Revit 2027 con planos sintéticos. Familias propias sin volver a probar |
| ISO-REV (Tuberías, Conductos, Climatización, Electricidad, Mapeado) | ISO | Solo pruebas fuera de Revit |
| Etiquetado | CAD e ISO | Reescrito el 14-12-2026. Sin probar en Revit |
| Exportar | CAD e ISO | Reescrito el 14-12-2026. Sin probar en Revit |
| Instalador | — | Asistente de cinco pasos con logo. Sin firma de código |
| Pruebas automáticas | — | 785 comprobaciones, todas correctas |

Dos limitaciones afectan al plan:

- El Revit 2024 de la oficina funciona en **modo demostración**: no guarda, no exporta y no imprime. Para verificar Exportar y las familias propias hace falta un Revit con licencia completa.
- Las versiones 2023, 2025 y 2026 apenas se han probado dentro de Revit.

## 3. Decisiones tomadas

- **Clientes:** particulares, estudios pequeños y empresas grandes.
- **Modelo de cobro:** suscripción mensual y anual.
- **Pasarela:** se propone Merchant of Record (pendiente de confirmar sus condiciones para un complemento de Revit).
- **Forma jurídica:** por decidir (fase 0, con gestoría).
- **Módulos:** ninguno está listo para vender aún; primero se pulen.
- **Servidor:** Proxmox propio durante el desarrollo, sin dominio al principio.
- **Versiones:** se mantienen las tres últimas versiones del producto; las anteriores tienen que actualizar.
- **Contenido de Autodesk:** nunca se empaqueta (decisión del 15-12-2026), y se mantiene.

## 4. Fases en detalle

### Fase 0 · Cimientos (diciembre 2026 – enero 2027)

Objetivo: que la sociedad entre los dos y la forma de trabajar estén claras antes de invertir más tiempo.

- **Acuerdo de socios por escrito:** porcentajes, titularidad del código, de la marca y del dominio, reparto de ingresos y gastos, dedicación, qué pasa si uno se va, y cómo se toman decisiones. (Ambos, con asesoría)
- **Cita con gestoría:** autónomos, comunidad de bienes o SL; quién factura al MoR; obligaciones de IVA; seguro de responsabilidad civil. (Ambos)
- **Marca:** comprobar «TraceBIM» en OEPM, EUIPO y WIPO, y en los dominios .com/.es; registrar la marca española o europea. (Víctor)
- **Repositorios:** GitHub como fuente única de verdad, con el USB como copia. Crear `tracebim-web` y `tracebim-api` junto al actual. (Víctor)
- **Organización:** tablero de tareas (GitHub Projects), reunión semanal de 30 minutos, documento de decisiones, flujo de ramas y revisión cruzada (sección 6.11). (Ambos)
- **Reparto de áreas** (propuesta): Víctor motor CAD-REV/ISO-REV y pruebas en Revit; Santi licencias, servidor y web. Se ajusta según preferencias.

Entregables: acuerdo firmado, informe de la gestoría, búsqueda de marca, repositorios y tablero.

### Fase 1 · Producto fiable (enero – marzo 2027)

Objetivo: tener un módulo que funcione bien con planos reales en las cinco versiones de Revit.

- **Conseguir un Revit con licencia completa** para pruebas (licencia propia o programa de desarrolladores de Autodesk; consultar condiciones y coste).
- **Matriz de pruebas:** cada botón × cada versión (2023–2027) × planos sintéticos de `ejemplos/` y planos reales anónimos. Una hoja con «correcto / falla / sin probar» por celda.
- **Elegir el módulo de la beta:** probablemente el paquete CAD con CAD-REV Tuberías y Conductos, que es lo más probado. Se decide con la matriz.
- **Pulir** los fallos que salgan, empezando por los que dejan el modelo mal sin avisar.
- **Informe de errores para el usuario:** botón «Enviar informe» que adjunta `ultimo_informe.txt`, la versión de Revit y la de TraceBIM, **eliminando nombres de planos, rutas y textos del cliente**.
- **Guía:** una guía por flujo con un plano de ejemplo descargable, una sección «Qué hacer cuando falla» con los avisos más habituales del informe, y vídeos de 1–2 minutos por botón.
- **Integración continua:** GitHub Actions compila las cinco versiones y pasa las pruebas automáticas en cada cambio.

Entregables: matriz de pruebas en verde para el módulo elegido, guía y vídeos de ese módulo, informe de errores anónimo.

### Fase 2 · Infraestructura (febrero – abril 2027, en paralelo)

Objetivo: que el complemento pueda activarse, comprobar su licencia y avisar de actualizaciones.

- **Servidor en Proxmox:** máquina virtual con Docker; API, PostgreSQL y proxy inverso (Caddy). Publicación sin abrir puertos con Cloudflare Tunnel o Tailscale Funnel. Copias de seguridad automáticas fuera de casa.
- **Dominio y correo:** registrar el dominio en cuanto la marca esté comprobada; correo con el dominio y envío de correos transaccionales (Resend, Brevo o Postmark).
- **Servicio de licencias** (detalle en 6.2): cuentas, licencias, módulos, activaciones por equipo, token firmado, gracia sin conexión.
- **Complemento:** pantalla de activación, comprobación al arrancar Revit, botones desactivados con mensaje claro si no hay licencia para ese módulo.
- **Actualizaciones** (detalle en 6.4): `latest.json`, aviso en Revit, versión mínima obligatoria.
- **Firma de código** del instalador y de las DLL, para que Windows SmartScreen no lo bloquee.
- **Ofuscación** de las DLL (Obfuscar o ConfuserEx), comprobando que no rompe Revit 2026/2027.
- **Decidir construir o comprar** el sistema de licencias: servicio propio en ASP.NET Core frente a Keygen.sh. Recomendación: propio y sencillo, con la firma en el servidor, porque el MoR ya cubre pagos y facturas.

Entregables: licencia de prueba activada, renovada, revocada y usada sin conexión de punta a punta; aviso de actualización funcionando.

### Fase 3 · Beta cerrada (abril – mayo 2027)

Objetivo: probar con usuarios reales antes de cobrar.

- 5–10 usuarios de perfiles distintos: autónomo, estudio pequeño, empresa grande, y distintas versiones de Revit.
- Licencias beta gratuitas que caducan al final de la beta, con descuento de lanzamiento a cambio de opinión y testimonio.
- Canal de contacto directo (correo o grupo) y encuesta al final.
- Medir: errores por ejecución, tiempo ahorrado por plano, módulos más usados, dudas que se repiten (para la guía y la FAQ).
- Validar precios: preguntar cuánto pagarían y qué plan elegirían.

Entregables: lista de errores cerrados, 3 o más testimonios, precios ajustados, FAQ.

### Fase 4 · Cobro (mayo – junio 2027)

Objetivo: poder cobrar legalmente.

- Forma jurídica constituida y alta fiscal.
- Alta en el MoR elegido (Paddle o LemonSqueezy) y aprobación del producto.
- Planes y precios publicados (sección 5).
- Webhooks del MoR → servicio de licencias: alta, renovación, impago, cancelación y reembolso.
- Portal de cliente: licencias, equipos activados, descargas y enlace al portal del MoR para tarjeta y facturas.
- Textos legales: términos de uso (EULA), privacidad, cookies, aviso legal, política de reembolso.
- Seguro de responsabilidad civil profesional, si lo recomienda la gestoría.

Entregables: compra de prueba real, factura correcta, licencia creada y revocada automáticamente.

### Fase 5 · Lanzamiento (junio – julio 2027)

Objetivo: abrir la venta.

- Web pública en español e inglés (sección 6.12).
- Vídeo de demostración «antes/después» con el tiempo ahorrado.
- Campaña en LinkedIn y YouTube; publicaciones en comunidades BIM en español.
- Contacto con colegios profesionales, asociaciones MEP, universidades y escuelas de formación BIM.
- Solicitud de publicación en Autodesk App Store como canal adicional.
- Lista de correo para novedades.

Entregables: venta abierta, primeros clientes de pago, soporte respondiendo en plazo.

### Fase 6 · Crecimiento (segundo semestre de 2027)

- Añadir a la venta los módulos que se vayan verificando (ISO-REV, Etiquetado, Exportar).
- Plan Empresa: licencias flotantes, factura a medida, soporte prioritario.
- Adaptación anual a cada Revit nuevo. Revit 2028 saldrá hacia la primavera de 2027, durante la beta: hay que reservar tiempo entonces para compilar y probar esa versión antes del lanzamiento.
- Migrar el servidor a un VPS si el volumen o la disponibilidad lo piden.
- Formación y certificación de usuarios; servicio de modelado a medida para planos difíciles.
- Licencias académicas.
- Revisión trimestral de precios y métricas.

## 5. Planes y precios (hipótesis para validar en la beta)

Paquetes según la propuesta original:

| Paquete | Incluye |
| --- | --- |
| CAD | Preparar proyecto, CAD-REV (Tuberías, Conductos, Bandejas, Luminarias), Etiquetado, Exportar |
| ISO | Preparar proyecto, ISO-REV (Tuberías, Conductos, Climatización, Electricidad, Mapeado), Etiquetado, Exportar |
| Completa | Todo |

Planes:

| Plan | Para quién | Puestos | Compra | Soporte |
| --- | --- | --- | --- | --- |
| Individual | Autónomos y particulares | 1 usuario, 2 equipos | En la web | Guía, FAQ y correo |
| Estudio | Estudios pequeños | 3–10 puestos con administrador | En la web | Correo con plazo de respuesta |
| Empresa | Empresas grandes | 10 o más, opción flotante | Con contacto previo | Prioritario y formación |

Precios orientativos para contrastar con la competencia y la beta: paquete CAD o ISO 39 €/mes o 390 €/año; Completa 59 €/mes o 590 €/año; Estudio con descuento por puesto; Empresa a medida. Prueba gratuita de 14 días con todo. Descuento para estudiantes y universidades.

Reglas de la suscripción:

- Al cancelar o dejar de pagar, los botones se desactivan; **los modelos creados siguen siendo del cliente** y nada se borra.
- Gracia de 7 días si falla un cobro.
- La suscripción incluye las actualizaciones y las versiones nuevas de Revit.
- Cambio de plan en cualquier momento, con prorrateo del MoR.
- Si Autodesk retira o cambia la API de Revit y TraceBIM deja de funcionar, no hay responsabilidad ni devolución de lo pagado; la suscripción deja de renovarse (sección 6.7).

## 6. Detalle por área

### 6.1 Guía y formación

- Guías por flujo en la web (MkDocs o Docusaurus), con buscador, en español e inglés; partiendo de `docs/es` y `docs/en`.
- Plano de ejemplo descargable por módulo (generados con los casos difíciles de `ejemplos/`, sin datos de clientes).
- «Qué hacer cuando falla»: cada aviso del informe con su causa y su solución.
- Vídeos cortos por botón; GIF para la web.
- Botón de ayuda en la cinta que abre la página correcta.

### 6.2 Licencias

- **Entidades:** cuenta, organización, plan, licencia (módulos, puestos, caducidad), activación (equipo, fecha, última comprobación).
- **Asignación:** por cuenta de usuario con hasta 2 equipos; en Estudio y Empresa, el administrador asigna puestos.
- **Huella del equipo:** combinación estable (identificador de máquina de Windows y otros datos), no solo la MAC; el usuario puede liberar un equipo desde el portal.
- **Comprobación:** al arrancar Revit y una vez al día; el servidor devuelve un token firmado (Ed25519) con módulos y caducidad; la clave pública va en el complemento.
- **Sin conexión:** el token vale 14 días sin conexión; después, aviso y los botones se desactivan hasta conectar.
- **Prueba gratuita:** 14 días, una por cuenta y equipo.
- **Seguridad:** claves de firma fuera del repositorio, límite de peticiones, registro de auditoría.
- **Límite asumido:** un complemento .NET se puede descompilar; la protección retrasa el pirateo pero no lo impide. Prioridad: que pagar sea fácil.

### 6.3 Pagos (Merchant of Record)

- Paddle o LemonSqueezy: venden en su nombre, gestionan IVA e impuestos de cada país, emiten las facturas al cliente y asumen contracargos. Comisión aproximada: 5 % + 0,50 $ por venta.
- Vosotros facturáis al MoR periódicamente.
- El servicio de licencias no depende del MoR: solo recibe «licencia activa / cancelada», para poder cambiar a Stripe en el futuro.
- Antes de elegir: confirmar que aceptan un complemento de Revit, cómo pagan a una empresa española, plazos de cobro y moneda.

### 6.4 Actualizaciones y las tres versiones

- Versionado semántico (1.4.2): mayor por cambios incompatibles, menor por funciones, parche por correcciones.
- El servidor publica `latest.json` con última versión, notas, enlace firmado y **versión mínima soportada**.
- Se soportan las **tres últimas versiones menores**. Al salir una nueva, la más antigua recibe avisos durante 30 días y después deja de validar licencia hasta actualizar.
- Fallos críticos o de seguridad: actualización obligatoria inmediata.
- Aviso en Revit al arrancar, con «Recordar más tarde» y las novedades.
- Más adelante: descarga automática y actualización al cerrar Revit.
- Canal **estable** y canal **beta**.
- Posibilidad de volver a la versión anterior desde el portal.
- Migración de ajustes de `%APPDATA%\CadMepRevit` entre versiones.

### 6.5 Errores y soporte

- Botón «Enviar informe» opcional, anónimo (sin nombres de planos, rutas ni textos del cliente).
- Registro de errores en el servidor (Sentry autohospedado o propio), opcional para el usuario.
- Correo de soporte con plazos por plan; FAQ que crece con las dudas repetidas.
- Matriz de pruebas antes de cada versión; pruebas automáticas en cada cambio.
- Métricas de uso opcionales: botones usados, duración, ejecuciones sin avisos.

### 6.6 Arquitectura

| Componente | Propuesta | Dónde |
| --- | --- | --- |
| API de licencias y actualizaciones | ASP.NET Core (mismo lenguaje que el complemento) | Proxmox, contenedor |
| Base de datos | PostgreSQL con copias diarias externas | Proxmox, contenedor |
| Proxy y HTTPS | Caddy | Proxmox |
| Exposición sin abrir puertos | Cloudflare Tunnel o Tailscale Funnel | — |
| Web y guía | Astro o Next.js estático | Cloudflare Pages o Netlify |
| Descargas | Almacenamiento de objetos o el propio servidor, con enlaces firmados | — |
| Correo | Resend, Brevo o Postmark | Servicio externo |
| Pagos | Paddle o LemonSqueezy | Servicio externo |

Riesgo principal: si el servidor de casa se cae, nadie valida la licencia. Por eso la gracia sin conexión de 14 días es obligatoria, y conviene tener preparada la migración a un VPS (unos 5–10 €/mes).

### 6.7 Legal

- Acuerdo de socios (fase 0).
- Forma jurídica y fiscalidad (fase 0 y 4).
- Términos de uso: licencia de uso, límites, sin garantía de resultado, responsabilidad limitada; **el técnico revisa el modelo**, como ya indican los «SUPUESTO» del informe.
- **Dependencia de Autodesk** (decisión del 17-12-2026), en los términos y condiciones: TraceBIM funciona sobre la API de Revit, que es de Autodesk. Si Autodesk retira, cierra o cambia esa API, o cambia sus condiciones de forma que TraceBIM deje de funcionar o no pueda seguir distribuyéndose, los titulares no se hacen responsables y **no se devuelve el importe ya pagado**. La suscripción simplemente no se renueva. Hay que hacer revisar la redacción a un abogado: con consumidores (particulares), la ley española y europea puede anular una cláusula que excluya todo reembolso. Con empresas y profesionales suele valer tal cual.
- Privacidad (RGPD): qué datos se guardan (cuenta, equipos, pagos a través del MoR, informes anónimos), base legal, plazos, encargados de tratamiento.
- Cookies y aviso legal de la web.
- Marca: registro de «TraceBIM».
- Autodesk: no empaquetar su contenido; usar «Revit» solo de forma descriptiva con el aviso de marca; revisar las condiciones de Autodesk App Store.
- Dependencias: revisar las licencias de ACadSharp y de todos los paquetes NuGet para uso comercial.
- Licencia del código: la PolyForm Noncommercial del repositorio sigue valiendo para el código; la venta se rige por los términos de uso.

### 6.8 Publicación y promoción

- Propuesta de valor: «del CAD a Revit en minutos, revisando solo lo que avisa el informe».
- Vídeo de demostración con cronómetro; casos de uso con permiso y sin nombres de clientes.
- LinkedIn, YouTube, comunidades BIM en español, Autodesk App Store.
- Colegios profesionales, asociaciones MEP, universidades y escuelas de formación BIM.
- Webinars mensuales en el lanzamiento.
- Programa de primeros usuarios con descuento.
- Lista de correo desde ya, aunque no se venda todavía.
- Hoja de ruta pública y registro de cambios en la web.

### 6.9 Económico y financiero

Costes orientativos (a confirmar):

| Concepto | Coste aproximado |
| --- | --- |
| Dominio | 10–20 €/año |
| Correo con dominio | 0–6 €/mes por buzón |
| VPS (si se migra) | 5–10 €/mes |
| Certificado de firma de código | 100–400 €/año |
| Registro de marca en España (una clase) | unos 150 € |
| Gestoría | 50–150 €/mes |
| Constitución de SL (si se elige) | 300–1.000 € |
| Seguro de responsabilidad civil | 300–800 €/año |
| Revit con licencia para pruebas | consultar a Autodesk |
| Comisión del MoR | unos 5 % + 0,50 $ por venta |

- Calcular el punto de equilibrio: cuántas suscripciones cubren los costes fijos.
- Definir reparto de ingresos y fondo de reinversión en el acuerdo de socios.
- Consultar ayudas: Kit Digital, ENISA, CDTI y programas autonómicos.
- Precio basado en el valor: horas ahorradas por plano por coste por hora del técnico.

### 6.10 Claude y agentes

- Un `CLAUDE.md` por repositorio con sus reglas (ya existe en el complemento).
- Agentes y tareas propuestas:
  - **Revisor de código:** revisa cada cambio antes de unirlo.
  - **Documentación:** mantiene la guía en español e inglés a la vez.
  - **Pruebas:** compila las cinco versiones, pasa las pruebas y compara planos.
  - **Notas de versión:** redacta novedades y registro de cambios.
  - **Soporte:** borradores de respuesta a clientes y actualización de la FAQ.
  - **Dependencias y seguridad:** avisa de paquetes con vulnerabilidades.
- Tareas programadas: copias, comprobación de enlaces de la web, resumen semanal del tablero.
- Límite: ningún agente publica, despliega a producción, cobra, reembolsa ni cambia textos legales sin aprobación de una persona.

### 6.11 Organización entre Víctor, Santi y Claude

- Áreas con responsable claro para no tocar los mismos archivos a la vez.
- Ramas por tarea y pull requests con revisión del otro socio y de Claude; `main` siempre compila.
- GitHub como fuente de verdad; el USB queda como copia de seguridad.
- Tablero con columnas: Ideas, Pendiente, En curso, En revisión, Hecho.
- Reunión semanal: qué se hizo, qué se hará, qué bloquea.
- Documento de decisiones con fecha y motivo.

### 6.12 Web

- Repositorios: `TraceBIM` (complemento, privado), `tracebim-api` (licencias y pagos, privado), `tracebim-web` (web y guía).
- Diseño en Figma con la paleta de la marca: azul marino #10233F, crema #F5F2E9, azul grisáceo #8FAAC7, ámbar #FFB450.
- Páginas: inicio, módulos, precios, guía, descargas, novedades, contacto y legales; portal de cliente.
- Español e inglés desde el principio.
- Desarrollo con Claude a partir de los diseños de Figma; publicación automática en cada cambio de `main`.

## 7. Riesgos

| Riesgo | Impacto | Medida |
| --- | --- | --- |
| Desacuerdo entre socios | Alto | Acuerdo firmado en la fase 0 |
| Producto sin verificar en todas las versiones | Alto | Matriz de pruebas y beta antes de vender |
| Sin Revit con licencia para probar | Alto | Resolverlo al inicio de la fase 1 |
| Servidor casero caído | Medio | Gracia de 14 días y migración a VPS preparada |
| Cambios del API de Revit cada año | Medio | Tiempo reservado cada primavera |
| Pirateo | Medio | Token firmado, ofuscación y precio razonable |
| Fuga de datos de clientes | Alto | Informes anónimos y confidencialidad como hasta ahora |
| Autodesk retira o restringe la API de Revit | Alto | Cláusula de no responsabilidad ni reembolso en los términos; suscripción sin permanencia |
| Rechazo del MoR | Medio | Confirmar antes; Stripe como alternativa |
| Error en un modelo que acaba en obra | Alto | Términos de uso, avisos «SUPUESTO» y seguro |
| Falta de tiempo con dedicación parcial | Medio | Fases cortas, prioridades claras y ayuda de agentes |

## 8. Decisiones pendientes

| Decisión | Quién | Cuándo |
| --- | --- | --- |
| Forma jurídica | Ambos, con gestoría | Fase 0 |
| Porcentajes y reparto en el acuerdo de socios | Ambos | Fase 0 |
| Reparto de áreas de trabajo | Ambos | Fase 0 |
| Paddle o LemonSqueezy | Ambos | Fase 2 |
| Licencias propias o Keygen.sh | Santi | Fase 2 |
| Módulo de la beta | Víctor | Fase 1 |
| Precios definitivos | Ambos | Fin de la fase 3 |
| Cuándo migrar a VPS | Santi | Fase 5 o 6 |

## 9. Métricas

- Producto: porcentaje de ejecuciones sin errores; uniones creadas frente a previstas; tiempo ahorrado por plano.
- Negocio: pruebas gratuitas iniciadas, conversión a pago, ingresos mensuales recurrentes, bajas mensuales.
- Soporte: consultas por semana, tiempo de respuesta, dudas repetidas.

## 10. Próximas dos semanas

1. Leer juntos esta hoja de ruta y ajustar fases y fechas.
2. Pedir cita con una gestoría con las preguntas de la fase 0.
3. Buscar «TraceBIM» en OEPM, EUIPO y dominios.
4. Crear el tablero de tareas y cargar las tareas de las fases 0 y 1.
5. Averiguar cómo conseguir un Revit con licencia completa para pruebas.
6. Empezar la matriz de pruebas con los planos de `ejemplos/`.
7. Redactar la especificación de licencias (`docs/ESPEC_LICENCIAS_Y_PLANES_*.md`) antes de escribir código.
