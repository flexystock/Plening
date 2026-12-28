# familias_uniones — fallback fitting families

**English** · [Español](LEEME.md)

**The installer does NOT carry these families** (or any other Autodesk file) since 2026-12-15: `crear_instalador.ps1` checks it. This folder is only used on your own PC (`preparar_pc.ps1`); on others, copy the families from your Revit into the add-in's `Familias` folder. CAD-REV uses them as the **last-resort library** for elbows, tees, crosses and transitions when neither the project nor the office libraries have any. They are **optional**: with Revit's Sistemas template they are not needed.

## Why the files are not in Git

They are families from the **Autodesk Revit content library** (Spanish metric library), so they are Autodesk's property and are not covered by this project's licence. They are excluded by the root `.gitignore` (`codigo/familias_uniones/*.rfa`). See [Intellectual property](../../docs/en/08-intellectual-property.md).

## The 12 that `PREPARAR_PC.cmd` looks for

If any are missing, `preparar_pc.ps1` looks for them and copies them here (this PC only). It searches the `-Familias` folder, the `REVITAUTOMATION_FAMILIAS` variable and the installed Revit libraries. The original set is:

| File | Fitting |
|---|---|
| `M_Codo - Genérico.rfa` | Generic pipe elbow |
| `M_Te - Genérica.rfa` | Generic pipe tee |
| `M_Cruz - Genérica.rfa` | Generic pipe cross |
| `M_Transición - Genérica.rfa` | Generic pipe transition |
| `M_Codo rectangular - Radio 1.rfa` | Rectangular duct elbow |
| `M_Te rectangular - Recto.rfa` | Rectangular duct tee |
| `M_Cruz rectangular -  Recta.rfa` | Rectangular duct cross (note the two spaces) |
| `M_Transición rectangular - Ángulo 2.rfa` | Rectangular duct transition |
| `M_Codo redondo 1.rfa` | Round duct elbow |
| `M_Te redonda - Recto.rfa` | Round duct tee |
| `M_Cruz redonda - Recto.rfa` | Round duct cross |
| `M_Transición redonda - Ángulo.rfa` | Round duct transition |

## Are they needed?

**Usually not.** If the project is created from Autodesk's **Sistemas** (Systems) template (it ships with Revit), it already has pipe, duct, cable tray and conduit fittings, and CAD-REV uses those. These families are only a fallback for projects with no fittings at all. Revit 2023–2027 does not install them as files, and the «Spain» content pack from the Autodesk Account does not include them either.

Full instructions, with a table of what each template includes: [Download and installation § 2.4](../../docs/en/02-installation.md#24-fittings-systems-template-and-optional-families). If you want them:

1. Open a project created from the **Sistemas** template, preferably in the **oldest Revit version** you will use.
2. **File › Save As › Library › Family** → **«All families»** → an empty folder.
3. Copy the fitting families into the installed add-in's `Familias` folder (`%APPDATA%\Autodesk\Revit\Addins\<year>\TraceBIM\Familias`). `PREPARAR_PC.cmd -Familias '<folder>'` copies the 12 in the table here (on this PC only), by exact name; current templates use other names (for example `M_Codo - Soldado - Genérico`), so copy those by hand. The installer includes none of them.

CAD-REV recognises fitting families by the meaning of their name, in Spanish or English (`Core/FittingNames.cs`), and checks their category and part type when loading them.

There is no need to create the installer again: it never carries these families. On each PC, copy them by hand into its `Familias` folder.
