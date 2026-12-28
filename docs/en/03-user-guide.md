# 3. User guide

[← Index](../../README.md) · [Español](../es/03-guia-de-uso.md)

The short end-user guide that ships with the add-in is [`codigo/docs/Guia_CadMepRevit.txt`](../../codigo/docs/Guia_CadMepRevit.txt) (Spanish). This page summarises it in English.

## 3.1 Before you start

**Recommended workflow:**

1. **Prepare the project** (only if it was not created from the Sistemas template): TraceBIM › Proyecto › **Preparar proyecto**.
2. **Link the CAD** (Insert › Link CAD).
3. **Model** with the CAD-REV buttons.
4. **Review the report** (`ultimo_informe.txt`).

- **Create the project from Revit's «Sistemas» (Systems) template** (File › New › Project › Sistemas). It is the recommended one: it has pipe, duct, cable tray and conduit types, their systems and all their fittings, with nothing to download. Other templates may lack types or fittings («Fontanería» has no duct fittings; «Arquitectura» or no template has nothing MEP). See [Installation § 2.4](02-installation.md#24-fittings-systems-template-and-optional-families).
- **Project already started from another template** (architectural, construction or your office's): click **TraceBIM › Proyecto › Preparar proyecto** (Prepare project). Revit's Sistemas template is found automatically, whether on C:, D: or your office's template folder (if not found, it asks for it once and remembers it). It copies from Revit's Sistemas template whatever the project is missing (pipe, duct, cable tray and conduit types and systems with their fittings, accessories, lighting and equipment families, tags, title blocks, view templates and insulation types) and adds fittings to the project's types that have none. **It never overwrites anything**: whatever already exists with the same name is kept. One Ctrl+Z undoes it, and the report is saved to `%LOCALAPPDATA%\CadMepRevit\preparar_proyecto.txt`. If you do not click it, the Tuberías, Conductos and Bandejas buttons offer it when something is missing.
- In the CAD drawing, each network should be on its own layer (`AF`, `ACS`, `SANEAMIENTO`, `P-PIPE`, `M-HVAC-DUCT`, `E-POWR-CNDT`…) and drawn with LINE or POLYLINE in model space. If the drawing was pasted with AutoCAD's «Paste as Block» (everything ends up in an «A$C…» block), it is read the same way: there is no need to explode it.
- Recommended: link the same DWG in the project (Insert › Link CAD) so the model stays aligned with the architecture.

## 3.2 Running a CAD-REV button

1. Click the button for the building service (TraceBIM › CAD-REV › …).
2. **Choose the drawing.** If the project has linked or imported CAD files, a list of all of them appears, with their level or view, whether they are visible in the active view and whether their file is found. The one selected in the view comes first, then the visible ones. Everything is placed over the chosen CAD even if it was moved or rotated (`Posición` line in the report).
   - **Model only one zone** (checkbox): after OK, draw a rectangle in the view (click one corner, then the opposite one). Only what falls inside is modelled: runs are cut at the edge, and risers, blocks and lighting fixtures go in if their centre is inside. Texts and dimensions of the whole drawing are still used to read sizes. The active view must be a plan. In the report, whatever is left out is listed as «Fuera de la zona elegida» (outside the chosen zone).
   - **Otro archivo…** (another file) opens the file dialog. It also appears on its own if the project has no CAD, or if the chosen one is an imported CAD (Revit does not keep its path): pick **the same file** that is in the project.
3. Only for Tuberías, Conductos and Bandejas: optionally choose the **DWF of the same drawing** (Cancel if you have none). Its texts are merged with the DWG's to read written sizes. Only model-space DWF 6 (not DWFx).
4. If the project has several levels, choose the **level**. Only in Luminarias, if the drawing holds several whole floors inside blocks and the level name does not say which one, it asks which block goes on the level (or «Todas», if they are zones of the same floor). Blocks of typical rooms or zones (inserted several times, named like «HAB TIPO A», or 12 m or smaller) are not floors: all their luminaires are placed, at every insertion.
   - **Drawing with several floors** (drawn in the same CAD, stacked or side by side, often with schematics and legends next to them): CAD-REV separates them by the empty space between them, names them from their title («Baja», «Primera», «Planta 2», «Sótano», «Cubierta»…) and asks **which floor goes on the level**, proposing the one named like it (level «Planta 1» proposes «Primera»). It also asks **where to place it**: *where it is drawn* (if that level's link is already moved for that floor) or *on top of the floor that sits over the building* (one link for the whole building: aligned by the grid axes or the frame). The choice is remembered for that drawing. **Schematics, legends and tables** drawn apart are never modelled; with a single floor of at least 20 m they are left out too. The report lists everything.
5. At the end a report is shown and the created elements stay selected. **Ctrl+Z** undoes the whole run.

If the drawing has layers or blocks the add-in does not recognise, a «¿Qué es esto?» dialog asks what each one is. The answers are stored in `%APPDATA%\CadMepRevit\reglas_reconocimiento.json` and reused for later drawings.

### ISO-REV: from an isometric drawing to Revit

**TraceBIM › ISO-REV › Tuberías** (pipes), **Conductos** (ducts, also ventilation), **Climatización** (HVAC), **Electricidad** (electrical) or **Mapeado** (a whole floor) models what is drawn in a CAD **isometric**, with no need for a plan drawing of the network. Each button reads only its own service: Tuberías (drainage; water supply with cold and hot water), Conductos (HVAC, ventilation… single-line), Ventilación (also vents and hood), Climatización (ducts drawn as volumes, grilles, fan coil, water and thermostat) and Electricidad (sockets, switches, lights and the panel; see below).

1. Open the **plan view** of the level where the network goes and click the button. Choose the DWG or DXF.
2. Choose the isometric from the list (named after its title, e.g. «Vivienda tipo 1A»). Below it you see what was read: runs, diameters, stacks, fixtures with their height and what is **SUPUESTO** (assumed). Tick the **levels** where it is repeated (by default, the view's level).
   **Several isometrics at once:** if the drawing has several (for example the typical dwellings), tick **«Modelar todos los isométricos de la lista»** (model every isometric in the list): those with a coordinate grid go to their place by themselves and the others ask for one click each (the prompt says which). Everything is undone with one Ctrl+Z. If two isometrics have the same title, they are told apart as «… (1)», «… (2)».
3. **If the isometric has a coordinate grid** (lines labelled «X=-25», «Y=40»… on the floor of the drawing), **it places itself**: every point goes to its plan coordinates, rotated according to the side the isometric was drawn from. The coordinates are those of where the 2D CAD sits: if the service's plan drawing is linked (or imported) in place, the network falls on top of it; if it was linked at another position, it is moved onto it with that offset. If there is no CAD to check against, the coordinates are taken as the project's (Revit's internal origin). No click is needed. Loose stacks (e.g. a BF-2 not joined to the main one) also go to their place.
   **Without a grid**, **click the stack** on the isometric drawn in the linked CAD, **anywhere along it**: the network is placed at the point where it reaches the stack, as drawn. You can also click where the stack goes in the plan (outside the isometric the click is used as it is).
4. The network is modelled on the ticked levels and **stays selected**. If needed, fit it with the mouse without deselecting it:
   - **Move** (`MV`; `DE` in Spanish Revit): click a point of the network (the stack) and click where it goes.
   - **Rotate**: **Ctrl + mouse wheel**, 1° per notch (**Ctrl + Shift + wheel**: 15°), around the stack, to any angle (the isometric is hand-drawn and almost never fits exact 90° rotations). It works while the network stays selected; once deselected, the wheel zooms again. Each rotation is undone with Ctrl+Z; the wheel always rotates the whole network, even if only part of it is still selected. Revit's **Rotate** (`RO`; `GI` in Spanish Revit) also works.

   Elevations, slopes and diameters do not change when you move or rotate it. **Always move or rotate the whole network, as it is left selected**: if something is left out of the selection (or you reselect with a window that misses part of it), Revit stretches the pipes joined to what does not move and very long diagonal pipes appear; Ctrl+Z undoes it. Without a grid, if the isometric has another stack not joined to the main one (e.g. BF-2), it stays where the drawing estimates it: select it and move it into place. For another identical dwelling, copy it (`CO`) or click the button again. One **Ctrl+Z** undoes the whole modelling.

If the project lacks pipe or duct types with their fittings (elbows, tees, transitions), **Preparar proyecto** is offered before placing, as in CAD-REV: without it no fitting is created.

How the isometric is read:

- Lines at 30° and 150° on paper = the two horizontal axes; at 90° = vertical; a horizontal line on paper = a pipe at 45° in plan. Lengths are those of the drawing (full scale).
- **Texts rule**: `z=-0,45` sets the elevation of the labelled point (next to the stack, the elevation where the network reaches it); `h=0,45 m` the drain height of each fixture (with its name above and a leader to its drop); `2 %` the slope; `Ø110` the diameter; `PVC` the pipe type if one has that name. In drainage, slopes rise from the stack towards the fixtures.
- The **stack** is recognised by its layer (VERTICAL, BAJANTE, MONTANTE…) or its label («BF-1 Ø110»). Only this floor's piece is modelled: from 300 mm below the lowest arrival, with the height up to the level above, so repeating it on every floor gives a continuous stack.
- **Coordinate grid**: «X=…» and «Y=…» labels next to the end of each line (or after a short tick in line with it), on any layer; its lines are never taken as pipes. The grid lies on the floor of the plan: each point's real elevation tells where it falls in plan. The report states the grid read and which CAD it was placed on.
- **Water supply with cold and hot water** (layers with AF/AFS and ACS, or FRÍA and CALIENTE): two networks that are never joined to each other even if they touch on paper, each with its own system. A label «AFS Ø16 / ACS Ø16 h=0,55 m» gives the outlet of each at the foot of its drop (the one of its layer nearest the leader) with its diameter. If they are drawn at the same height, hot water goes **100 mm** above cold (recirculation 200 mm), except the outlets, which stay at the labelled height; then no pipe of one may touch a pipe of the other, and any remaining clash is listed in the report with its coordinates. Valves, angle stops and the heat pump are placed (see the next point).
- **Valves, angle stops and heat pump** (water supply):
  - **Shut-off valves**: each symbol of two triangles meeting at the tip on a pipe is placed at its point, **cutting the pipe and connected**, with the pipe's diameter. The label pointing at it («LLAVE DE CORTE GENERAL AFS», «VÁLVULAS DE CORTE BAÑO / COCINA / BOMBA DE CALOR») goes into Comments. It is the same family for all: Autodesk has no different one for each use.
  - **Recessed box**: the square drawn around the main valve is modelled as a generic box around the valve, with the drawn side and 100 mm depth (SUPUESTO, assumed).
  - **Angle stop** at the end of each drop to a fixture, at the labelled height. The pipe ends in it and the outlet faces away from the nearest wall, into the room.
  - **Heat pump**: in its place, with the drawn diameter and height and its base on the floor (SUPUESTO). Its connectors do not match the drawn pipes: connect it by hand.
  - **Hot water above cold** (Spanish building code), 100 mm between axes, even if the drawing puts them at another height.
  - **Families**: the Revit API cannot download them from the «Load Autodesk Family» cloud catalogue. They are searched in the project, in this PC's cache (`%APPDATA%\CadMepRevit\familias_autodesk`, outside the repository) and in the installed library. **Load them once** from Insert › Load Autodesk Family (search «ball valve», «angle valve» and «heat pump»): TraceBIM saves them in the cache and from then on **Preparar proyecto** and ISO-REV load them by themselves in any project. Of the 626 installed Revit templates, the only one with a shut-off valve is the German «BIM_Gebaudetechnik» («Kugelhahn», ball valve): if there is no other, Preparar proyecto and ISO-REV copy it from there, if it is installed on the PC. No template has an angle stop or a heat pump. If one is missing, the report says which and how to load it.
- **Ducts**: size «400x300» (width x height) or «Ø250» (round), each with the project duct type of its shape; no slope; «h=» gives the height of grilles and diffusers; risers are recognised by their layer or label («M-1 600x400», «MONTANTE…»).
- **Drainage joints Revit cannot make as drawn** (Revit does not join four pipes at one point, nor make a 45° tee with an ordinary tee):
  - **Two collectors reaching the stack at the same point**: the larger Ø enters at its elevation; the other goes down with its whole network (twice the stack's Ø, 220 mm for Ø110; its drops to the fixtures get longer and the fixtures do not move) and enters with its own tee.
  - **Floor trap** (bote sifónico: drains, outlet and a lid up to the floor at one point): the part is placed (the floor-trap family if there is one; otherwise a generic Ø110 cylinder, SUPUESTO, from 60 mm below the pipes up to the lid) and the pipes end at its wall.
  - **Branches arriving at 45°** (washing machine, dishwasher, WC…): with a **wye** family in the project, the cache or the library (search «wye», «conexión en Y» or «injerto» in PVC in Insert › Load Autodesk Family; the «double wye» of the Sistemas template does not work, it is a cross), the tee is made with it. Without one, the branch **turns to 90°** just before the collector (an elbow and an ordinary tee, at twice the collector's larger Ø, at least 150 mm); if the branch is too short for two elbows, it leaves at 90° from the foot of its fixture's drop. The collector does not move; only the tee shifts slightly upstream. Every change is in the report.
- Tuberías does not place sanitary fixtures; Conductos and Climatización do place the grilles and vents that are drawn.
- If the reader cannot open the DWG, save it as DXF in AutoCAD and choose the DXF.

Report in `%LOCALAPPDATA%\CadMepRevit\ultimo_informe_isometrico.txt`, with a dated copy of each one in `%LOCALAPPDATA%\CadMepRevit\informes`.

#### ISO-REV › Conductos (ducts and ventilation) and Climatización (HVAC)

Ventilation and general ducts are the same button, **Conductos**: it reads single-line ducts and, when drawn, the vents, grilles and the kitchen hood. If the ducts are drawn as volumes, it reads them like Climatización.

- **Conductos** (single-line, also ventilation and extract): besides the ducts with their «Ø» or «width x height», it reads the risers labelled «CONDUCTO VERTICAL Ø200» (modelled for the floor, like stacks), the hood duct even on its own layer («…_CAMPANA»), the **extract vents** drawn as a square on the ceiling (air-terminal family at the end of its duct, facing down, at the label's «h», and connected) and the **kitchen hood** drawn as a box (family if there is one; otherwise a generic box with its size).
- **Grille plenum:** a short box (shorter than it is wide) next to a grille is modelled as a box with its drawn size, not as a duct: the duct ends against it and nothing has to be moved to join them.
- **Climatización** (ducts drawn **as volumes**, with their edges along the three axes): each duct box becomes a rectangular duct with its width and height (the «200x150» label that matches the drawing rules; a different one only if it sits right on the duct), joined with elbows, tees and transitions. **Heights come from the plumb lines**: the vertical dashed lines that go down from a grille, the fan coil or the thermostat to a cross on the floor; everything else is placed by the pieces it touches. It places the supply and return **grilles** facing the room (away from their duct) and connected when their duct ends at them, the **fan coil** (family or a box with its size), the **plenum** (box), the fan coil's **flow and return water** (pipes with their system; Ø20 ASSUMED if not given) and the **thermostat** on the nearest wall face at its «h».
- Eccentric transitions are modelled concentric (the duct moves a few mm and the report says so). Families are searched like the valves (project, this PC's cache, library); search once in Insert › Load Autodesk Family for «supply grille», «return grille», «exhaust valve», «fan coil» and «kitchen hood».

#### ISO-REV › Mapeado (a whole floor)

**Mapeado** spreads the typical dwellings across the mapping of a whole floor. It uses their isometrics: it finds where each type fits, rotated or mirrored, and models each dwelling in 3D.

1. Open the plan view of the level, with the mapping linked.
2. Click **Mapeado** and choose:
   - the service (pipes, single-line ducts, HVAC or electrical);
   - the **mapping** of that service (DWG or DXF);
   - the **isometrics** of the typical dwellings: several files at once with Ctrl or Shift; if some are in another folder, click «Añadir isométricos de otra carpeta» (add isometrics from another folder) afterwards.
3. Check the proposed distribution (how many dwellings of each type, and how many mirrored) and click **Modelar**.

The network of each type, seen in plan, is compared with the one drawn in the mapping. A dwelling that matches no type by at least 80 % is not modelled; the report lists it as «SIN TIPO» (no type) with its position. One Ctrl+Z undoes everything.

In the report:

- **«REVISAR» (check):** the dwelling only matches between 80 and 90 %. Check on the plan that it is of that type.
- **«Su red es pequeña» (small network):** the type has fewer than 6 runs or less than 6 m (for example, a fan coil with four ducts). Such a network also fits inside another type's dwelling; check that each one is a separate dwelling.
- **«COMÚN A TODAS LAS VIVIENDAS» (common to all dwellings):** what is the same for all of them (family library, position of the mapping) appears once, in the header.

The same type network is never placed twice in one dwelling: a rotated or shifted copy that lies on the lines of a clearly better-matching one is discarded.

#### ISO-REV › Electricidad (electrical)

Places the points of an **electrical isometric**: each socket, switch or light is drawn as a **vertical line from the floor** up to its height, with a label next to its top end, e.g. **«TC SALÓN · C2 · h 0,30»** (what and where, circuit, height in m). They need not be blocks or be on a particular layer.

1. Open the **plan view** of the dwelling's level, click the button and choose the DWG or DXF; if it has several isometrics, choose one.
2. With a coordinate grid, every point goes to its coordinates: on top of the linked electrical plan drawing if they match it (and if its coordinates are rotated or shifted relative to the plan, at any angle, it is fitted by the devices onto its blocks and the report gives the rotation and error, to be checked) or, otherwise, at the project coordinates. Without a grid, click where the panel goes and the rest is placed relative to it.
3. What is placed and how:
   - **TC** (socket), **I / IC / IX** (switch, two-way, intermediate), **AP** (wall light), named **appliances** (oven, hob, washing machine, hood, water heater…) and the **panel**: on the **face of the nearest wall** (also of linked architecture) at the labelled height, facing the room. If there is no wall within 700 mm, it is left free at its height and the report marks it SUPUESTO (assumed).
   - **PL** (ceiling light point) and **DL** (downlight): at the **labelled height** (the ceiling is not searched).
   - **Family**: the one loaded in the project whose name matches the label («toma», «conmutador», «horno», «downlight»…); otherwise the one in the family library or Revit's generic one of its class; an appliance with no family of its own uses a socket (marked generic in the report).
   - If the project lacks electrical families, **Preparar proyecto** is offered (the Sistemas template has «M_Toma doble», «M_Toma de datos», «M_Toma de teléfono» and «M_Luminarias empotradas lisas»; no switches or panels). Whatever still has no family is placed as a **generic box** at its place and height (SUPUESTO), to be replaced later.
   - **No Revit walls** (the architecture is a linked CAD, or comes inside the isometric itself): the nearest CAD line (within 350 mm) acts as the wall. The point goes on it **facing its room**: the room names written on the isometric's floor («COCINA», «SALÓN-COMEDOR»…) are matched to each point by its label («TC SALÓN» to the living room; oven, hob, worktop, hood, fridge, dishwasher and washing machine to the kitchen; bedhead to the nearest bedroom). Without a room, it faces the side it is drawn on.
   - Switches: the one-way (I) looks for the «unipolar» type, the two-way (IC) the «tridireccional» (3-way) and the intermediate (IX) the «cuatro direcciones» (4-way), as Autodesk names them.
   - The linked isometric itself is never used for positioning (its lines match any point): only the plan drawing or another CAD.
   - The **circuit and the label** go into **Comments**, and the circuit also into the family's «Circuito» parameter if it has one.
4. Everything stays selected: Move (`MV`) and Ctrl + wheel if needed. One Ctrl+Z undoes it.

The isometric does not draw conduits or trunking: only the points are placed (conduits drawn in the plan drawing are modelled with **CAD-REV › Bandejas**). Report in `%LOCALAPPDATA%\CadMepRevit\ultimo_informe_isometrico_electricidad.txt`: each point with its family, how it was placed and its coordinates, and those not placed with the reason.

## 3.3 Elevations

- **Pipes:** slopes and written elevations from the drawing, relative to the chosen level. Invert/soffit elevations (C.I., solera, fondo) are converted to the axis using the outer radius. Without any written elevation, the highest point is placed at +2500 mm (suspended) or −600 mm (buried) and flagged `SUPUESTO`.
- **Ducts, trays, conduits:** axis at 2500 mm above the level, then the **ceiling-following rule** places the top 100 mm under the slab above.
- **No slab above** (the project has no floors over the level, nor in links): Tuberías, Conductos and Bandejas ask for the **level and height** of the networks with no elevation in the drawing: **at the elevation of the CAD in Revit** (they sit on the same plane as the CAD and show in the plan view without changing the view range) or at a height above the level. The choice is remembered while Revit stays open; whatever the drawing fixes (elevations and slopes) is kept.
- **Grilles, accessories, equipment:** at the elevation of their run.
- **Other devices** use usual heights, flagged `SUPUESTO`: lighting 2700 mm (wall/emergency 2200), switches 1100, presence detectors 2700, sockets 300, panels 1500, extinguishers 1000, hose reels 1500, call points 1200, sirens 2300, signs 2100, fire detectors 2700.

**Fittings and crossings.** Pipes: elbows, tees and reductions (four-way crosses are left for the technician). Ducts, cable trays and electrical conduits: elbows, tees, crosses and reductions. In drawings exported from Revit, a pipe cut where another passes is a crossing at a different level: it is modelled straight and unjoined, and the report says so. Risers drawn as circles take the diameter of their pipe; a circle smaller than its pipe with no SUBE or BAJA label nearby is not modelled and appears in the report as «REVISAR».

**Cold and hot water in dwellings.** So they do not overlap, the hot water network (ACS and its return) runs **100 mm above** the cold one (under the slab, cold water sits 100 mm lower). Pipes run along the ceiling and **drop to the fixture inlets**: sanitary fixtures (washbasin, WC, shower, sink…), including those inside architecture exported from Revit, have their inlets drawn (a bow-tie of two triangles and an arrow). Each inlet is joined to the nearest water pipe (within 600 mm): if the pipe ends next to it, the drop goes at the end with an elbow; if it runs past, with a tee. WCs, washing machines and dishwashers only get cold water. The drop reaches the height written next to the inlet or, if none, the fixture's standard height, flagged `SUPUESTO` for you to adjust: washbasin and sink 550 mm, bidet 250, WC 200, shower 1000, bath 700, washing machine 800, dishwasher 500, others 600. An inlet with no pipe nearby gets no drop and the report says so. **Shut-off valves** drawn on the pipe (two filled triangles) are placed as in-line valves if there is a pipe valve family; otherwise the pipe stays whole and the report says so. Everything appears under «AGUA FRÍA Y CALIENTE» in the report. If a drop tee does not fit at its point, 12 and 24 cm to each side are tried or, if the pipe ends nearby, its end with an elbow.

**Impossible jogs and stubs (Tuberías only).** Where no fitting fits, drawings sometimes have offsets of a few centimetres: a **Z jog** of up to 75 mm between two parallel runs is straightened (the shorter run is aligned with the other, moving that distance in plan), and a **stub of up to 75 mm joining two pipes drawn a few centimetres apart** (two elbows or tees back to back, a small U) is removed, leaving those pipes unjoined. The report lists both cases with their location for review.

**Refrigerant piping.** In air-conditioning drawings (VRF, splits) each line is the pair of copper pipes and its label gives the sizes in inches: «3/8:5/8» (liquid and gas) or «1/2:3/4:7/8» (liquid, suction and discharge). Tuberías models ONE pipe per line with the outside diameter of the largest (the gas pipe); the liquid pipe is not modelled, and the report says so. Label layers with their leader lines (`…_INDEX`, `…_IDX`, `…_LABEL`) are not pipes. Outdoor units (blocks «…_ODU_…», «UNIDAD EXTERIOR», «CONDENSADORA») are also placed by Tuberías.

## 3.4 Slopes

Draw the slope as text (`2 %`, `i=1,5 %`, `2 ‰`…) with an arrow pointing downhill. Arrows made of lines, triangles, hatches, variable-width polylines, leaders and blocks are recognised. A label applies to the whole run, and at a tee or cross it carries straight on along the main (the branch is another run): the main then has the same slope on both sides of the tee, which Revit needs to create it. If the main's arrows point opposite ways on each side of a tee, each side is its own run. **Drainage chambers, gullies and manholes**: incoming pipes end at the chamber wall (going in just enough for the whole section to touch it, also when they arrive at an angle; pipes the drawing stops a few centimetres short that point at it are extended), with their slope, and no elbow or tee is made inside; when no depth is written, the chamber reaches 10 cm below the lowest pipe (SUPUESTO). A gully inside a chamber: both are modelled. A chamber drawn with lines only is recognised by its text («Arqueta 40x40», «Sumidero», «Pozo»…). Preparar proyecto loads any chamber families found in its libraries. **Fixture drops**: a pipe that ends at the edge of a drop circle (or just short of it) and points at it reaches its centre and joins it; two drops in a row (two washbasins) whose connecting run is drawn in pieces, with the incoming pipe ending between them, are joined with a tee. Nothing is invented without drawn lines between them. **Crossings at the same level**: without elevations in the drawing, each network starts at its assumed height and two networks can cross at the same level; the one already lower moves down as a whole just enough to pass underneath with 5 cm clearance (its slopes do not change). If both have elevations in the drawing, only a warning is given. **45° branches** (branches entering the main at an angle, common in drainage): Revit has no tee for them and the template has no single-branch wye, so the branch turns to 90° just before the main (an elbow and a normal tee); the report lists each one and those with no room. If the pipe type's tee or elbow (for example the fixed-angle drainage PVC ones) does not accept the angle, the template's generic tee or elbow is used for that joint only. Without a valid label, or with ties or conflicting votes, the run stays horizontal and the report says what to check and where.

## 3.5 Families for CAD blocks

1. A family whose name matches the block (drawings exported from Revit are named «Family - Type-…»), from the project or the libraries.
2. **Grilles, extract valves and diffusers** without their family: TraceBIM builds its own («TraceBIM Rejilla 825x225» or «… redonda Ø…»), an air terminal with the block's size and its connection. Drawn over the duct, it goes underneath facing down; beside it, on that side; at its tip, at the end. If it cannot be built, Revit's generic one is used (next item). For other blocks without a family, a **generic** Revit family of the same class (grille, downlight, switch, extinguisher, smoke detector…), preferring families that need no host. Generic **grilles and diffusers** are fitted to their block: the face takes the size in its name («R5_300x150») or, failing that, its footprint in the drawing, and the connection takes the size of the duct it joins (in a new «CAD-REV …» type; before, all of them had the template's 600 x 600 face).
3. **Luminaires** without a family (the library Revit installs has none): TraceBIM creates a simple «TraceBIM Luminaria …» family, round (downlights, spotlights, light points) or rectangular (panels, ceiling lights, strips), sized like the block, from the «Metric Lighting Fixture» family template Revit installs. It is in the Lighting Fixtures category and needs no ceiling. It is not stored anywhere: it is created in memory and loaded straight into the project before modelling, without writing any file (so it also works in an unlicensed Revit in viewer mode, which cannot save). Those loads are outside the operation's single Ctrl+Z. Replace it with the manufacturer's family when you have it (right-click › Select All Instances and change the type).
4. Otherwise a 3D marker (`DirectShape`) with the CAD footprint and no connectors.

Stretched **dynamic** blocks or blocks with another visibility state (AutoCAD stores them as «*U…») are recognised by the name of their original block. **Mirrored** blocks are placed where they are and rotated so that their front faces as in the drawing (Revit does not mirror the family); the report counts them.

Libraries are listed in `%APPDATA%\CadMepRevit\bibliotecas.txt` (one folder per line).

## 3.6 Layer recognition

| Layer name contains | Built as |
|---|---|
| AF, ACS, RACS, SANEAMIENTO, PLUVIALES, FONTANERÍA, PCI, P-PIPE | Pipe (Tuberías) |
| CONDUCTO, CLIMA, IMPULSIÓN, RETORNO, EXTRACCIÓN, VENTILACIÓN, M-HVAC-DUCT | Duct |
| BANDEJA, TRAY, E-CABL-TRAY | Cable tray |
| CONDUIT, CORRUGADO, E-POWR-CNDT, FUERZA | Electrical conduit |
| -IDEN, -ANNO, -NOTE, TEXTOS, COTAS, -RISE | Not built (annotations) |

A layer called `0`, or with a name that says nothing, is not built: rename it. Double-line (outline) drawings are detected automatically and modelled as one run along the axis with the drawn width.

## 3.7 The report

Shown after every button and saved to `%LOCALAPPDATA%\CadMepRevit\ultimo_informe.txt`, with a dated copy in `informes\`:

1. Elements modelled, by system, with family and type.
2. Elements not modelled, with the reason (including «modelled by button …»).
3. Warnings: failed fittings, sizes not applied, DWF not used…
4. Defaults and `SUPUESTO` values.
5. Balance: drawing entities = modelled + not modelled.

Useful sections when checking a result: `Posición`, `UNIONES`, «Pendiente antes y después», «Huecos cerrados», `PENDIENTES`, «ALTURA SEGÚN EL TECHO» and «ACCESORIOS, TERMINALES Y EQUIPOS DE RED».

## 3.8 Other tools

The ribbon follows the order of work: **Proyecto** (Preparar proyecto) → **Del CAD a Revit** (CAD-REV and ISO-REV) → **Anotación** (Etiquetado) → **Documentación** (Exportar). Buttons are greyed out in the family editor.

- **Etiquetado** (tagging, Anotación panel): open the plan, ceiling plan or section and click the button. Tick the categories (pipes, ducts, trays, conduits, lighting, fixtures, equipment, terminals…) and choose a tag for each among those loaded in the project: the same one is used for all (for runs a size/diameter tag is offered first). Choose **selection only** or **whole view**. The tag goes next to its element (runs: parallel and centred; if it does not fit, it slides or switches side); it **never covers** other tags, text, dimensions, runs, walls or families. If there is no room next to the element it moves away with a **leader**, up to the maximum distance (20 mm on paper, editable); if it still does not fit it is not placed and the report says which one (with its Id). Elements already tagged in the view and runs shorter than the minimum (15 cm) are skipped. One Ctrl+Z undoes it. Report in `%LOCALAPPDATA%\CadMepRevit\ultimo_informe_etiquetado.txt`.
- **Exportar** (export, Documentación panel): choose what to export (sheets, sheet sets or views; with search and «Marcar todas»), the formats (PDF one per sheet, combined PDF, DWG, DXF, DGN), the project's DWG setup and the folder. Files are named «{project number}_{number} - {name}» (project number from Manage › Project Information). Folder and formats are remembered per project. If files with those names exist, it asks before overwriting. It does not change the model. Report in `%LOCALAPPDATA%\CadMepRevit\ultimo_informe_exportar.txt`.


## 3.9 Common problems

| Message / symptom | Fix |
|---|---|
| «En este plano no hay nada que modele el botón …» | The drawing belongs to another service; the detail says which button models each layer and block. |
| «El proyecto no tiene tipos de …» | Use the «Sistemas» template, or Manage › Transfer Project Standards. |
| Everything is tiny or huge | Fix the drawing units (UNITS / INSUNITS). |
| Fittings fail | The report says which fitting family the type is missing. The simplest fix: create the project from the **Sistemas** (Systems) template, or bring in its types with **Manage › Transfer Project Standards** ([Installation § 2.4](02-installation.md#24-fittings-systems-template-and-optional-families)). |
