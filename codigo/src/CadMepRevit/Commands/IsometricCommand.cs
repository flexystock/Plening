using System.Text;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using CadMepRevit.Core;
using CadMepRevit.Revit;
using CadMepRevit.Ui;
using WF = System.Windows.Forms;

namespace CadMepRevit.Commands;

/// <summary>
/// ISO-REV (botones Tuberías y Conductos): modela en Revit la red dibujada en un isométrico CAD. Cada botón lee solo las
/// capas de su instalación (<see cref="Kind"/>).
/// <list type="number">
/// <item>Se elige el DWG/DXF; <see cref="IsometricReader"/> encuentra sus isométricos y los pasa a 3D (los textos
/// mandan: «z=», «h=», «Ø», «%»).</item>
/// <item>Se elige cuál (p. ej. «VIVIENDA TIPO 1A») y en qué niveles se repite.</item>
/// <item>Clic en la bajante del isométrico dibujado en el CAD (en cualquier punto de ella: se ajusta a su llegada) o donde
/// vaya en la planta.</item>
/// <item>Se modela con el motor de CAD-REV (tipos, sistemas, codos, tes, reducciones) y se escribe un informe.</item>
/// <item>Lo creado queda seleccionado para encajarlo con Desplazar y Girar de Revit (ratón, cualquier ángulo).</item>
/// </list>
/// Todo dentro de un TransactionGroup: un solo Ctrl+Z lo deshace.
/// </summary>
/// <summary>Qué botón de ISO-REV es: cada uno lee del isométrico lo de su instalación.</summary>
public enum IsoMode { Tuberias, Conductos, Climatizacion }

[Transaction(TransactionMode.Manual)]
[Regeneration(RegenerationOption.Manual)]
public class IsometricCommand : IExternalCommand
{
    /// <summary>Qué modela este botón: Tuberías (por defecto) o Conductos. Solo se leen las capas de esa instalación.</summary>
    protected virtual MepKind Kind => MepKind.Tuberia;

    /// <summary>
    /// Conductos (también ventilación): conductos de una línea más las bocas, rejillas y la campana dibujadas como caras o
    /// cajas; Climatización: conductos dibujados como cajas, rejillas, fancoil, plénum, agua y termostato
    /// (<see cref="IsoBoxReader"/>).
    /// </summary>
    protected virtual IsoMode Mode => Kind == MepKind.Conducto ? IsoMode.Conductos : IsoMode.Tuberias;

    private string Title => "ISO-REV · " + Mode switch
    {
        IsoMode.Conductos => "Conductos", IsoMode.Climatizacion => "Climatización", _ => "Tuberías"
    };
    private string Plural => Mode switch
    {
        IsoMode.Conductos => "conductos", IsoMode.Climatizacion => "climatización", _ => "tuberías"
    };
    private static string? _lastFolder;
    private static readonly ObjectSnapTypes Snaps = ObjectSnapTypes.Endpoints | ObjectSnapTypes.Intersections | ObjectSnapTypes.Centers |
                                                    ObjectSnapTypes.Midpoints | ObjectSnapTypes.Nearest | ObjectSnapTypes.Quadrants;

    public virtual Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        var uidoc = commandData.Application.ActiveUIDocument;
        if (uidoc?.Document is not { IsFamilyDocument: false, IsReadOnly: false } doc)
        {
            Messages.Error("No hay un proyecto de Revit editable abierto.", "Abra el proyecto y vuelva a pulsar el botón.");
            return Result.Cancelled;
        }
        if (doc.ActiveView is not ViewPlan planView || planView.GenLevel is null)
        {
            Messages.Error("La vista activa no es una planta.", "Abra la planta del nivel donde va la red (la de la vivienda) y vuelva a pulsar el botón: " +
                                                                  "en ella se hace clic en la bajante.");
            return Result.Cancelled;
        }

        // 1 · Archivo y lectura.
        string? path = CadChoice.Pick(doc, uidoc, Title, AskForFile);
        if (path is null) return Result.Cancelled;
        CadDrawing drawing;
        try { drawing = CadReader.Read(path); }
        catch (Exception ex)
        {
            Messages.Error($"No se ha podido leer «{Path.GetFileName(path)}»: {ex.Message}",
                "Ábralo en AutoCAD y guárdelo como DXF (Archivo › Guardar como › DXF de AutoCAD), y vuelva a pulsar el botón eligiendo el DXF.");
            return Result.Cancelled;
        }
        // Conductos y ventilación son el mismo botón: a los conductos de una línea se les añaden las bocas, rejillas y la
        // campana que estén dibujadas (si no hay ninguna, no cambia nada); un isométrico de conductos dibujado en volumen se
        // lee como en Climatización (si no, cada arista de las cajas sería un conducto).
        var views = Mode switch
        {
            IsoMode.Climatizacion => IsoBoxReader.Read(drawing),
            IsoMode.Conductos => IsoBoxReader.ReadDucts(drawing),
            _ => IsometricReader.Read(drawing, k => k == Kind)
        };
        if (views.Count == 0 && Mode == IsoMode.Climatizacion)
        {
            Messages.Info("No se ha encontrado ningún isométrico de climatización con los conductos dibujados como cajas.",
                "Este botón lee conductos dibujados en volumen (aristas en los tres ejes del isométrico, con su tapa «ancho x alto»), " +
                "rejillas, fancoil, plénum y las plomadas discontinuas al suelo que dan su altura. Si los conductos están dibujados con " +
                "una sola línea por eje, use ISO-REV › Conductos.");
            return Result.Cancelled;
        }
        if (views.Count == 0)
        {
            Messages.Info($"No se ha encontrado ningún isométrico de {Plural} en el plano.",
                $"Se buscan líneas en capas de {Plural} ({(Kind == MepKind.Conducto ? "conductos, clima, ventilación, extracción…" : "tuberías, saneamiento, fontanería, AF, ACS…")}) " +
                "dibujadas en isométrico: horizontales a 30° y 150° y verticales a 90°. Compruebe que la red está en esas capas y no dentro de un bloque de otra capa; " +
                $"si es de la otra instalación, use el otro botón de ISO-REV; si el plano es una planta, use CAD-REV.");
            return Result.Cancelled;
        }

        // 2 · Qué isométricos (uno o todos los de la lista), en qué niveles y con qué giro.
        var levels = new FilteredElementCollector(doc).OfClass(typeof(Level)).Cast<Level>().OrderBy(l => l.ProjectElevation).ToList();
        List<IsoView> chosenViews;
        List<Level> chosenLevels;
        double rotation;
        using (var form = new IsometricForm(views, levels, planView.GenLevel.Id, Path.GetFileName(path), Title))
        {
            if (form.ShowDialog() != WF.DialogResult.OK || form.SelectedViews.Count == 0) return Result.Cancelled;
            chosenViews = form.SelectedViews;
            chosenLevels = form.SelectedLevels;
            rotation = form.RotationDegrees;
        }
        if (chosenLevels.Count == 0) chosenLevels.Add(planView.GenLevel);

        // Sin tipos con uniones (codos, tes, transiciones) no se crea ninguna: como en CAD-REV, se ofrece «Preparar proyecto»
        // (copia de la plantilla Sistemas lo que falte) antes de colocar nada.
        if (!ProjectPreparer.OfferBefore(doc, Mode == IsoMode.Tuberias ? ModelScope.Tuberias : ModelScope.Conductos, out string? prepareNote))
            return Result.Cancelled;

        var log = new StringBuilder();
        log.AppendLine(Title.ToUpperInvariant());
        log.AppendLine($"Fecha: {DateTime.Now:yyyy-MM-dd HH:mm}");
        log.AppendLine($"Plano: {Path.GetFileName(path)}");
        log.AppendLine(chosenViews.Count == 1 ? $"Isométrico: {chosenViews[0].Title}"
                                              : $"Isométricos ({chosenViews.Count}): {string.Join("; ", chosenViews.Select(v => v.Title))}");
        log.AppendLine($"Niveles: {string.Join(", ", chosenLevels.Select(l => l.Name))}.");
        if (prepareNote is not null) log.AppendLine(prepareNote);
        log.AppendLine();

        // 3 · Colocación de cada isométrico, antes de modelar nada. Con rejilla de coordenadas («X=…», «Y=…»), sola: cada
        //     punto va a sus coordenadas de la planta, sobre el plano de planta vinculado si está (o, si no, en las del
        //     proyecto). Sin rejilla, un clic sobre su bajante o montante en el isométrico del CAD (en cualquier punto) o donde
        //     vaya en la planta. Todo queda seleccionado para moverlo y girarlo con el ratón si hiciera falta.
        double unitToMm = DrawingUnits.ToMillimeters(drawing.HeaderUnit ?? DrawingUnit.Milimetros);
        var placed = new List<(IsoView View, Transform Placement, string AnchorNote, string CadNote, bool ByCoordinates, string AnchorName)>();
        Transform? cadToProject = null;
        string cadFound = "";
        bool cadSearched = false;
        for (int i = 0; i < chosenViews.Count; i++)
        {
            var view = chosenViews[i];
            string anchorName = view.Parts.FirstOrDefault(p => !p.Estimated)?.AnchorName ?? "salida";
            string anchorWhat = view.HasStack ? $"{(view.Kind == MepKind.Conducto ? "el montante" : "la bajante")} {anchorName}"
                : "el punto de referencia (la cota «z=» o el punto más bajo del isométrico)";
            if (view.Grid is not null)
            {
                var (t, note) = CoordinatePlacement(doc, view, path);
                placed.Add((view, t, note, "Posición por la " + view.Grid.Describe() + ".", true, anchorName));
                continue;
            }
            if (!cadSearched) { (cadToProject, cadFound, _) = CadPlacement.Find(doc, path, drawing, unitToMm); cadSearched = true; }
            XYZ click;
            try
            {
                string which = chosenViews.Count > 1 ? $" ({i + 1} de {chosenViews.Count})" : "";
                click = uidoc.Selection.PickPoint(Snaps,
                    $"{Title}{which}: clic en {anchorWhat} de «{Short(view.Title)}» (sobre el isométrico del CAD, en cualquier punto de ella) o donde vaya en la planta. Esc cancela.");
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException) { return Result.Cancelled; }
            var (anchorPoint, anchorNote) = Anchor(view, click, cadToProject, unitToMm, anchorWhat);
            placed.Add((view, Placement(anchorPoint, rotation), anchorNote, cadFound, false, anchorName));
        }

        var modelled = ModelViews(commandData, doc, uidoc, levels, chosenLevels, placed, log, path, rotation, out string? failure);
        if (modelled is null) { message = failure ?? ""; return Result.Failed; }
        var (created, failures, runs, wheel) = modelled.Value;

        string file = SaveReport(log.ToString());
        bool allByCoordinates = placed.All(p => p.ByCoordinates);
        string what = placed.Count == 1 ? $"«{Short(placed[0].View.Title)}»" : $"{placed.Count} isométricos";
        Messages.Info($"{what} modelado{(placed.Count == 1 ? "" : "s")} en {chosenLevels.Count} nivel(es): {created.Count} elementos, que quedan seleccionados.",
            (failures > 0 ? $"En {failures} de {runs} modelados Revit no pudo crearlo todo: vea el informe. " : "") +
            (allByCoordinates
                ? (placed.Count == 1 ? placed[0].AnchorNote : "Todos colocados por sus coordenadas.") + "\nSi aun así algo no cuadra, encájelo con el ratón, sin deseleccionar:\n"
                : "Ahora encájelo sobre el CAD con el ratón, sin deseleccionar:\n") +
            "• Mover: Desplazar (DE o MV), clic en la bajante y clic donde va.\n" +
            (wheel
                ? $"• Girar: Ctrl + rueda del ratón, {IsoRotateMode.StepDegrees:0}° por muesca (Ctrl + Mayús + rueda: {IsoRotateMode.BigStepDegrees:0}°), " +
                  "alrededor de la bajante. Funciona mientras siga seleccionado; al deseleccionarlo, la rueda vuelve a hacer zoom.\n"
                : "• Girar: Girar (GI o RO), arrastre el centro de giro a la bajante y gire a cualquier ángulo.\n") +
            "Las cotas, pendientes y diámetros no cambian al moverlo o girarlo. Mueva o gire siempre la red ENTERA tal como queda " +
            "seleccionada: si deja algo fuera de la selección, Revit estira los tubos unidos a ello (tubos larguísimos); Ctrl+Z lo deshace. " +
            (placed.Count == 1 ? "Para otra vivienda igual, cópiela (CO) o pulse otra vez el botón. " : "") +
            "Ctrl+Z deshace el modelado entero.\n\nInforme: " + file,
            log.ToString());
        return Result.Succeeded;
    }

    // ---------------------------------------------------------------- modelado (compartido con Mapeado)

    /// <summary>
    /// Modela cada isométrico ya colocado en los niveles elegidos, dentro de un TransactionGroup (un solo Ctrl+Z), y deja lo
    /// creado seleccionado. null si falló (el modelo no cambia; <paramref name="failure"/> lleva el detalle).
    /// </summary>
    protected (List<ElementId> Created, int Failures, int Runs, bool Wheel)? ModelViews(ExternalCommandData commandData, Document doc, UIDocument uidoc,
        List<Level> levels, List<Level> chosenLevels,
        List<(IsoView View, Transform Placement, string AnchorNote, string CadNote, bool ByCoordinates, string AnchorName)> placed,
        StringBuilder log, string path, double rotation, out string? failure)
    {
        failure = null;
        // Piezas que tenga ya el proyecto: a la caché de este PC (fuera de toda transacción), para cargarlas solas en otros
        // proyectos; y la biblioteca de familias para buscarlas si faltan.
        foreach (var h in IsoPartFamilies.Harvest(doc)) log.AppendLine("  " + h);
        FamilyLibrary? library = null;
        try { library = FamilyLibrary.Open(commandData.Application.Application.VersionNumber, Array.Empty<string>()); } catch { library = null; }

        int failures = 0, runs = 0;
        var created = new List<ElementId>();
        long lastIdBefore = LastMepId(doc);
        using var group = new TransactionGroup(doc, Title);
        group.Start();
        try
        {
            // Saneamiento: injerto en Y para los ramales que llegan a 45° (proyecto, caché de este PC o biblioteca). Sin él,
            // esos ramales giran a 90° justo antes del colector (Revit no hace una te a 45° con una te normal).
            ElementId? wye = null;
            if (placed.Any(p => p.View.Kind == MepKind.Tuberia && p.View.Gravity))
            {
                var wyeLog = new List<string>();
                using (var t = new Transaction(doc, "ISO-REV: injerto en Y"))
                {
                    t.Start();
                    try
                    {
                        var symbol = IsoPartFamilies.Find(doc, IsoPartKind.InjertoY, library, wyeLog);
                        if (symbol is not null && !symbol.IsActive) { symbol.Activate(); doc.Regenerate(); }
                        wye = symbol?.Id;
                        t.Commit();
                        log.AppendLine(symbol is not null
                            ? $"Ramales a 45°: injerto en Y «{symbol.FamilyName} : {symbol.Name}»."
                            : "Ramales a 45°: no hay familia de injerto en Y en el proyecto, en la caché de este PC ni en la biblioteca: giran a 90° " +
                              $"justo antes del colector (codo y te normal). Para usar Y, cargue una (busque {IsoPartFamilies.SearchHint(IsoPartKind.InjertoY)}) y repita.");
                    }
                    catch (Exception ex)
                    {
                        if (t.GetStatus() == TransactionStatus.Started) t.RollBack();
                        wye = null;
                        log.AppendLine("Ramales a 45°: no se pudo cargar el injerto en Y (" + ex.Message + "); giran a 90° antes del colector.");
                    }
                }
                foreach (var w in wyeLog) log.AppendLine("  " + w);
                log.AppendLine();
            }
            foreach (var (view, placement, anchorNote, cadNote, byCoordinates, anchorName) in placed)
            {
                var anchor = placement.Origin;
                if (placed.Count > 1) log.AppendLine($"======== {view.Title} ========");
                AppendReading(log, view);
                log.AppendLine("COLOCACIÓN");
                log.AppendLine("  " + anchorNote);
                if (cadNote.Length > 0) log.AppendLine("  " + cadNote);
                foreach (var part in view.Parts.Where(p => p.Estimated))
                    log.AppendLine($"  SUPUESTO: {part.AnchorName} queda donde la estima el isométrico (el papel no da la profundidad): selecciónela y muévala a su sitio.");
                log.AppendLine();
                foreach (var level in chosenLevels)
                {
                    runs++;
                    double? storey = StoreyMm(levels, level);
                    var pipes = view.Pipes.Concat(view.StackPieces(storey ?? 3000)).ToList();
                    log.AppendLine(byCoordinates
                        ? $"NIVEL {level.Name} · {anchorName} en ({anchor.X * 304.8:0}, {anchor.Y * 304.8:0}) mm del proyecto, por coordenadas"
                        : $"NIVEL {level.Name} · {anchorName} en ({anchor.X * 304.8:0}, {anchor.Y * 304.8:0}) mm, giro inicial {rotation:0}°");
                    if (storey is null && view.HasStack)
                        log.AppendLine($"  SUPUESTO: no hay nivel encima a una distancia normal: el trozo de {StackWord(view)} mide 3000 mm.");
                    long levelStart = LastMepId(doc);
                    var (report, notes) = ModelFromCadCommand.BuildFromIsometric(commandData.Application.Application.VersionNumber, doc, view, pipes, level, placement, path, wye);
                    foreach (var n in notes.Where(n => !string.IsNullOrWhiteSpace(n))) log.AppendLine("  " + n.Replace("\n", "\n  "));
                    // Válvulas de corte, caja de la llave general, llaves de escuadra en las tomas y bomba de calor. Si no hay
                    // ninguna válvula de corte en el proyecto ni en la caché, la de la plantilla alemana de Revit (dentro del grupo).
                    var partsLog = new List<string>();
                    if (view.Valves.Count > 0)
                        try { if (IsoPartFamilies.CopyFromTemplates(doc, IsoPartKind.ValvulaCorte) is { } copied) partsLog.Add(copied); }
                        catch (Exception ex) { partsLog.Add("No se pudo copiar la válvula de la plantilla de Revit: " + ex.Message); }
                    IsoPartsPlacer.Place(doc, level, view, placement, library, levelStart, partsLog);
                    // Climatización: ida y retorno de agua del fancoil (red de tuberías aparte, con su sistema).
                    if (view.WaterView() is { } water)
                    {
                        var (waterReport, waterNotes) = ModelFromCadCommand.BuildFromIsometric(commandData.Application.Application.VersionNumber, doc, water, water.Pipes, level, placement, path);
                        partsLog.Add($"AGUA DEL FANCOIL: {water.Pipes.Count} tramos (ida y retorno).");
                        partsLog.AddRange(waterNotes.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => "  " + n.Replace("\n", "\n    ")));
                        if (waterReport is null || waterReport.Status != TransactionStatus.Committed) partsLog.Add("  Las tuberías de agua no se han podido crear: vea las notas.");
                    }
                    // Rejillas, bocas, fancoil, plénum, campana y termostato.
                    if (view.Terminals.Count + view.Boxes.Count > 0)
                    {
                        partsLog.Add($"REJILLAS Y EQUIPOS: {view.Terminals.Count} rejillas o bocas, {view.Boxes.Count} equipos.");
                        IsoHvacPlacer.Place(doc, level, view, placement, library, levelStart, partsLog);
                    }
                    foreach (var n in partsLog) log.AppendLine("  " + n);
                    if (report is null || report.Status != TransactionStatus.Committed) failures++;
                    log.AppendLine();
                }
            }
            // Lo creado y todo lo conectado a ello (piezas que Revit añade solo, como reducciones dentro de una te): si algo
            // unido quedara fuera de la selección, al mover o girar la red Revit estiraría sus tubos hasta ello.
            created = IsoRotateMode.ConnectedClosure(doc, CreatedSince(doc, lastIdBefore), id => id.Value > lastIdBefore);
            if (created.Count == 0 && failures == runs) { group.RollBack(); }
            else group.Assimilate();
        }
        catch (Exception ex)
        {
            if (group.HasStarted() && !group.HasEnded()) group.RollBack();
            failure = ex.ToString();
            Messages.Error("No se ha podido modelar el isométrico: " + ex.Message, "No se ha modificado el modelo. Revise el informe anterior o envíe este mensaje.", ex.ToString());
            return null;
        }

        // Lo creado queda seleccionado: Desplazar y Girar de Revit lo mueven entero (tuberías, codos, tes y accesorios juntos).
        try { if (created.Count > 0) uidoc.Selection.SetElementIds(created); } catch { /* la selección es solo una ayuda */ }
        // Mientras siga seleccionado, Ctrl + rueda del ratón lo gira alrededor de su bajante.
        bool wheel = false;
        try { wheel = created.Count > 0 && IsoRotateMode.Start(created); } catch { wheel = false; }

        return (created, failures, runs, wheel);
    }

    // ---------------------------------------------------------------- informe

    /// <summary>«bajante» en tuberías, «montante» en conductos.</summary>
    private static string StackWord(IsoView view) => view.Kind == MepKind.Conducto ? "montante" : "bajante";

    /// <summary>Lo leído de un isométrico, con las palabras de su instalación (desagüe, toma o boca).</summary>
    private static void AppendReading(StringBuilder log, IsoView view)
    {
        bool duct = view.Kind == MepKind.Conducto;
        string stacks = duct ? "montantes" : "bajantes";
        string fixtures = duct ? "bocas y rejillas" : view.Gravity ? "aparatos" : "tomas";
        int fixtureCount = duct ? view.Fixtures.Count + view.Terminals.Count(t => !view.Fixtures.Any(f => f.Point.DistanceTo(t.Center) < 5)) : view.Fixtures.Count;
        log.AppendLine($"Red: capa '{view.Layer}' ({MepKinds.Label(view.Kind)}{(view.Gravity ? ", por gravedad" : "")}); {view.Pipes.Count} tramos, " +
                       $"{view.TotalLengthMm / 1000:0.00} m; {stacks}: {(view.HasStack ? string.Join(", ", view.Stacks.Select(s => s.Name)) : "ninguno")}; " +
                       $"{fixtures}: {fixtureCount}" + (view.Material.Length > 0 ? $"; material {view.Material}" : "") +
                       (view.Boxes.Count > 0 ? $"; equipos: {string.Join(", ", view.Boxes.Select(b => b.Name))}" : "") + ".");
        log.AppendLine();
        log.AppendLine("LECTURA DEL ISOMÉTRICO");
        foreach (var n in view.Notes.Distinct()) log.AppendLine("  " + n);
        foreach (var a in view.Assumed.Distinct()) log.AppendLine("  SUPUESTO: " + a);
        string outlet = duct ? "boca" : view.Gravity ? "desagüe" : "toma";
        foreach (var f in view.Fixtures)
            log.AppendLine($"  {(duct ? "Boca" : view.Gravity ? "Aparato" : "Toma")} {f.Name}: {outlet} {(f.DiameterMm is double d ? $"Ø{d:0}" : "sin Ø")}" +
                           $"{(f.HeightMm is double h ? $" a {h:0} mm del suelo" : "")} («{f.Text}»).");
        foreach (var c in view.Clashes)
            log.AppendLine($"  CHOQUE sin resolver entre '{c.LayerA}' y '{c.LayerB}' ({-c.ClearanceMm:0} mm de solape) " +
                           (view.PlanPoint(c.Point.X, c.Point.Y) is { } cp ? $"en X={cp.X / 1000:0.###}, Y={cp.Y / 1000:0.###} m de la planta" : $"en ({c.Point.X:0}, {c.Point.Y:0}) mm del isométrico") +
                           $", a {c.Point.Z:0} mm del suelo: sepárelos a mano.");
        log.AppendLine();
    }

    // ---------------------------------------------------------------- colocación

    /// <summary>
    /// Punto del proyecto donde va el (0, 0) de la red. Si el clic cae sobre la bajante del isométrico dibujado (o dentro de
    /// él) en el CAD del proyecto, la llegada de la bajante en el papel, sea cual sea el punto de la bajante en que se hizo
    /// clic; si no, el clic tal cual.
    /// </summary>
    private static (XYZ Anchor, string Note) Anchor(IsoView view, XYZ click, Transform? cadToProject, double unitToMm, string anchorWhat)
    {
        var flat = new XYZ(click.X, click.Y, 0);
        if (cadToProject is null)
            return (flat, $"Clic en ({click.X * 304.8:0}, {click.Y * 304.8:0}) mm: el plano no está vinculado en el proyecto, se usa el clic tal cual.");
        // Del proyecto (pies) al dibujo: el CAD lleva mm del dibujo (en pies) al proyecto.
        var inDrawing = cadToProject.Inverse.OfPoint(flat);
        var paper = view.PaperAnchor((inDrawing.X * 304.8 / unitToMm, inDrawing.Y * 304.8 / unitToMm), unitToMm);
        if (paper is not { } p)
            return (flat, $"Clic en ({click.X * 304.8:0}, {click.Y * 304.8:0}) mm, fuera del isométrico dibujado: se usa el clic tal cual.");
        var q = cadToProject.OfPoint(new XYZ(p.X * unitToMm / 304.8, p.Y * unitToMm / 304.8, 0));
        return (new XYZ(q.X, q.Y, 0), $"Clic sobre el isométrico dibujado: {anchorWhat} se coloca en su llegada tal como está dibujada " +
                                       $"(se corrige {flat.DistanceTo(new XYZ(q.X, q.Y, 0)) * 304.8:0} mm desde el clic).");
    }

    /// <summary>
    /// Colocación por la rejilla de coordenadas: de mm locales del isométrico a pies del proyecto. Las coordenadas de la
    /// planta se buscan sobre el CAD del proyecto con el que coinciden (el plano de planta de la instalación); si ninguno
    /// coincide, son las del proyecto (origen interno de Revit).
    /// </summary>
    private static (Transform T, string Note) CoordinatePlacement(Document doc, IsoView view, string isometricFile)
    {
        (double X, double Y) P(double x, double y) => view.PlanPoint(x, y)!.Value;
        // Puntos de la red en coordenadas de la planta, para buscar el CAD sobre el que caen.
        var samples = view.Pipes.SelectMany(p => new[] { p.Start, p.End }).Concat(view.Fixtures.Select(f => f.Point)).Concat(view.Stacks.Select(s => s.Point))
            .Select(q => P(q.X, q.Y)).Select(q => (Math.Round(q.X / 50), Math.Round(q.Y / 50))).Distinct()
            .Select(q => (q.Item1 * 50 / 304.8, q.Item2 * 50 / 304.8)).ToList();
        var (cad, cadNote) = CadPlacement.FindByCoordinates(doc, samples, excludeFile: isometricFile);
        var toProject = cad ?? Transform.Identity;
        var o = P(0, 0); var x = P(1000, 0); var y = P(0, 1000);
        var t = Transform.Identity;
        t.Origin = toProject.OfPoint(new XYZ(o.X / 304.8, o.Y / 304.8, 0));
        t.BasisX = toProject.OfVector(new XYZ((x.X - o.X) / 1000, (x.Y - o.Y) / 1000, 0));
        t.BasisY = toProject.OfVector(new XYZ((y.X - o.X) / 1000, (y.Y - o.Y) / 1000, 0));
        t.BasisZ = XYZ.BasisZ;
        t.Origin = new XYZ(t.Origin.X, t.Origin.Y, 0);
        string where = $"X={o.X / 1000:0.###}, Y={o.Y / 1000:0.###} m";
        return (t, cad is not null
            ? $"Colocado por las coordenadas del isométrico ({where} de la planta), {cadNote}."
            : $"Colocado por las coordenadas del isométrico ({where}) tomadas como coordenadas del proyecto (origen interno de Revit): {cadNote}. " +
              "Si el plano de planta de la instalación está vinculado en otra posición, vincúlelo y repita para que se coloque encima.");
    }

    private static readonly BuiltInCategory[] MepCategories =
    {
        BuiltInCategory.OST_PipeCurves, BuiltInCategory.OST_PipeFitting, BuiltInCategory.OST_PipeAccessory, BuiltInCategory.OST_FlexPipeCurves,
        BuiltInCategory.OST_DuctCurves, BuiltInCategory.OST_DuctFitting, BuiltInCategory.OST_DuctAccessory, BuiltInCategory.OST_DuctTerminal,
        BuiltInCategory.OST_FlexDuctCurves, BuiltInCategory.OST_PlumbingFixtures, BuiltInCategory.OST_MechanicalEquipment, BuiltInCategory.OST_GenericModel,
        // Termostato (Climatización) y campana: también quedan seleccionados y giran con la red.
        BuiltInCategory.OST_ElectricalFixtures, BuiltInCategory.OST_LightingDevices, BuiltInCategory.OST_CommunicationDevices,
        BuiltInCategory.OST_SpecialityEquipment
    };

    private static FilteredElementCollector MepElements(Document doc) =>
        new FilteredElementCollector(doc).WherePasses(new ElementMulticategoryFilter(MepCategories)).WhereElementIsNotElementType();

    /// <summary>Número del último elemento de instalaciones del proyecto: los que se creen después tendrán uno mayor.</summary>
    private static long LastMepId(Document doc) => MepElements(doc).Select(e => e.Id.Value).DefaultIfEmpty(0).Max();

    /// <summary>Lo creado por este botón (tuberías o conductos, uniones, accesorios), para dejarlo seleccionado.</summary>
    private static List<ElementId> CreatedSince(Document doc, long lastIdBefore) =>
        MepElements(doc).Where(e => e.Id.Value > lastIdBefore && e.ViewSpecific == false).Select(e => e.Id).ToList();

    // ---------------------------------------------------------------- ayudas

    /// <summary>De mm locales del isométrico (XY) a pies del proyecto: giro alrededor de la bajante y traslado al clic.</summary>
    private static Transform Placement(XYZ anchor, double rotationDegrees)
    {
        var t = Transform.CreateRotation(XYZ.BasisZ, rotationDegrees * Math.PI / 180);
        t.Origin = new XYZ(anchor.X, anchor.Y, 0);
        return t;
    }

    /// <summary>Altura de planta (mm) hasta el nivel de encima, si es razonable (1,5 a 10 m).</summary>
    private static double? StoreyMm(List<Level> levels, Level level)
    {
        var next = levels.FirstOrDefault(l => l.ProjectElevation > level.ProjectElevation + 1e-6);
        if (next is null) return null;
        double mm = (next.ProjectElevation - level.ProjectElevation) * 304.8;
        return mm is >= 1500 and <= 10000 ? mm : null;
    }

    private static string Short(string title) => title.Length <= 60 ? title : "…" + title.Substring(title.Length - 58);

    private static string? AskForFile()
    {
        using var dialog = new WF.OpenFileDialog
        {
            Title = "Elija el plano con el isométrico (DWG o DXF)",
            Filter = "Planos CAD (*.dwg;*.dxf)|*.dwg;*.dxf|Todos los archivos|*.*",
            InitialDirectory = _lastFolder ?? Environment.GetFolderPath(Environment.SpecialFolder.Desktop)
        };
        if (dialog.ShowDialog() != WF.DialogResult.OK) return null;
        _lastFolder = Path.GetDirectoryName(dialog.FileName);
        return dialog.FileName;
    }

    protected static string SaveReport(string text)
    {
        try
        {
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CadMepRevit");
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "ultimo_informe_isometrico.txt");
            File.WriteAllText(file, text, new UTF8Encoding(true));
            // Copia fechada: el último informe se sobrescribe en cada vivienda y hace falta poder ver los anteriores.
            try
            {
                string dated = Path.Combine(folder, "informes");
                Directory.CreateDirectory(dated);
                File.WriteAllText(Path.Combine(dated, $"isometrico_{DateTime.Now:yyyyMMdd_HHmmss}.txt"), text, new UTF8Encoding(true));
            }
            catch { /* la copia fechada es solo una ayuda */ }
            return file;
        }
        catch (Exception ex) { return "(no se pudo guardar: " + ex.Message + ")"; }
    }
}
