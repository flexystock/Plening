# Revisión de incongruencias: conductos con tes, ISO-REV, bandejas, informes e instalador (16-12-2026)

Origen: la revisión del 15-12-2026 (incongruencias, fallos parecidos a los arreglados ese día, restos y repeticiones).
Todo comprobado fuera de Revit; **sin probar todavía dentro de Revit**.

## Qué pasaba

- **Tes de conducto que fallaban.** El plan elegía el primer tipo de conducto por orden alfabético con todas sus uniones.
  La plantilla Sistemas en español solo trae conductos redondos «Grifos» (Revit 2024) o «Derivaciones» (2027), que hacen
  los ramales con toma, no con te (unión preferida «Toma»), aunque la familia «M_Te redonda» viene cargada. Los
  rectangulares y ovales tienen «… / Tes» y «… / Injertos». Revit devolvía «failed to insert tee».
- **ISO-REV** no leía los rótulos «125 mmø» (tenía su propia expresión, con el Ø solo delante). Sus rejillas genéricas no
  cambiaban de medida: la de la plantilla la lleva en el tipo (600 x 600) y ISO-REV solo tocaba el ejemplar.
- **ISO-REV › Electricidad** ponía cajas genéricas en los puntos de luz sin familia, aunque CAD-REV ya creaba la luminaria
  propia de TraceBIM.
- **Bandejas** a doble línea de 50–80 mm no se reconocían (el ancho mínimo era 80 mm, el mismo problema que los conductos
  de Ø80).
- **Familias genéricas** solo con nombre español: en un Revit en inglés no se encontraban.
- **Carpeta `Familias`** del complemento: no se creaba al instalar, cada informe decía «Biblioteca no disponible», y al
  reinstalar se borraba con lo que el usuario hubiera copiado.
- **Caché de ISO-REV**: en un Revit sin licencia (modo demostración o visor) no se puede guardar y fallaba sin decirlo.
- **Informes**: la mitad de las líneas repetidas (cada interruptor, cada pieza de unión, cada valor supuesto), mensajes de
  Revit partidos en dos líneas, puntos dobles, elementos que Revit borró contados como modelados, y textos antiguos
  («CadMepRevit2», «el asistente anterior», «Alto de los muros» en Luminarias).

## Qué se ha hecho

| Tema | Cambio | Dónde |
| --- | --- | --- |
| Tes de conducto | `RevitCatalog.TeeDuctTypes`: tipos cuya unión preferida es te y tienen una te en sus reglas (`FittingSetup.MakesTees`, por la API, sin depender del idioma). El plan prefiere esos tipos (`RevitCatalog.TeesFirst` en `AutoPlanner`). Si una sección no tiene ninguno, `FittingSetup.EnsureTeeDuctTypes` crea la copia «… · Tes (TraceBIM)» del primero con la te cargada; los tipos del usuario no cambian. Si no hay te cargada, no se crea la copia y se avisa | `AutoPlanner.cs`, `RevitCatalog.cs`, `FittingSetup.cs`, `ModelFromCadCommand.PrepareProject` |
| «125 mmø» | ISO-REV acepta el Ø delante o detrás; en los dos lectores, un Ø seguido de un número no cierra el número anterior («h=0,45 Ø110» → Ø110) | `IsometricReader.Diameter`, `SizeAnnotations.TrailingDiameterRx` |
| Rejillas de ISO-REV | Mismo método que CAD-REV: tipo «CAD-REV …» con la cara del dibujo y la conexión del conducto más cercano (`MepBuilder.SizeTerminalMm`, compartido) | `IsoHvacPlacer.cs`, `MepBuilder.cs` |
| Luminarias de ISO-REV | Sin ninguna familia de luminaria en el proyecto, luminarias propias Ø200 creadas en memoria antes de la operación | `IsoElectricCommand.PlaceDevices` |
| Bandejas | Ancho mínimo de contorno 45 mm (`PlanDefaults.TrayMinWidthMm`) | `PlanDefaults.cs` |
| Nombres ingleses | Añadidos los que traen las plantillas inglesas de 2024 y 2027: «M_Plain Recessed Lighting Fixture», «M_Downlight», «M_Lighting Switches», «M_Duplex Receptacle», «M_Data Outlet», «M_Telephone Outlet», «M_Lighting and Appliance Panelboard», «M_Conduit Junction Box», «M_Supply Grille», «M_Exhaust Grill», «M_Return Diffuser», «M_Sprinkler»… | `BlockFamilies.cs` |
| Carpeta `Familias` | El instalador la crea vacía y la conserva al reinstalar; si falta, no se avisa | `instalador/Instalador.cs`, `FamilyLibrary.cs` |
| Caché de ISO-REV | Si Revit no deja guardar, se dice una vez en el informe | `IsoPartFamilies.Harvest` |
| Informes | `ModelReport.Counted`/`Tidy`: líneas iguales una vez con «(×N)», mensajes en una línea, sin «..»; lo borrado por Revit, aparte; fuera «CadMepRevit2», «el asistente anterior»; «Alto de los muros» solo con muros | `ModelReport.cs`, `PlacementConfig.cs`, `ModelFromCadCommand.cs` |
| Restos | Quitados `ModelFromCadCommand.BuildWithoutUi` (sin uso) y `Headless.cs`; las DLL se llaman TraceBIM en sus propiedades; carpetas de compilación viejas borradas (no estaban en Git). `ModelScope.EquiposPci` se queda: con él el informe dice qué bloques no coloca ningún botón (cuadros, PCI, tomas) | `Directory.Build.props` |

## Pruebas

- 784 comprobaciones superadas, 0 fallidas (2 nuevas en `DuctFittingGapTests`: «125 mmø» y «h=0,45 Ø110» en ISO-REV y
  CAD-REV, bandeja de 60 mm).
- Comparación de los 36 planos de prueba con la versión del 15-12: ver el informe de la sesión.
- Pendiente en Revit: tes de conducto creadas con el tipo «· Tes (TraceBIM)», rejillas de ISO-REV a medida, luminarias de
  ISO-REV › Electricidad, carpeta `Familias` tras reinstalar, informes agrupados.

## Tarde: rejillas tras la prueba de ventilación en Revit 2024

**Qué pasaba.** En el sótano, las rejillas grandes (825x225) van en la cara de abajo del conducto, dibujadas encima de él
en planta; salían pequeñas y en un costado, o sin conectar («el terminal no apunta a un extremo ni a un costado
inequívoco»). En la planta baja, las bocas (BE-02) se ponían como la rejilla cuadrada de la plantilla y 10 no casaban con
el extremo de su conducto.

**Qué se ha hecho.**
- `NetworkBlockSite.Debajo` (`NetworkBlocks.Associate`): rejilla con el centro dentro del ancho del conducto y lejos de sus
  extremos → debajo. La placa se coloca bajo el eje, a medio alto del conducto más `OwnGrilles.ConnectorOffsetMm`, mirando
  hacia abajo, y se conecta con `MechanicalUtils.ConnectAirTerminalOnDuct` (`ConnectSideTerminal` con salida vertical:
  no compara su cota con la prevista, Revit la sube hasta la cara).
- `Revit/OwnGrilles.cs`: rejilla propia de TraceBIM, creada en memoria desde «Modelo genérico métrico» y pasada a la
  categoría Terminales de aire: placa de la cara del bloque (25 mm) y cuello de la conexión (100 mm, 50 mm menos que la
  cara, mínimo 60) con un conector de conducto «Global» arriba. Redonda si el nombre dice boca, válvula, circular…
  `OwnGrilles.Pregenerate` en el comando, antes de la operación; `BlockFamilies.Prepare` la elige antes que la genérica.
- Al unirla al extremo de un conducto se acerca por el eje hasta `ConnectorOffsetMm` + 25 mm.
- 785 comprobaciones (una nueva: debajo / costado).

**Pendiente.** Ventiladores (VE) siguen siendo cajas sin conexiones: los conductos que llegan a ellos quedan sueltos.

## Tarde (2): informes de luminarias, electricidad y fontanería

- **Luminarias propias como cajas.** Se creaban y se cargaban, pero un documento de familia que nunca se guarda se carga
  con el nombre provisional de Revit («Familia1»…), y luego se buscaban por «TraceBIM Luminaria …». `Revit/OwnFamilies.cs`
  (`LoadUnsaved`) las renombra al cargarlas (y aparta un momento una familia del proyecto que se llame igual). Lo usan
  `OwnLuminaires` y `OwnGrilles`.
- **Ventiladores.** Conectar de verdad una caja con los conductos exige un conector justo donde acaba cada conducto (uno
  distinto por ventilador) y, en un Revit sin licencia, no se pueden guardar familias. En su lugar, los equipos de aire que
  quedan como caja cortan la red (`AutoPlanner.CutAtEquipment`, con `DrainageChambers.CutNetwork`): los conductos acaban en
  su cara y los trozos dibujados enteros dentro (`RemoveOutlines`) no se modelan. En la ventilación de planta baja: 6 codos
  y 2 uniones en línea que caían dentro de las cajas ya no se hacen.
- **Bandejas.** El aviso «Tubos eléctricos: solo tramos rectos» venía de antes de que los tubos llevaran uniones; ahora
  solo cuenta los encuentros sin pieza.
- **Fontanería: colector de contadores.** Casi todas las uniones no creadas (45 codos y 53 tes en una planta) están en un
  detalle muy denso: tubos de 16–32 mm a 20–40 mm, con válvulas dibujadas con líneas y círculos. Se deja como límite
  conocido: ajustarlo a ese dibujo rompería la regla general.
