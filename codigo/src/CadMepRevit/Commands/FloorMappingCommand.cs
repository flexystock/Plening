using System.Text;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using CadMepRevit.Core;
using CadMepRevit.Revit;
using CadMepRevit.Ui;
using WF = System.Windows.Forms;

namespace CadMepRevit.Commands;

/// <summary>
/// ISO-REV · Mapeado: reparte las viviendas tipo (sus isométricos) por el mapeado de una planta entera.
/// <list type="number">
/// <item>Se elige la instalación (tuberías, conductos de una línea o climatización), el mapeado de la planta (DWG/DXF, el
/// mismo que esté vinculado en el proyecto) y los isométricos de las viviendas tipo.</item>
/// <item><see cref="FloorMapping"/> busca dónde encaja cada tipo, girado o en espejo, comparando su red en planta con la
/// dibujada en el mapeado. Cada vivienda se queda con el tipo que mejor encaja; por debajo del 80 % no se modela y se
/// avisa.</item>
/// <item>Se modela cada vivienda encontrada con el motor de ISO-REV (un solo Ctrl+Z) sobre el mapeado vinculado.</item>
/// </list>
/// </summary>
public class FloorMappingCommand : IsometricCommand
{
    private IsoMode _mode = IsoMode.Tuberias;
    protected override MepKind Kind => _mode == IsoMode.Tuberias ? MepKind.Tuberia : MepKind.Conducto;
    protected override IsoMode Mode => _mode;
    private static string? _lastFolder;

    public override Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        const string title = "ISO-REV · Mapeado";
        var uidoc = commandData.Application.ActiveUIDocument;
        if (uidoc?.Document is not { IsFamilyDocument: false, IsReadOnly: false } doc)
        {
            Messages.Error("No hay un proyecto de Revit editable abierto.", "Abra el proyecto y vuelva a pulsar el botón.");
            return Result.Cancelled;
        }
        if (doc.ActiveView is not ViewPlan planView || planView.GenLevel is null)
        {
            Messages.Error("La vista activa no es una planta.", "Abra la planta del nivel del mapeado (con el mapeado vinculado) y vuelva a pulsar el botón.");
            return Result.Cancelled;
        }

        // 1 · Instalación.
        var kinds = new[] { "Tuberías (saneamiento, fontanería)", "Conductos de una línea (ventilación, extracción)", "Climatización (conductos dibujados en volumen)",
                            "Electricidad (tomas, mecanismos, luminarias y cuadro)" };
        using (var choice = new ChoiceForm(title,
                   "¿Qué instalación se reparte? Elija después el mapeado de esa instalación y los isométricos de sus viviendas tipo.", kinds))
        {
            if (choice.ShowDialog() != WF.DialogResult.OK || choice.SelectedIndex < 0) return Result.Cancelled;
            if (choice.SelectedIndex == 3) return ExecuteElectric(commandData, ref message, doc, uidoc, planView, title);
            _mode = choice.SelectedIndex switch { 1 => IsoMode.Conductos, 2 => IsoMode.Climatizacion, _ => IsoMode.Tuberias };
        }

        // 2 · Mapeado de la planta e isométricos tipo.
        var mapPath = CadChoice.Pick(doc, uidoc, title, () => AskFiles("Elija el MAPEADO de la planta (DWG o DXF)", multiple: false).FirstOrDefault());
        if (mapPath is null) return Result.Cancelled;
        var typePaths = AskTypeFiles();
        if (typePaths.Count == 0) return Result.Cancelled;
        if (CadChoice.PickLevel(doc, planView.GenLevel, title) is not { } mapLevel) return Result.Cancelled;

        CadDrawing map;
        var types = new List<IsoView>();
        try
        {
            map = CadReader.Read(mapPath);
            LayerPlanning.FixImplausibleUnits(map);
            foreach (var file in typePaths)
            {
                var d = CadReader.Read(file);
                LayerPlanning.FixImplausibleUnits(d);
                types.AddRange(_mode switch
                {
                    IsoMode.Climatizacion => IsoBoxReader.Read(d),
                    IsoMode.Conductos => IsoBoxReader.ReadDucts(d),
                    _ => IsometricReader.Read(d, k => k == MepKind.Tuberia)
                });
            }
        }
        catch (Exception ex)
        {
            Messages.Error("No se ha podido leer un plano: " + ex.Message,
                "Ábralo en AutoCAD y guárdelo como DXF (Archivo › Guardar como › DXF de AutoCAD), y vuelva a pulsar el botón eligiendo el DXF.");
            return Result.Cancelled;
        }
        if (types.Count == 0)
        {
            // ¿Son isométricos de electricidad, elegidos con otra instalación? Entonces se sigue como Mapeado de electricidad.
            int electric = 0;
            try { electric = typePaths.Sum(f => { var d = CadReader.Read(f); LayerPlanning.FixImplausibleUnits(d); return IsoElectricReader.Read(d).Count; }); }
            catch { electric = 0; }
            if (electric > 0)
            {
                Messages.Info($"Los isométricos elegidos son de ELECTRICIDAD ({electric} viviendas tipo).",
                    "Se sigue como Mapeado de electricidad (la opción «Electricidad» de la primera ventana), con el mismo mapeado y los mismos isométricos.");
                return ExecuteElectric(commandData, ref message, doc, uidoc, planView, title, mapPath, typePaths);
            }
            Messages.Info("No se ha encontrado ninguna vivienda tipo en los isométricos elegidos.",
                "Compruebe que son isométricos de la instalación elegida (los mismos que lee ISO-REV con su botón).");
            return Result.Cancelled;
        }

        // 3 · Dónde va cada vivienda.
        var floor = FloorMapping.ReadFloor(map, Kind);
        var notes = new List<string>();
        var matches = FloorMapping.Find(floor, types, notes);
        var uncovered = FloorMapping.Uncovered(floor, matches, types);
        string Name(IsoView v) => v.Title.Length <= 70 ? v.Title : "…" + v.Title.Substring(v.Title.Length - 68);
        var summary = new StringBuilder();
        foreach (var g in Enumerable.Range(0, types.Count))
        {
            int n = matches.Count(m => m.View == g), mirrored = matches.Count(m => m.View == g && m.Mirrored);
            int doubtful = matches.Count(m => m.View == g && m.Score < FloorMapping.SureScore);
            summary.AppendLine(n == 0 ? $"• {Name(types[g])}: no encaja en ninguna vivienda (menos del {FloorMapping.MinScore:P0} de su red coincide con el mapeado)."
                                      : $"• {Name(types[g])}: {n} vivienda(s){(mirrored > 0 ? $", {mirrored} en espejo" : "")}" +
                                        (doubtful > 0 ? $"; {doubtful} encajan solo entre el {FloorMapping.MinScore:P0} y el {FloorMapping.SureScore:P0}: revíselas (se marcan «REVISAR» en el informe)" : "") + ".");
            if (n > 0 && FloorMapping.IsSmallNetwork(types[g], out int typeRuns, out double typeLengthMm))
                summary.AppendLine($"  Su red es pequeña ({typeRuns} tramos, {typeLengthMm / 1000:0.0} m): puede encajar dentro de la red de una vivienda de otro tipo. " +
                                   "Compruebe en la planta que cada una es una vivienda de ese tipo.");
        }
        if (uncovered.Count > 0)
            summary.AppendLine($"• {uncovered.Count} vivienda(s) o zona(s) del mapeado con red dibujada no coinciden con ningún tipo y NO se modelan " +
                               "(suelen ser las de las esquinas, con cambios): falta su isométrico. Se listan en el informe.");
        if (matches.Count == 0)
        {
            Messages.Info("Ninguna vivienda tipo encaja en el mapeado.", summary + "\nCompruebe que el mapeado es de la misma instalación que los isométricos " +
                "y que tiene la red dibujada en planta (en capas de esa instalación).", string.Join("\n", notes));
            return Result.Cancelled;
        }
        if (!Messages.Confirm($"Se van a modelar {matches.Count} viviendas en el nivel «{mapLevel.Name}».", summary.ToString(), "Modelar"))
            return Result.Cancelled;
        if (!ProjectPreparer.OfferBefore(doc, _mode == IsoMode.Tuberias ? ModelScope.Tuberias : ModelScope.Conductos, out string? prepareNote))
            return Result.Cancelled;

        // 4 · Colocación: del mapeado (mm) al proyecto, por el mapeado vinculado; si no está, en coordenadas del proyecto.
        double unitToMm = DrawingUnits.ToMillimeters(map.HeaderUnit ?? DrawingUnit.Milimetros);
        var (cadToProject, cadNote, _) = CadPlacement.Find(doc, mapPath, map, unitToMm);
        var cad = cadToProject ?? Transform.Identity;
        var placed = new List<(IsoView View, Transform Placement, string AnchorNote, string CadNote, bool ByCoordinates, string AnchorName)>();
        int index = 0;
        foreach (var m in matches)
        {
            index++;
            var type = types[m.View];
            string where = $"vivienda {index} ({m.Center.X / 1000:0.0}; {m.Center.Y / 1000:0.0}) m del mapeado";
            var view = m.Mirrored ? type.Mirrored($"{type.Title} · {where} (espejo)") : type.Renamed($"{type.Title} · {where}");
            // Punto local (pies) → girado (espejo ya aplicado a la red) → desplazado en el mapeado → proyecto.
            var rotation = Transform.CreateRotation(XYZ.BasisZ, m.AngleDeg * Math.PI / 180);
            var shift = Transform.CreateTranslation(new XYZ(m.Dx / 304.8, m.Dy / 304.8, 0));
            var placement = cad.Multiply(shift).Multiply(rotation);
            placed.Add((view, placement,
                $"Mapeado: {Name(type)} encaja aquí al {m.Score:P0}{(m.Mirrored ? ", en espejo" : "")}, girada {m.AngleDeg:0.#}°." +
                (m.Score < FloorMapping.SureScore ? " REVISAR: encaje justo; compruebe en la planta que es una vivienda de este tipo." : ""),
                cadNote, true, m.Mirrored ? "vivienda en espejo" : "vivienda"));
        }

        var log = new StringBuilder();
        log.AppendLine(title.ToUpperInvariant());
        log.AppendLine($"Fecha: {DateTime.Now:yyyy-MM-dd HH:mm}");
        log.AppendLine($"Mapeado: {Path.GetFileName(mapPath)}");
        log.AppendLine($"Isométricos tipo: {string.Join("; ", typePaths.Select(Path.GetFileName))}");
        log.AppendLine($"Nivel: {mapLevel.Name}.");
        if (map.UnitCorrection.Length > 0) log.AppendLine(map.UnitCorrection);
        if (prepareNote is not null) log.AppendLine(prepareNote);
        log.AppendLine();
        log.AppendLine("REPARTO");
        log.Append(summary);
        foreach (var (x, y, length) in uncovered)
            log.AppendLine($"  SIN TIPO (no modelada): vivienda o zona del mapeado en ({x / 1000:0.0}; {y / 1000:0.0}) m con {length / 1000:0.0} m de red dibujada que no " +
                           "coincide con ninguno de los isométricos tipo elegidos (las de las esquinas suelen ser una variante con cambios). " +
                           "Si tiene su isométrico, añádalo a los isométricos tipo y repita: se modelará como un tipo más.");
        foreach (var n in notes) log.AppendLine("  " + n);
        log.AppendLine();

        var levels = new FilteredElementCollector(doc).OfClass(typeof(Level)).Cast<Level>().OrderBy(l => l.ProjectElevation).ToList();
        var modelled = ModelViews(commandData, doc, uidoc, levels, new List<Level> { mapLevel }, placed, log, mapPath, 0, out string? failure);
        if (modelled is null) { message = failure ?? ""; return Result.Failed; }
        var (created, failures, runs, _) = modelled.Value;
        string text = Tidy(log.ToString());
        string report = SaveReport(text);
        Messages.Info($"{matches.Count} viviendas modeladas: {created.Count} elementos, que quedan seleccionados.",
            (failures > 0 ? $"En {failures} de {runs} viviendas Revit no pudo crearlo todo: vea el informe.\n" : "") +
            summary + "\n" + (cadToProject is null
                ? "El mapeado no está vinculado en el proyecto: las viviendas quedan en las coordenadas del DWG. Vincúlelo (o muévalo todo junto) para encajarlas.\n"
                : "Colocadas sobre el mapeado vinculado.\n") +
            "Ctrl+Z deshace el reparto entero.\n\nInforme: " + report,
            text);
        return Result.Succeeded;
    }

    /// <summary>
    /// Isométricos de las viviendas tipo: uno o varios archivos, y después, si se quiere, más de otras carpetas (la ventana
    /// de Windows solo deja elegir varios de la misma carpeta).
    /// </summary>
    private static List<string> AskTypeFiles()
    {
        var all = AskFiles("Elija los ISOMÉTRICOS de las viviendas tipo (uno o varios DWG/DXF; con Ctrl o Mayús se eligen varios)", multiple: true);
        while (all.Count > 0 && Messages.Confirm($"{all.Count} archivo(s) de isométricos elegidos.",
                   string.Join("\n", all.Select(Path.GetFileName)) + "\n\n¿Están todos? Si hay más en otra carpeta, añádalos.",
                   "Añadir isométricos de otra carpeta"))
        {
            foreach (var f in AskFiles("Elija más ISOMÉTRICOS de viviendas tipo (de otra carpeta)", multiple: true))
                if (!all.Contains(f, StringComparer.OrdinalIgnoreCase)) all.Add(f);
        }
        return all;
    }

    // ---------------------------------------------------------------- electricidad

    /// <summary>
    /// Mapeado de electricidad: los puntos de cada isométrico tipo (tomas, mecanismos, luminarias, cuadro) sobre los símbolos
    /// eléctricos del mapeado; cada vivienda encontrada se coloca como ISO-REV › Electricidad (cara del muro, altura,
    /// circuito en Comentarios), todo en un solo Ctrl+Z.
    /// </summary>
    private Result ExecuteElectric(ExternalCommandData commandData, ref string message, Document doc, UIDocument uidoc, ViewPlan planView, string title,
        string? chosenMap = null, List<string>? chosenTypes = null)
    {
        var mapPath = chosenMap ?? CadChoice.Pick(doc, uidoc, title, () => AskFiles("Elija el MAPEADO de electricidad de la planta (DWG o DXF)", multiple: false).FirstOrDefault());
        if (mapPath is null) return Result.Cancelled;
        var typePaths = chosenTypes ?? AskTypeFiles();
        if (typePaths.Count == 0) return Result.Cancelled;
        if (CadChoice.PickLevel(doc, planView.GenLevel, title + " · Electricidad") is not { } level) return Result.Cancelled;
        if (typePaths.Count == 0) return Result.Cancelled;
        CadDrawing map;
        var types = new List<IsoElectricView>();
        try
        {
            map = CadReader.Read(mapPath);
            LayerPlanning.FixImplausibleUnits(map);
            foreach (var file in typePaths)
            {
                var d = CadReader.Read(file);
                LayerPlanning.FixImplausibleUnits(d);
                types.AddRange(IsoElectricReader.Read(d));
            }
        }
        catch (Exception ex)
        {
            Messages.Error("No se ha podido leer un plano: " + ex.Message,
                "Ábralo en AutoCAD y guárdelo como DXF (Archivo › Guardar como › DXF de AutoCAD), y vuelva a pulsar el botón eligiendo el DXF.");
            return Result.Cancelled;
        }
        if (types.Count == 0)
        {
            Messages.Info("No se ha encontrado ninguna vivienda tipo en los isométricos de electricidad elegidos.",
                "Compruebe que son isométricos de electricidad (los mismos que lee ISO-REV › Electricidad).");
            return Result.Cancelled;
        }
        var symbols = FloorMapping.ElectricSymbols(map);
        var walls = FloorMapping.ReadFloor(map, MepKind.Tuberia).Walls;
        var notes = new List<string>();
        var matches = FloorMapping.FindDevices(symbols, walls,
            types.Select(v => (v.Title, v.Devices.Select(d => (d.Local.X, d.Local.Y)).ToList())).ToList(), notes, FloorMapping.MinDeviceScore);
        string Name(string t) => t.Length <= 70 ? t : "…" + t.Substring(t.Length - 68);
        var summary = new StringBuilder();
        for (int g = 0; g < types.Count; g++)
        {
            int n = matches.Count(m => m.View == g), mirrored = matches.Count(m => m.View == g && m.Mirrored);
            summary.AppendLine(n == 0 ? $"• {Name(types[g].Title)}: no encaja en ninguna vivienda (menos del {FloorMapping.MinDeviceScore:P0} de sus puntos sobre símbolos del mapeado)."
                                      : $"• {Name(types[g].Title)}: {n} vivienda(s){(mirrored > 0 ? $", {mirrored} en espejo" : "")}.");
        }
        // Símbolos del mapeado sin ningún punto colocado cerca: viviendas o zonas sin tipo.
        var placedPoints = matches.SelectMany(m => types[m.View].Devices.Select(d => m.Apply(d.Local.X, d.Local.Y))).ToList();
        int loose = symbols.Count(sy => !placedPoints.Any(p => Math.Abs(p.X - sy.X) <= FloorMapping.DeviceToleranceMm && Math.Abs(p.Y - sy.Y) <= FloorMapping.DeviceToleranceMm));
        summary.AppendLine($"• {loose} de los {symbols.Count} símbolos eléctricos del mapeado quedan sin punto de ninguna vivienda tipo (zonas comunes, otras viviendas o símbolos sueltos).");
        if (matches.Count == 0)
        {
            Messages.Info("Ninguna vivienda tipo de electricidad encaja en el mapeado.", summary + "\nCompruebe que el mapeado es de electricidad y tiene dibujados los mecanismos, tomas y luminarias.",
                string.Join("\n", notes));
            return Result.Cancelled;
        }
        if (!Messages.Confirm($"Se van a colocar {matches.Count} viviendas de electricidad en el nivel «{level.Name}».", summary.ToString(), "Colocar"))
            return Result.Cancelled;

        double unitToMm = DrawingUnits.ToMillimeters(map.HeaderUnit ?? DrawingUnit.Milimetros);
        var (cadToProject, cadNote, _) = CadPlacement.Find(doc, mapPath, map, unitToMm);
        var cad = cadToProject ?? Transform.Identity;
        XYZ ToProject((double X, double Y) q)
        {
            var r = cad.OfPoint(new XYZ(q.X / 304.8, q.Y / 304.8, 0));
            return new XYZ(r.X, r.Y, level.ProjectElevation);
        }
        XYZ At(FloorMatch m, P3 local) => ToProject(m.Apply(local.X, local.Y));
        // Cada punto va sobre SU símbolo del mapeado (el más cercano libre, a menos de la tolerancia): es más exacto que la
        // vertical del isométrico, y el símbolo está dibujado del lado de la estancia, así que el punto mira hacia él.
        var symbolIndex = new PointIndex<int>(1000);
        for (int i = 0; i < symbols.Count; i++) symbolIndex.Add(symbols[i].X, symbols[i].Y, i);
        var usedSymbols = new HashSet<int>();
        int snapped = 0, total = 0;
        (XYZ Where, XYZ? Toward) Snap(FloorMatch m, IsoDevice d)
        {
            total++;
            var q = m.Apply(d.Local.X, d.Local.Y);
            if (d.OnCeiling) return (ToProject(q), null);
            int best = -1; double bestD = FloorMapping.DeviceToleranceMm;
            foreach (var (sx, sy, i) in symbolIndex.Near(q.X, q.Y, FloorMapping.DeviceToleranceMm))
            {
                double dd = Math.Sqrt((sx - q.X) * (sx - q.X) + (sy - q.Y) * (sy - q.Y));
                if (dd < bestD && !usedSymbols.Contains(i)) { bestD = dd; best = i; }
            }
            if (best < 0) return (ToProject(q), null);
            usedSymbols.Add(best);
            snapped++;
            var s = ToProject(symbols[best]);
            return (s, s);
        }
        var items = new List<(IsoElectricView View, List<XYZ> Where, List<XYZ?> Rooms, List<XYZ> AllRooms, string Header)>();
        int index = 0;
        foreach (var m in matches)
        {
            index++;
            var v = types[m.View];
            var snaps = v.Devices.Select(d => Snap(m, d)).ToList();
            items.Add((v, snaps.Select(x => x.Where).ToList(),
                // Hacia dónde mira: el símbolo del mapeado (lado de la estancia); si no lo hay, la estancia del isométrico.
                v.Devices.Select((d, i) => snaps[i].Toward ?? (d.RoomLocal is { } rl ? At(m, rl) : (XYZ?)null)).ToList(),
                v.Rooms.Select(r => At(m, r.Local)).ToList(),
                $"{v.Title} · vivienda {index} ({m.Center.X / 1000:0.0}; {m.Center.Y / 1000:0.0}) m del mapeado{(m.Mirrored ? " (espejo)" : "")}, encaja al {m.Score:P0}"));
        }
        var log = new StringBuilder();
        log.AppendLine((title + " · Electricidad").ToUpperInvariant());
        log.AppendLine($"Fecha: {DateTime.Now:yyyy-MM-dd HH:mm}");
        log.AppendLine($"Mapeado: {Path.GetFileName(mapPath)}");
        log.AppendLine($"Isométricos tipo: {string.Join("; ", typePaths.Select(Path.GetFileName))}");
        log.AppendLine($"Nivel: {level.Name}.");
        if (map.UnitCorrection.Length > 0) log.AppendLine(map.UnitCorrection);
        log.AppendLine(cadNote);
        log.AppendLine();
        log.AppendLine("REPARTO");
        log.Append(summary);
        log.AppendLine($"  {snapped} de {total} puntos van sobre su símbolo del mapeado y miran hacia el lado en que está dibujado (la estancia); " +
                       "el resto, en el punto del isométrico (luminarias de techo y puntos sin símbolo cerca).");
        foreach (var n in notes) log.AppendLine("  " + n);
        log.AppendLine();
        var placed = IsoElectricCommand.PlaceDevices(commandData, doc, level, planView, items, log, title, out string? failure);
        if (placed is null)
        {
            if (failure is null) return Result.Cancelled;
            message = failure;
            return Result.Failed;
        }
        var (created, failed, markers, _, withoutWall) = placed.Value;
        try { if (created.Count > 0) uidoc.Selection.SetElementIds(created); } catch { /* solo ayuda */ }
        string text = Tidy(log.ToString());
        string report = SaveReport(text);
        Messages.Info($"{matches.Count} viviendas de electricidad colocadas: {created.Count} puntos, que quedan seleccionados.",
            summary + "\n" + (markers > 0 ? $"{markers} sin familia en el proyecto: quedan como cajas genéricas. " : "") +
            (failed > 0 ? $"{failed} sin colocar. " : "") + (withoutWall > 0 ? $"{withoutWall} de pared sin muro cerca. " : "") +
            "Ctrl+Z lo deshace todo.\n\nInforme: " + report, text);
        return Result.Succeeded;
    }

    /// <summary>
    /// El informe repetía en cada vivienda líneas iguales para todas (biblioteca de familias, posición del mapeado): se dejan
    /// una sola vez, en la cabecera, bajo «COMÚN A TODAS LAS VIVIENDAS».
    /// </summary>
    internal static string Tidy(string text)
    {
        var lines = text.Replace("\r\n", "\n").Split('\n').ToList();
        int first = lines.FindIndex(l => l.StartsWith("======== ", StringComparison.Ordinal));
        if (first < 0) return text;
        string[] common = { "Biblioteca de familias", "Biblioteca no disponible", "Posición:" };
        var hoisted = new List<string>();
        var kept = new List<string>();
        for (int i = 0; i < lines.Count; i++)
        {
            string t = lines[i].Trim();
            if (i > first && common.Any(c => t.StartsWith(c, StringComparison.Ordinal)))
            {
                if (!hoisted.Contains(t)) hoisted.Add(t);
                continue;
            }
            kept.Add(lines[i]);
        }
        if (hoisted.Count == 0) return text;
        kept.InsertRange(first, new[] { "COMÚN A TODAS LAS VIVIENDAS" }.Concat(hoisted.Select(h => "  " + h)).Append(""));
        return string.Join(Environment.NewLine, kept);
    }

    private static List<string> AskFiles(string prompt, bool multiple)
    {
        using var dialog = new WF.OpenFileDialog
        {
            Title = prompt,
            Filter = "Planos CAD (*.dwg;*.dxf)|*.dwg;*.dxf|Todos los archivos|*.*",
            Multiselect = multiple,
            InitialDirectory = _lastFolder ?? Environment.GetFolderPath(Environment.SpecialFolder.Desktop)
        };
        if (dialog.ShowDialog() != WF.DialogResult.OK) return new List<string>();
        _lastFolder = Path.GetDirectoryName(dialog.FileName);
        return dialog.FileNames.ToList();
    }
}
