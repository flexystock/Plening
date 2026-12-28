using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Autodesk.Revit.UI;
using CadMepRevit.Commands;

namespace CadMepRevit;

/// <summary>
/// Botones de CAD-REV (del plano CAD a Revit). La pestaña única «TraceBIM» (src\TraceBIM) los pone en su
/// desplegable «CAD-REV». Este DLL ya no crea pestaña propia.
/// </summary>
public static class CadRevRibbon
{
    public const string Name = "CAD-REV";

    /// <summary>
    /// Los cuatro botones, uno por instalación. <paramref name="assemblyPath"/> es el DLL que contiene los comandos
    /// (<paramref name="commands"/>: tuberías, conductos, bandejas, luminarias y equipos) y la clase de disponibilidad.
    /// </summary>
    public static IReadOnlyList<PushButtonData> Buttons(string assemblyPath, IReadOnlyList<Type> commands, string availabilityClass)
    {
        if (commands.Count != 4) throw new ArgumentException("Hacen falta los cuatro comandos de CAD-REV.", nameof(commands));
        // Un botón por instalación, sin campos ni medidas: cada uno lee el plano y modela solo lo suyo. El antiguo
        // «Modelar desde CAD» (ModelFromCadCommand, todo a la vez) y la ayuda (HelpCommand) siguen en el código pero no
        // se muestran en la cinta. El asistente antiguo (ImportCadCommand) se retiró el 10-12-2026.
        string steps = RibbonLanguage.T("1) Elija el plano. 2) Si el proyecto tiene varios niveles, diga en qué planta se modela (es la única pregunta). " +
                             "3) Al final verá un informe: qué se ha modelado, qué no y por qué (y qué botón lo modela), avisos y valores supuestos. " +
                             "Lo que otro botón ya colocó en el mismo sitio no se repite. Ctrl+Z lo deshace todo.",
                             "1) Choose the drawing. 2) If the project has several levels, say which floor to model (the only question). " +
                             "3) At the end a report shows what was modelled, what was not and why (and which button models it), warnings and assumed values. " +
                             "Whatever another button already placed in the same spot is not repeated. Ctrl+Z undoes everything. (Windows and reports are in Spanish.)");
        string L(string es, string en) => RibbonLanguage.T(es, en);
        PushButtonData Button(string id, string text, Type command, string icon, Color color, string tip, string what) =>
            new(id, text, assemblyPath, command.FullName)
            {
                ToolTip = tip,
                LongDescription = what + " " + steps,
                AvailabilityClassName = availabilityClass,
                LargeImage = Icon(icon, color, 32),
                Image = Icon(icon, color, 16)
            };
        return new[]
        {
            Button("CadMep_ModelPipes", L("Tuberías", "Pipes"), commands[0], "TUB", Color.FromRgb(0x1F, 0x6F, 0xC5),
                L("Modela tuberías y bajantes con codos, tes y reducciones. Coloca aparatos, válvulas y equipos de agua.",
                  "Models pipes and stacks with elbows, tees and reducers. Places fixtures, valves and water equipment."),
                L("Aplica diámetros, pendientes y cotas del plano; las tuberías colgadas sin cota siguen el techo (100 mm bajo el forjado). " +
                  "Los encuentros de cuatro tubos quedan para el técnico.",
                  "Applies the drawing's diameters, slopes and levels; suspended pipes without a level follow the ceiling (100 mm below the slab). " +
                  "Four-way pipe encounters are left to the technician.")),
            Button("CadMep_ModelDucts", L("Conductos", "Ducts"), commands[1], "CON", Color.FromRgb(0x6A, 0x3D, 0xB8),
                L("Modela conductos con codos, tes, cruces y reducciones, y coloca rejillas, difusores, compuertas y ventiladores.",
                  "Models ducts with elbows, tees, crosses and reducers, and places grilles, diffusers, dampers and fans."),
                L("Siguen el techo (100 mm bajo el forjado, subiendo o bajando con codos). Sitúa los accesorios a la altura de su red e informa de cada unión.",
                  "They follow the ceiling (100 mm below the slab, stepping up or down with elbows). Accessories go at their network's height; every joint is reported.")),
            Button("CadMep_ModelTrays", L("Bandejas", "Cable trays"), commands[2], "BAN", Color.FromRgb(0xD3, 0x6B, 0x00),
                L("Modela bandejas de cables y tubos eléctricos con sus codos, tes, cruces y reducciones.",
                  "Models cable trays and conduits with their elbows, tees, crosses and reducers."),
                L("Siguen el techo (100 mm bajo el forjado). Para las bandejas y tubos a doble línea se mide el ancho del dibujo. Las uniones salen del tipo del proyecto o de la biblioteca de Revit; el informe dice las que falten.",
                  "They follow the ceiling (100 mm below the slab). Double-line trays and conduits take the drawn width. Fittings come from the project type or Revit's library; the report lists any missing.")),
            Button("CadMep_ModelLighting", L("Luminarias", "Lighting"), commands[3], "LUM", Color.FromRgb(0xC9, 0xA2, 0x00),
                L("Coloca las luminarias (downlights, puntos de luz, tiras LED, emergencias…) y los interruptores y detectores de presencia del plano.",
                  "Places the drawing's light fixtures (downlights, ceiling points, LED strips, emergency lights…), switches and presence detectors."),
                L("Usa la familia del bloque si está en el proyecto o en la biblioteca; si no, una luminaria propia de TraceBIM. Las de techo, a la cota del falso techo o del forjado.",
                  "Uses the block's family if the project or library has it; otherwise a simple TraceBIM fixture. Ceiling ones go at the ceiling or slab height.")),
        };
    }

    public const string IsoRevName = "ISO-REV";

    /// <summary>
    /// Botones de ISO-REV (del isométrico CAD a Revit): Tuberías, Conductos (también ventilación), Climatización y
    /// Electricidad. Cada uno lee del isométrico solo lo de su instalación. Con rejilla de coordenadas se coloca solo; si no,
    /// con un clic. <paramref name="commands"/>: tuberías, conductos, climatización y electricidad.
    /// </summary>
    public static IReadOnlyList<PushButtonData> IsoRevButtons(string assemblyPath, IReadOnlyList<Type> commands, string availabilityClass)
    {
        if (commands.Count != 4) throw new ArgumentException("Hacen falta los cuatro comandos de ISO-REV.", nameof(commands));
        string L(string es, string en) => RibbonLanguage.T(es, en);
        string steps = RibbonLanguage.English
            ? "1) Open the level's plan view. 2) Choose the DWG/DXF, the isometric (e.g. «Vivienda tipo 1A») and the levels. 3) With a coordinate " +
              "grid («X=…», «Y=…») it is placed by itself; otherwise click its stack, riser or panel. What is created stays selected: Move (MV) and " +
              "Ctrl + wheel to rotate if needed. Texts rule: «z=» level, «h=» height, «2 %» slope, «Ø» or «width x height» size, «C2» circuit. " +
              "Report in %LOCALAPPDATA%\\CadMepRevit (in Spanish). Ctrl+Z undoes everything."
            : "1) Abra la planta del nivel. 2) Elija el DWG/DXF y el isométrico (p. ej. «Vivienda tipo 1A») y los niveles. " +
                             "3) Si el isométrico tiene rejilla de coordenadas («X=…», «Y=…»), se coloca solo en su sitio (encima del plano de planta " +
                             "vinculado, si está); si no, haga clic en su bajante, montante o cuadro. Lo creado queda seleccionado: Desplazar (DE) y " +
                             "Ctrl + rueda para girarlo si hace falta. Los textos mandan: «z=» la cota, «h=» la altura, «2 %» la pendiente, «Ø» o " +
                             "«ancho x alto» la medida, «C2» el circuito. Informe en %LOCALAPPDATA%\\CadMepRevit. Ctrl+Z lo deshace todo.";
        PushButtonData Button(string id, string text, Type command, string icon, Color color, string tip) =>
            new(id, text, assemblyPath, command.FullName)
            {
                ToolTip = tip,
                LongDescription = steps,
                AvailabilityClassName = availabilityClass,
                LargeImage = Icon(icon, color, 32),
                Image = Icon(icon, color, 16)
            };
        return new[]
        {
            Button("IsoRev_ModelPipes", L("Tuberías", "Pipes"), commands[0], "TUB", Color.FromRgb(0x0E, 0x8A, 0x6B),
                L("Modela en 3D las tuberías dibujadas en un isométrico (saneamiento; fontanería con agua fría y caliente separadas): tramos, " +
                  "bajadas a los aparatos y bajante, con diámetros, pendientes y alturas de los textos del isométrico.",
                  "Models in 3D the pipes drawn in an isometric (drainage; water supply with cold and hot kept apart): runs, fixture drops and the " +
                  "stack, with the diameters, slopes and heights written in it.")),
            Button("IsoRev_ModelDucts", L("Conductos", "Ducts"), commands[1], "CON", Color.FromRgb(0x0E, 0x6E, 0x8A),
                L("Modela en 3D los conductos de un isométrico dibujados con una línea por eje (ventilación, extracción, impulsión…): tramos con " +
                  "su medida («400x300» o «Ø250»), montantes y «CONDUCTO VERTICAL Ø200» en la planta, el conducto de la campana, las bocas y " +
                  "rejillas dibujadas a su «h» conectadas a su conducto y la campana de cocina (familia o caja con sus medidas).",
                  "Models in 3D the single-line ducts of an isometric (ventilation, extract, supply…): runs with their size («400x300» or «Ø250»), " +
                  "risers, the hood duct, extract valves and grilles at their «h» joined to their duct, and the kitchen hood.")),
            Button("IsoRev_Climate", L("Climatización", "HVAC"), commands[2], "CLI", Color.FromRgb(0x5B, 0x4F, 0xC2),
                L("Modela en 3D la climatización de un isométrico dibujado en volumen: conductos de impulsión y retorno rectangulares con su " +
                  "medida, codos, tes y transiciones, rejillas orientadas a la estancia, fancoil, plénum, ida y retorno de agua y termostato. " +
                  "Las alturas salen de las plomadas discontinuas al suelo.",
                  "Models in 3D an HVAC isometric drawn as boxes: rectangular supply and return ducts with their size, elbows, tees and transitions, " +
                  "grilles facing the room, fan coil, plenum, water flow and return and thermostat. Heights come from the dashed plumb lines.")),
            Button("IsoRev_Electric", L("Electricidad", "Electrical"), commands[3], "ELE", Color.FromRgb(0xC2, 0x8A, 0x0E),
                L("Coloca las tomas, mecanismos, luminarias y el cuadro de un isométrico de electricidad, cada uno a su altura «h» y en la " +
                  "cara del muro más cercano (los de techo, a su altura), con su circuito «C1…» en Comentarios.",
                  "Places the sockets, switches, lights and panel of an electrical isometric, each at its height «h» on the nearest wall face " +
                  "(ceiling ones at their height), with its circuit «C1…» in Comments.")),
        };
    }

    /// <summary>
    /// Botón Mapeado de ISO-REV: reparte las viviendas tipo (sus isométricos) por el mapeado de una planta entera, giradas o en
    /// espejo donde encajan.
    /// </summary>
    public static PushButtonData IsoRevMappingButton(string assemblyPath, Type command, string availabilityClass) =>
        new("IsoRev_Mapping", RibbonLanguage.T("Mapeado", "Floor mapping"), assemblyPath, command.FullName)
        {
            ToolTip = RibbonLanguage.T("Reparte las viviendas tipo por el mapeado de una planta entera: busca dónde encaja cada isométrico tipo (girado o en " +
                      "espejo) comparando su red con la dibujada en el mapeado, y modela en 3D cada vivienda encontrada.",
                      "Spreads the typical dwellings over a whole-floor mapping: finds where each typical isometric fits (rotated or mirrored) by " +
                      "comparing its network with the one drawn in the mapping, and models every dwelling found in 3D."),
            LongDescription = RibbonLanguage.T("1) Abra la planta del nivel, con el mapeado vinculado. 2) Elija la instalación (tuberías, conductos o climatización), " +
                              "el mapeado (DWG/DXF) y los isométricos de las viviendas tipo. 3) Revise el reparto propuesto y pulse Modelar. Las viviendas " +
                              "cuya red no coincide al menos al 80 % con un tipo no se modelan y se listan en el informe. Ctrl+Z lo deshace todo.",
                              "1) Open the level's plan with the mapping linked. 2) Choose the service (pipes, ducts or HVAC), the mapping (DWG/DXF) and the " +
                              "typical isometrics. 3) Check the proposed layout and click Model. Dwellings matching a type by less than 80 % are not modelled " +
                              "and are listed in the report. Ctrl+Z undoes everything."),
            AvailabilityClassName = availabilityClass,
            LargeImage = Icon("MAP", Color.FromRgb(0x2E, 0x7D, 0x32), 32),
            Image = Icon("MAP", Color.FromRgb(0x2E, 0x7D, 0x32), 16)
        };

    /// <summary>Icono sencillo generado en memoria (sin archivos de imagen externos).</summary>
    public static BitmapSource Icon(string text, Color color, int size)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRoundedRectangle(new SolidColorBrush(color), null, new Rect(0, 0, size, size), size / 6.0, size / 6.0);
            var ft = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                text.Length > 2 ? size * 0.36 : size * 0.6, Brushes.White, 1.0);
            dc.DrawText(ft, new Point((size - ft.Width) / 2, (size - ft.Height) / 2));
        }
        var bmp = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);
        bmp.Freeze();
        return bmp;
    }
}
