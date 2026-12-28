using System.Globalization;
using Autodesk.Revit.DB;
using CadMepRevit.Core;

namespace CadMepRevit.Revit;

/// <summary>Plan preparado sin ventanas y lo que no se va a construir, con su motivo.</summary>
public sealed class AutoPlanResult
{
    public BuildPlan? Plan { get; set; }
    public DrawingUnit Unit { get; set; }
    public double UnitToMm { get; set; } = 1;
    /// <summary>Capas con líneas que no se construyen, y por qué.</summary>
    public Dictionary<string, string> SkippedLayers { get; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Bloques (capa, nombre) que no se colocan, y por qué.</summary>
    public Dictionary<(string Layer, string Block), string> SkippedBlocks { get; } = new();
    /// <summary>Decisiones tomadas sin preguntar porque el código anterior no fijaba el valor (con su valor).</summary>
    public List<string> DefaultDecisions { get; } = new();
    /// <summary>Valores SUPUESTOS que la configuración existente ya aplicaba (alto de conductos, de marcadores…).</summary>
    public List<string> AssumedValues { get; } = new();
    /// <summary>Avisos que no impiden modelar.</summary>
    public List<string> Notices { get; } = new();
    /// <summary>Si no hay nada que construir, por qué.</summary>
    public string? Error { get; set; }
}

/// <summary>
/// Prepara el plan de construcción SIN ventanas, con lo que proponía el asistente antiguo (retirado el
/// 10-12-2026; sus propuestas siguen en <see cref="PlanChoices"/>): qué es cada capa, sección, tipo, sistema, doble línea, medidas, bloques y ajustes generales
/// (<see cref="PlanDefaults"/>). No cambia ningún valor: solo deja de mostrarlos.
/// </summary>
public static class AutoPlanner
{
    /// <summary>¿Coloca este botón el bloque? Los bloques sin función reconocida pero con familia cargada por su nombre van con «Equipos y PCI».</summary>
    public static bool BlockInScope(ModelScope? scope, BlockRole role, string block, bool hasFamily) =>
        scope is not ModelScope s || ModelScopes.Includes(s, role, block) || role == BlockRole.Otro && hasFamily && s == ModelScope.EquiposPci;

    /// <param name="fromIsometric">
    /// Los tramos ya vienen en 3D, limpios y a su cota (los saca <see cref="IsometricReader"/>): se conserva su Z, no se
    /// buscan dobles líneas ni se cierran huecos ni se enderezan escalones. Por defecto (false) nada cambia.
    /// </param>
    public static AutoPlanResult Create(CadDrawing drawing, RevitCatalog catalog, (string Name, ElementId Id, double ElevationFt) level,
        ModelScope? scope = null, double gapScale = 1, bool fromIsometric = false)
    {
        var res = new AutoPlanResult();
        var unit = drawing.HeaderUnit ?? DrawingUnit.Milimetros;
        res.Unit = unit;
        if (drawing.UnitCorrection.Length > 0)
            res.Notices.Add(drawing.UnitCorrection);
        else if (drawing.HeaderUnit is null)
            res.DefaultDecisions.Add($"Unidades del dibujo: el archivo no las indica ($INSUNITS = {drawing.HeaderUnitText}); se usan milímetros (mm).");
        double k = DrawingUnits.ToMillimeters(unit);
        res.UnitToMm = k;
        if (LayerPlanning.UnitsLookWrong(drawing, unit) is string unitWarn)
            res.Notices.Add("Unidades: " + unitWarn.Replace(" Revise 'Unidades del dibujo'.", "") +
                            $" Se ha usado la unidad del archivo ({DrawingUnits.Label(unit)}), sin cambiarla.");
        double tol = PlanDefaults.ToleranceMm;
        var byLayer = LayerPlanning.ByLayer(drawing);
        var translation = LayerPlanning.Translation(drawing, k, scope == ModelScope.Tuberias);

        var plan = new BuildPlan
        {
            Scope = scope,
            LevelId = level.Id,
            LevelName = level.Name,
            LevelElevationFt = level.ElevationFt,
            HeightAboveLevelMm = PlanDefaults.HeightAboveLevelMm,
            CreateFittings = PlanDefaults.CreateFittings,
            AutoConnect = PlanDefaults.AutoConnect,
            TranslationMm = translation,
            SourcePath = drawing.Path,
            UnitsLabel = DrawingUnits.Label(unit),
            ToleranceMm = tol,
            MinLengthMm = PlanDefaults.MinLengthMm
        };
        double? storeyMm = NextLevelHeightMm(catalog, level);

        // ---- Capas: lo que el asistente propone en la tabla de capas
        var candidateLayers = plan.UsesPipeNetwork
            ? drawing.SegmentLayers.Concat(drawing.Circles.Select(c => c.Layer).Where(l => PipeNetworks.LayerKind(l) == MepKind.Tuberia))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList()
            : drawing.SegmentLayers.ToList();
        foreach (var layer in candidateLayers)
        {
            var kind = plan.UsesPipeNetwork ? PipeNetworks.LayerKind(layer) : MepKinds.Suggest(layer);
            if (kind == MepKind.NoImportar)
            {
                res.SkippedLayers[layer] = "su nombre no corresponde a nada que se construya (anotación, rótulos y sus directrices, arquitectura de referencia u otra)";
                continue;
            }
            if (scope is ModelScope sc && !ModelScopes.Includes(sc, kind))
            {
                string owner = ModelScopes.OwnerOf(kind);
                res.SkippedLayers[layer] = $"es {MepKinds.Label(kind)}: " + (owner.Length > 0 ? $"lo modela el botón {owner}" : "no lo modela ningún botón de la cinta");
                continue;
            }
            if (LayerPlanning.CenterlineDuplicateOf(layer, drawing.SegmentLayers) is string outlineLayer && MepKinds.Suggest(outlineLayer) == kind)
            {
                res.SkippedLayers[layer] = $"son los ejes de la capa '{outlineLayer}', que ya se modela con su contorno (se crearía cada tramo dos veces)";
                continue;
            }
            if (catalog.Types[kind].Count == 0)
            {
                res.SkippedLayers[layer] = $"sería {MepKinds.Label(kind)}, pero " + RevitCatalog.HowToGetTypes(kind);
                continue;
            }
            // Sección: en conductos, la primera disponible (rectangular, redonda, oval); el resto es fija.
            List<NamedId> types;
            string shapeText = "";
            if (kind == MepKind.Conducto)
            {
                var shapes = catalog.DuctShapesAvailable();
                var shape = shapes.Count > 0 ? shapes[0] : ConnectorProfileType.Rectangular;
                // Conductos redondos: lo dicen las piezas dibujadas como bloque («M_Codo redondo») o los rótulos «Ø125».
                if (shapes.Contains(ConnectorProfileType.Round) && LooksRoundDuct(drawing, layer, k))
                {
                    shape = ConnectorProfileType.Round;
                    res.DefaultDecisions.Add($"Capa '{layer}': conductos REDONDOS (sus piezas o sus rótulos son redondos).");
                }
                types = catalog.DuctTypesOf(shape);
                shapeText = shape == ConnectorProfileType.Round ? "redonda" : shape == ConnectorProfileType.Oval ? "oval" : "rectangular";
                if (types.Count == 0)
                {
                    res.SkippedLayers[layer] = $"el proyecto no tiene tipos de conducto de sección {shapeText}";
                    continue;
                }
            }
            else types = catalog.Types[kind];

            // Tipo: el primero (por nombre) con todas sus uniones definidas; muros: automático por espesor.
            ElementId typeId = kind == MepKind.Muro
                ? ElementId.InvalidElementId
                : (catalog.TeesFirst(types).FirstOrDefault(t => catalog.FittingWarning(t.Name, t.Id) is null) ?? catalog.TeesFirst(types).First()).Id;

            ElementId? systemId = null;
            if (RevitCatalog.NeedsSystem(kind))
            {
                var systems = catalog.Systems[kind];
                if (systems.Count == 0)
                {
                    res.SkippedLayers[layer] = RevitCatalog.HowToGetTypes(kind);
                    continue;
                }
                if (!plan.UsesPipeNetwork)
                {
                    string? name = PlanChoices.SuggestSystem(layer, systems.Select(s => s.Name).ToList());
                    systemId = systems.FirstOrDefault(s => s.Name == name)?.Id;
                    if (systemId is null)
                    {
                        res.SkippedLayers[layer] = "no se pudo proponer un tipo de sistema";
                        continue;
                    }
                }
            }

            var segs = byLayer[layer].ToList();
            bool doubleLine = !fromIsometric && LayerPlanning.LooksDoubleLine(segs, kind, k, tol);
            bool widthHeight = catalog.UsesWidthHeight(kind, typeId);
            double size = 0;
            if (!doubleLine && kind != MepKind.Muro)
                size = widthHeight ? DefaultWidthMm(kind) : DefaultDiameterMm(kind);
            double height = 0;
            bool heightAssumed = false;
            if (widthHeight)
            {
                // Muros: altura hasta el nivel superior (dato del modelo, redondeado a mm como en la tabla).
                if (kind == MepKind.Muro && storeyMm is double h)
                    height = double.Parse(h.ToString("0", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
                else
                {
                    height = DefaultHeightMm(kind);
                    heightAssumed = true;
                }
            }
            if (widthHeight && heightAssumed && height > 0)
            {
                plan.Warnings.Add($"Capa '{layer}': alto {height:0} mm SUPUESTO (el plano en planta no lo indica).");
                res.AssumedValues.Add($"Capa '{layer}' ({MepKinds.Label(kind)}): alto {height:0} mm (el plano en planta no lo indica).");
            }
            if (!doubleLine && size > 0 && kind != MepKind.Muro)
                res.AssumedValues.Add($"Capa '{layer}' ({MepKinds.Label(kind)}{(shapeText.Length > 0 ? ", sección " + shapeText : "")}): " +
                                      (widthHeight ? "ancho" : "diámetro") + $" {size:0.#} mm (valor por defecto para los tramos sin medida del plano).");
            plan.Layers[layer] = new LayerPlan
            {
                Layer = layer, Kind = kind, SystemTypeId = systemId, TypeId = typeId,
                SizeMm = size, HeightMm = height, DoubleLine = doubleLine
            };
        }

        // ---- Llaves de corte dibujadas sobre la tubería como dos triángulos rellenos: bloques equivalentes «VÁLVULA DE
        //      CORTE», que coloca la lógica de accesorios en línea (familia si la hay). Ver WaterInlets.
        if (scope == ModelScope.Tuberias &&
            WaterInlets.AddValveBlocks(drawing, k, l => PipeNetworks.LayerKind(l) == MepKind.Tuberia) >= 0 &&
            drawing.Blocks.Count(b => b.BlockName == WaterInlets.ValveBlockName) is > 0 and var valves)
            plan.PipeNetworkNotes.Add($"Llaves de corte: {valves} dibujadas sobre la tubería (dos triángulos rellenos) se colocan como válvula en línea " +
                                      "si hay familia de válvula de tubería en el proyecto o la biblioteca; si no, el informe las lista.");

        // ---- Bloques: lo que el asistente propone en la tabla de bloques
        var fixtureContainers = LooseFixtures.Containers(drawing);
        foreach (var (layer, block) in drawing.BlockGroups)
        {
            var refs = drawing.Blocks.Where(b => Eq(b.Layer, layer) && Eq(b.BlockName, block)).ToList();
            var role = BlockNames.Role(block, layer);
            var foot = refs.Select(b => b.Footprint).FirstOrDefault(x => x != null);
            string? match = catalog.MatchBlock(block);
            if (role == BlockRole.Otro && match is null && fixtureContainers.Contains(block))
            {
                res.SkippedBlocks[(layer, block)] = scope == ModelScope.Luminarias
                    ? "bloque con luminarias dentro (planta, habitación o zona): sus luminarias se colocan una a una"
                    : "bloque con luminarias dentro (planta, habitación o zona): sus luminarias las coloca el botón Luminarias";
                continue;
            }
            if (role == BlockRole.PiezaDeUnion)
            {
                res.SkippedBlocks[(layer, block)] = "pieza de unión dibujada como bloque: Revit la crea al unir los tramos";
                continue;
            }
            if (!BlockInScope(scope, role, block, match != null))
            {
                string owner = ModelScopes.OwnerOf(role, block);
                res.SkippedBlocks[(layer, block)] = BlockNames.IsLegendOrReference(block) ? "es una leyenda o una referencia externa, no un elemento"
                    : BlockNames.IsAnnotationLayer(layer) ? "está en una capa de anotaciones (símbolo, no elemento)"
                    : owner.Length > 0 && !owner.Contains("Equipos") ? $"es {BlockNames.Label(role)}: lo coloca el botón {owner}"
                    : owner.Length > 0 ? $"es {BlockNames.Label(role)}: no lo coloca ningún botón de CAD-REV (equipos, PCI y cuadros se colocan a mano)"
                    : "no se reconoce su función (equipo, terminal, luminaria, PCI…) y no hay familia cargada con su nombre";
                continue;
            }
            if (role is BlockRole.Luminaria or BlockRole.MandoIluminacion or BlockRole.Pci or BlockRole.Electrico &&
                foot is { } big && Math.Max(big.SizeX, big.SizeY) * k > PlanDefaults.MaxApplianceFootprintMm)
            {
                res.SkippedBlocks[(layer, block)] = $"mide {Math.Max(big.SizeX, big.SizeY) * k / 1000:0.#} m: es un dibujo entero insertado como bloque, no un aparato";
                continue;
            }
            string category = PlanChoices.CategoryFor(role, block);
            var cat = PlanChoices.MarkerCategories.FirstOrDefault(c => c.Label == category);
            var (markerHeight, assumed) = PlanChoices.DefaultMarkerHeight(block, role);
            double markerH = double.Parse(markerHeight.ToString("0", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
            bool chamber = (plan.UsesPipeNetwork && role == BlockRole.Sanitario && BlockNames.IsDrainageChamber(block))
                || scope == ModelScope.EquiposPci && BlockNames.IsElectricalChamber(block, layer);
            if (chamber)
            {
                var (depth, depthAssumed) = BlockNames.ChamberDepth(block);
                markerH = depth;
                plan.ChamberNotes.Add($"'{BlockNames.Clean(block)}', capa '{layer}': {refs.Count} bloques con tapa a cota 0 mm del nivel; " +
                    $"profundidad {depth:0} mm {(depthAssumed ? "SUPUESTA; compruebe la medida" : "leída del nombre")}.");
                assumed = depthAssumed;
            }
            var (elevMm, elevAssumed) = BlockElevations.For(role, block);
            bool followsNetwork = NetworkBlocks.For(scope, role, block) != null;
            double elevation = double.Parse(elevMm.ToString("0", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
            // Luminarias y detectores de techo: a la cota real del techo (falso techo o forjado, del proyecto o vinculado);
            // la altura supuesta solo vale donde no haya ninguno encima.
            bool useCeiling = role is BlockRole.Luminaria or BlockRole.MandoIluminacion or BlockRole.Pci && BlockElevations.IsCeilingMounted(role, block);
            if (elevAssumed)
                res.AssumedValues.Add($"Bloque '{BlockNames.Clean(block)}' (capa '{layer}', {BlockNames.Label(role)}): " +
                                      (useCeiling ? $"a la cota del falso techo o del forjado de encima; donde no haya ninguno, {elevation:0} mm sobre el nivel (supuesto)."
                                                  : $"altura {elevation:0} mm sobre el nivel (el plano en planta no la indica; valor habitual)."));
            if (match is null && block == WaterInlets.ValveBlockName)
            {
                res.SkippedBlocks[(layer, block)] = "llave de corte dibujada sobre la tubería: no hay ninguna familia de válvula de tubería " +
                                                    "en el proyecto ni en la biblioteca; la tubería sigue entera (cárguela y repita si la quiere)";
                continue;
            }
            if (match is null)
            {
                if (foot is null || role == BlockRole.Otro)
                {
                    res.SkippedBlocks[(layer, block)] = foot is null
                        ? "no hay familia cargada con su nombre y el bloque no tiene geometría medible"
                        : "no hay familia cargada con su nombre y no se reconoce su función (equipo, terminal, aparato…)";
                    continue;
                }
                plan.BlockPlans.Add(new BlockPlan
                {
                    Layer = layer, BlockName = block, Action = BlockAction.Marcador,
                    MarkerCategory = cat.Label is null ? BuiltInCategory.OST_GenericModel : cat.Cat,
                    HeightMm = markerH, IsChamber = chamber, ElevationMm = elevation, CeilingMounted = !followsNetwork && BlockElevations.IsCeilingMounted(role, block), UseCeilingHeight = useCeiling
                });
                if (assumed)
                    res.AssumedValues.Add($"Bloque '{BlockNames.Clean(block)}' (capa '{layer}'): sin familia cargada → marcador 3D '{category}', alto {markerH:0} mm (supuesto).");
                continue;
            }
            var symbolId = catalog.FamilySymbols.FirstOrDefault(s => s.Name == match)?.Id;
            if (symbolId is null)
            {
                res.SkippedBlocks[(layer, block)] = "la familia propuesta no está en el proyecto";
                continue;
            }
            plan.BlockPlans.Add(new BlockPlan
            {
                Layer = layer, BlockName = block, Action = BlockAction.Familia, SymbolId = symbolId, ElevationMm = elevation,
                HeightMm = markerH > 0 ? markerH : markerHeight, IsChamber = chamber,
                MarkerCategory = cat.Label is null ? BuiltInCategory.OST_GenericModel : cat.Cat,
                CeilingMounted = !followsNetwork && BlockElevations.IsCeilingMounted(role, block), UseCeilingHeight = useCeiling
            });
        }

        if (plan.Layers.Count == 0 && plan.BlockPlans.Count == 0)
        {
            res.Error = scope is ModelScope only
                ? $"En este plano no hay nada que modele el botón «{ModelScopes.Label(only)}» (o el proyecto no tiene los tipos necesarios)."
                : "Ninguna capa ni ningún bloque del plano corresponde a algo que se pueda construir en este proyecto.";
            res.Plan = plan;
            return res;
        }

        // ---- Red de tramos: igual que el asistente al pulsar «Previsualizar», pero agrupando por capa una sola vez
        var input = LayerPlanning.NetworkInput(byLayer, plan.Layers.Values.Select(lp => (lp.Layer, lp.Kind, lp.DoubleLine)), k, tol, plan.Outlines);
        // Arquetas: las líneas que caen enteras dentro de una (su contorno o su rejilla dibujados en la capa de la tubería)
        // no son tubo.
        if (scope == ModelScope.Tuberias && !fromIsometric)
        {
            var chamberFeet = drawing.Blocks.Where(DrainageChambers.IsChamber).Select(b => b.Footprint).OfType<Footprint>().ToList();
            var pipeInput = input.Where(s => plan.Layers.TryGetValue(s.Layer, out var lp) && lp.Kind == MepKind.Tuberia).ToList();
            int before = pipeInput.Count;
            DrainageChambers.RemoveOutlines(pipeInput, chamberFeet, tol / k);
            if (pipeInput.Count < before)
            {
                var kept = pipeInput.ToHashSet();
                input = input.Where(s => !(plan.Layers.TryGetValue(s.Layer, out var lp) && lp.Kind == MepKind.Tuberia) || kept.Contains(s)).ToList();
                res.DefaultDecisions.Add($"Arquetas: {before - pipeInput.Count} trozos de línea que caen enteros dentro de una arqueta (su contorno o su " +
                                         "rejilla dibujados en la capa de la tubería) no se modelan como tubo.");
            }
        }
        // Equipos de aire sin familia (ventiladores, extractores, recuperadores…: quedan como caja sin conexiones): cortan la red
        // como las arquetas. Los trozos dibujados enteros dentro de su caja no son conducto (16-12-2026: entre dos ventiladores
        // quedaban trozos y codos sueltos); y, ya hecha la red, los conductos que llegan acaban en su cara (CutAtEquipment).
        if (scope == ModelScope.Conductos && !fromIsometric && EquipmentBoxes().Count > 0)
        {
            var boxFeet = EquipmentBoxes().Select(b => b.Footprint).OfType<Footprint>().ToList();
            var ductInput = input.Where(s => plan.Layers.TryGetValue(s.Layer, out var lp) && lp.Kind == MepKind.Conducto).ToList();
            int before = ductInput.Count;
            DrainageChambers.RemoveOutlines(ductInput, boxFeet, tol / k);
            if (ductInput.Count < before)
            {
                var kept = ductInput.ToHashSet();
                input = input.Where(s => !(plan.Layers.TryGetValue(s.Layer, out var lp) && lp.Kind == MepKind.Conducto) || kept.Contains(s)).ToList();
                res.DefaultDecisions.Add($"Equipos de aire sin familia: {before - ductInput.Count} trozos de conducto dibujados enteros dentro de su caja no se modelan.");
            }
        }
        // Conductos: trozos más cortos que la mitad de su ancho (cuerpos dibujados de piezas, rejillas, compuertas o equipos
        // entre dos líneas paralelas) no son conducto: modelados como tales daban codos retorcidos y transiciones sin sentido.
        if (scope == ModelScope.Conductos && !fromIsometric)
        {
            var stubs = input.Where(s => plan.Layers.TryGetValue(s.Layer, out var lp) && lp.Kind == MepKind.Conducto &&
                                         s.WidthMm is double w && s.Start.DistanceTo(s.End) * k < 0.5 * w).ToList();
            // Trozo perpendicular no más largo que el ancho del conducto y con su centro en la boca de ese conducto: es el
            // lateral de un accesorio dibujado como caja en mitad del conducto (compuerta, silenciador…), no un ramal. Leído
            // como ramal, un conducto recto salía como dos codos solapados.
            var ducts = input.Where(s => plan.Layers.TryGetValue(s.Layer, out var lp) && lp.Kind == MepKind.Conducto).ToList();
            foreach (var sh in ducts)
            {
                if (stubs.Contains(sh)) continue;
                double ls = sh.Start.DistanceTo(sh.End) * k;
                if (ls <= 0) continue;
                foreach (var main in ducts)
                {
                    if (ReferenceEquals(main, sh) || main.Layer != sh.Layer || main.WidthMm is not double wm) continue;
                    double lm = main.Start.DistanceTo(main.End) * k;
                    if (lm <= 0 || ls > wm + tol) continue;
                    double dot = ((sh.End.X - sh.Start.X) * (main.End.X - main.Start.X) + (sh.End.Y - sh.Start.Y) * (main.End.Y - main.Start.Y)) * k * k / (ls * lm);
                    if (Math.Abs(dot) > 0.1) continue;
                    // Su centro cae en la boca del conducto (a menos de medio ancho de su extremo): cruza su final, no sale de él.
                    var mid = new P3((sh.Start.X + sh.End.X) / 2, (sh.Start.Y + sh.End.Y) / 2, 0);
                    double half = (sh.WidthMm ?? 0) / 2;   // medio largo de la caja en el sentido del conducto
                    bool touches = new[] { main.Start, main.End }.Any(q => new P3(q.X, q.Y, 0).DistanceTo(mid) * k <= wm / 2 + half + tol);
                    if (!touches) continue;
                    // Y al otro lado de la caja sigue el conducto (otro tramo paralelo con su boca también junto al centro): es un
                    // accesorio en línea. Si no, puede ser la conexión real a un equipo o un ramal, y se deja.
                    double mx = (main.End.X - main.Start.X) * k / lm, my = (main.End.Y - main.Start.Y) * k / lm;
                    double SideOf(P3 q) => ((q.X - mid.X) * mx + (q.Y - mid.Y) * my) * k;
                    // Lado de cada conducto: el de su extremo lejano (el cercano puede llegar justo al centro de la caja).
                    P3 Far(CadSegment x) => new[] { x.Start, x.End }.OrderByDescending(q => new P3(q.X, q.Y, 0).DistanceTo(mid)).First();
                    double mainSide = SideOf(Far(main));
                    bool beyond = ducts.Any(o => !ReferenceEquals(o, main) && !ReferenceEquals(o, sh) && o.Layer == main.Layer && o.WidthMm is double wo &&
                        o.Start.DistanceTo(o.End) > 0 &&
                        Math.Abs(((o.End.X - o.Start.X) * mx + (o.End.Y - o.Start.Y) * my) * k / (o.Start.DistanceTo(o.End) * k)) > 0.99 &&
                        new[] { o.Start, o.End }.Any(q => new P3(q.X, q.Y, 0).DistanceTo(mid) * k <= wo / 2 + half + tol) &&
                        SideOf(Far(o)) * mainSide < 0);
                    if (!beyond) continue;
                    stubs.Add(sh);
                    break;
                }
            }
            if (stubs.Count > 0)
            {
                input = input.Except(stubs).ToList();
                res.DefaultDecisions.Add($"Conductos: {stubs.Count} trozo(s) que no son conducto (más cortos que la mitad de su ancho, o «ramales» que caben dentro " +
                                         "del conducto del que salen: laterales de un accesorio dibujado como caja) no se modelan; antes daban codos retorcidos.");
            }
        }
        Dictionary<int, (P3 Start, P3 End)>? beforeSquaring = null;   // geometría antes de girar injertos (ver SolvePipeSlopes)
        var originalPipeSizes = new Dictionary<(string Layer, P3 Start, P3 End, double? Width), (double ValueMm, double? HeightMm, string Source)?>();
        plan.Network = NetworkBuilder.Build(input, new NetworkBuilder.Settings
        {
            UnitToMm = k, ToleranceMm = tol, MinLengthMm = PlanDefaults.MinLengthMm,
            FlattenZ = !PlanDefaults.UseCadZ && !fromIsometric, OffsetMm = translation,
            // Tuberías: escalones de pocos centímetros en el CAD (sin sitio para un codo) se enderezan.
            MaxJogMm = scope == ModelScope.Tuberias && !fromIsometric ? PlanDefaults.MaxPipeJogMm : 0,
            TransitionHints = LayerPlanning.TransitionHints(drawing),
            FittingSites = !fromIsometric && scope is ModelScope.Conductos or ModelScope.Bandejas ? LayerPlanning.FittingSites(drawing) : null,
            ThicknessLayers = plan.Layers.Values.Where(lp => lp.Kind == MepKind.Muro).Select(lp => lp.Layer).ToList(),
            GapLayers = !fromIsometric && scope is ModelScope.Tuberias or ModelScope.Conductos or ModelScope.Bandejas
                ? plan.Layers.Values.Where(lp => ModelScopes.AllowsAnyFitting(scope, lp.Kind))
                    .ToDictionary(lp => lp.Layer, lp => (lp.Kind, LayerSize(lp)), StringComparer.OrdinalIgnoreCase)
                : null,
            GapScale = gapScale,
            PrepareGapValidation = plan.UsesPipeNetwork ? ValidatePipeGaps : null,
            ReadSizesBeforeMerge = scope is ModelScope.Tuberias or ModelScope.Conductos
                ? segments => SizesBeforeMerge(drawing, plan, catalog, segments, k, translation, tol)
                : null
        });
        // Los muros no llevan piezas de unión: Revit los une solo en sus extremos.
        plan.Network.Junctions.RemoveAll(j => plan.Layers.TryGetValue(j.Layer, out var jl) && jl.Kind == MepKind.Muro);
        if (plan.Network.ShortLinksRemoved.Count > 0)
            plan.Warnings.Add($"Uniones imposibles sin unir: {plan.Network.ShortLinksRemoved.Count} trocitos de tubería de " +
                $"{plan.Network.ShortLinksRemoved.Min(j => j.OffsetMm):0}–{plan.Network.ShortLinksRemoved.Max(j => j.OffsetMm):0} mm (hasta {PlanDefaults.MaxPipeJogMm:0} mm) unían dos " +
                "tuberías dibujadas a pocos centímetros (dos codos o dos tes pegados, donde no cabe ninguna pieza): se han quitado y esas tuberías " +
                "quedan sin unir ahí; revíselo en: " + string.Join("; ", plan.Network.ShortLinksRemoved.Take(10).Select(j => j.At.ToString())) +
                (plan.Network.ShortLinksRemoved.Count > 10 ? "; …" : "") + ".");
        if (plan.Network.JogsStraightened.Count > 0)
            plan.Warnings.Add($"Escalones de tubería enderezados: {plan.Network.JogsStraightened.Count} quiebros de " +
                $"{plan.Network.JogsStraightened.Min(j => j.OffsetMm):0}–{plan.Network.JogsStraightened.Max(j => j.OffsetMm):0} mm (hasta {PlanDefaults.MaxPipeJogMm:0} mm), " +
                "donde no cabe ningún codo: el tramo más corto se ha alineado con el otro (se mueve en planta esa distancia). Revíselos en: " +
                string.Join("; ", plan.Network.JogsStraightened.Take(10).Select(j => j.At.ToString())) + (plan.Network.JogsStraightened.Count > 10 ? "; …" : "") + ".");
        // Lo que se ha limpiado del dibujo para que las uniones salgan: se dice, porque cambia lo que se modela.
        int bodies = plan.Outlines.Values.Sum(o => o.FittingBodies);
        if (bodies + plan.Network.CoaxialResolved + plan.Network.StubsAbsorbed > 0)
            res.DefaultDecisions.Add($"Piezas dibujadas con líneas (tes, manguitos, embocaduras): {bodies} cuerpos de pieza no se modelan como tramo; " +
                                     $"{plan.Network.CoaxialResolved} tramos leídos dos veces (el tubo y, por fuera, la pieza o el aislamiento) quedan en uno; " +
                                     $"{plan.Network.StubsAbsorbed} trocitos cortos de otro ancho toman el de su tubo. " +
                                     "Donde el plano dibuja un bloque de transición o reductor, el cambio de ancho se respeta.");
        // Tuberías a doble línea: cruces que el plano dibuja cortando el tubo de debajo, y restos de testa descartados.
        var crossings = plan.Outlines.Values.SelectMany(o => o.CrossingsJoined).ToList();
        int tinyLines = plan.Outlines.Values.Sum(o => o.TinyLines);
        if (crossings.Count > 0)
            res.DefaultDecisions.Add($"Cruces de tuberías: {crossings.Count} tubos cortados en el plano donde pasa otro se modelan rectos y SIN unir " +
                                     "al que pasa (el plano oculta el de debajo: van a distinta cota). Si en alguno sí hay unión, póngala a mano. " +
                                     "Ejemplos (mm, como las uniones): " + string.Join("; ", crossings.Take(5).Select(p => p + translation)
                                         .Select(p => $"({p.X:0}, {p.Y:0})")) + ".");
        if (tinyLines > 0)
            res.DefaultDecisions.Add($"Doble línea: {tinyLines} líneas de menos de 5 mm (restos de testas o de piezas) no se toman como bordes de tubo.");
        foreach (var b in drawing.Blocks.Where(b => plan.BlockPlans.Any(p => BuildPlan.Same(p, b))))
        {
            var pos = new P3(b.Position.X * k, b.Position.Y * k, PlanDefaults.UseCadZ ? b.Position.Z * k : 0) + translation;
            var f = b.Footprint;
            var foot = f is null ? null
                : new Footprint(f.CenterX * k + translation.X, f.CenterY * k + translation.Y, f.AngleRad, f.SizeX * k, f.SizeY * k);
            plan.Blocks.Add((b, pos, foot));
        }
        // Bloques dinámicos modificados (copias «*U…») y bloques en simetría: se dice cómo se han leído.
        var dynamicBlocks = plan.Blocks.Where(b => b.Block.SourceBlockName != null).ToList();
        if (dynamicBlocks.Count > 0)
            res.DefaultDecisions.Add($"Bloques dinámicos: {dynamicBlocks.Count} inserciones guardadas como copias anónimas («*U…») se reconocen " +
                                     "por el nombre de su bloque original (" + string.Join(", ", dynamicBlocks.GroupBy(b => BlockNames.Clean(b.Block.BlockName))
                                         .Select(g => $"'{g.Key}' {g.Count()}")) + "); cada una con su medida real.");
        int mirroredBlocks = plan.Blocks.Count(b => b.Block.Mirrored);
        if (mirroredBlocks > 0)
            res.DefaultDecisions.Add($"Bloques en simetría: {mirroredBlocks} (escala negativa o normal invertida en el CAD). Revit no refleja la " +
                                     "familia: se coloca en su sitio y girada para que su frente quede como en el plano; si la familia no es " +
                                     "simétrica, compruebe esas.");
        if (plan.CreateFittings && scope is not (ModelScope.Tuberias or ModelScope.Conductos))
        {
            foreach (var lp in plan.Layers.Values)
            {
                if (!ModelScopes.AllowsAnyFitting(scope, lp.Kind)) continue;
                int joints = plan.Network.Junctions.Count(j => Eq(j.Layer, lp.Layer) && plan.AllowsFitting(lp.Kind, j.Kind));
                var typeName = catalog.Types[lp.Kind].FirstOrDefault(t => t.Id == lp.TypeId)?.Name ?? "";
                var warn = catalog.FittingWarning(typeName, lp.TypeId);
                if (joints > 0 && warn != null) plan.Warnings.Add($"Capa '{lp.Layer}' ({joints} uniones): {warn}");
            }
        }
        if (scope is ModelScope.Conductos or ModelScope.Bandejas &&
            SplitAtLabelChanges(drawing, plan, catalog, scope.Value, k, translation, tol) is > 0 and var split)
            res.DefaultDecisions.Add($"{ModelScopes.Label(scope.Value)}: {split} tramos partidos donde dos rótulos distintos del mismo tramo " +
                                     "indican un cambio de medida que no se ve en planta (el alto de un conducto o de una bandeja, el " +
                                     "diámetro de un tubo dibujado con su eje): ahí se pone una reducción, entre los dos rótulos.");
        var explicitDucts = scope == ModelScope.Conductos ? ReadDuctChanges(drawing, plan, catalog, k, translation, tol) : [];
        AssignSizesFromLabels(drawing, plan, catalog, k, translation, tol, res);
        // Tuberías frigoríficas: el rótulo «3/8:5/8» es el par de tubos (líquido y gas) que la línea representa.
        if (scope == ModelScope.Tuberias &&
            drawing.Texts.Where(t => SizeAnnotations.RefrigerantSizesMm(t.Value) != null).ToList() is { Count: > 0 } refrigerant)
            res.DefaultDecisions.Add($"Tuberías frigoríficas: {refrigerant.Count} rótulos con las medidas del par de tubos en pulgadas " +
                                     $"(p. ej. «{refrigerant[0].Value.Trim()}»: líquido y gas; con tres, líquido, aspiración y descarga). " +
                                     "Cada línea del plano se modela como UN tubo con el diámetro exterior del mayor (el de gas); " +
                                     "el de líquido no se modela.");
        if (originalPipeSizes.Count > 0 && plan.Network.Gaps.Any(g => g.Closed))
            foreach (var s in plan.Network.Segments)
                if (originalPipeSizes.TryGetValue((s.Layer, s.Start, s.End, s.WidthMm), out var previous))
                {
                    if (previous.HasValue) plan.SegmentSizes[s.Index] = previous.Value;
                    else plan.SegmentSizes.Remove(s.Index);
                }
        // Injertos a 45° (saneamiento): Revit no tiene te para un ramal en ángulo; el ramal gira a 90° antes del colector.
        if (scope == ModelScope.Tuberias && !fromIsometric)
        {
            // Las etiquetas de pendiente están junto al tramo dibujado (el ramal en diagonal): se asocian con la geometría de
            // antes del giro (los tramos conservan su índice), para no perder ninguna.
            beforeSquaring = plan.Network.Segments.ToDictionary(x => x.Index, x => (x.Start, x.End));
            var squared = NetworkBuilder.SquareObliqueTees(plan.Network, s => EffectiveSize(plan, catalog, s).Width, tol,
                PlanDefaults.MinLengthMm, layer => plan.Layers.TryGetValue(layer, out var lp) && lp.Kind == MepKind.Tuberia);
            foreach (var sq in squared)
            {
                if (sq.Stub is int stub && plan.SegmentSizes.TryGetValue(sq.Branch, out var size)) plan.SegmentSizes[stub] = size;
                plan.Warnings.Add(sq.Note);
            }
            if (!squared.Any(q => !q.Note.Contains("no cabe"))) beforeSquaring = null;
            if (squared.Count > 0)
            {
                plan.Network.Junctions.RemoveAll(j => plan.Layers.TryGetValue(j.Layer, out var jl) && jl.Kind == MepKind.Muro);
                int turned = squared.Count(q => !q.Note.Contains("no cabe"));
                res.DefaultDecisions.Add($"Injertos en ángulo: {turned} ramales que llegan al colector a 45° (u otro ángulo distinto de 90°) " +
                    "giran a 90° justo antes del colector, porque Revit no tiene te para un injerto en ángulo ni la plantilla trae una pieza en Y " +
                    $"de un ramal{(squared.Count > turned ? $"; {squared.Count - turned} no caben y quedan como en el plano" : "")}. Detalle en AVISOS.");
            }
        }
        if (scope is ModelScope.Conductos) InheritDuctHeights(plan, catalog, tol);
        if (scope is ModelScope.Tuberias or ModelScope.Conductos or ModelScope.Bandejas)
            NetworkBuilder.ReclassifySizes(plan.Network, s => scope == ModelScope.Bandejas &&
                !plan.Network.Gaps.Any(g => g.Closed && g.Kind == GapKind.EnLinea &&
                    Eq(g.Layer, s.Layer) && Math.Min(s.Start.DistanceTo(g.Point), s.End.DistanceTo(g.Point)) <= tol)
                    ? null : EffectiveSize(plan, catalog, s));
        foreach (var (joint, note) in explicitDucts)
            joint.MarkUnavailableTransition(note);
        if (scope == ModelScope.Tuberias)
        {
            var pipes = plan.Network.Segments.Where(s => plan.Layers[s.Layer].Kind == MepKind.Tuberia).ToList();
            var networks = PipeNetworks.Infer(drawing, pipes, plan.Network.Junctions, k, translation, tol);
            foreach (var network in networks) AssignPipeNetwork(plan, catalog, network, network.Segments);
            plan.Slopes = SolvePipeSlopes(plan, pipes, reportAssumptions: true);
            // Redes de altura supuesta que se cruzan a la misma cota: la que va más baja baja entera lo que falte.
            var clearance = PipeClearance.Resolve(pipes, plan.Slopes, s => EffectiveSize(plan, catalog, s).Width, tol);
            plan.PipeNetworkNotes.AddRange(clearance.Notes);
            // Bajadas de aparatos que el plano deja sin unir a su tubo (acaba en el borde del círculo, o el tramo entre dos
            // lavabos está dibujado a trozos): se unen antes de planear las verticales.
            if (!fromIsometric)
            {
                bool IsPipeLayer(string l) => plan.Layers.TryGetValue(l, out var lp) && lp.Kind == MepKind.Tuberia;
                P3 ToMm(P3 p) => new P3(p.X * k, p.Y * k, 0) + new P3(translation.X, translation.Y, 0);
                var riserCircles = RiserLinks.Group(drawing.Circles.Where(c => IsPipeLayer(c.Layer))
                    .Select(c => new RiserLinks.Circle(ToMm(c.Center), 2 * c.Radius * k, c.Layer)), tol);
                var drawnPipes = drawing.Segments.Where(s => IsPipeLayer(s.Layer))
                    .Select(s => new CadSegment { Layer = s.Layer, Start = ToMm(s.Start), End = ToMm(s.End) }).ToList();
                var links = RiserLinks.Apply(plan.Network, plan.Slopes, riserCircles, drawnPipes, s => EffectiveSize(plan, catalog, s).Width,
                    (a, b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase), tol);
                foreach (var add in links.Bridges)
                {
                    CopyPipeChoice(plan, add.From, add.Segment);
                    plan.SegmentSizes[add.Segment] = (add.DiameterMm, null, "círculo de la bajada del aparato");
                }
                plan.PipeNetworkNotes.AddRange(links.Notes);
                // Tes cuyo colector no sigue recto en 3D (dos colectores de frente que salen por el ramal): Revit no las crea.
                var mains = TeeMains.Straighten(plan.Network, plan.Slopes, s => EffectiveSize(plan, catalog, s).Width, PlanDefaults.MinLengthMm);
                foreach (var cut in mains.Splits)
                {
                    CopyPipeChoice(plan, cut.Original, cut.Piece);
                    if (plan.SegmentSizes.TryGetValue(cut.Original, out var size)) plan.SegmentSizes[cut.Piece] = size;
                }
                plan.PipeNetworkNotes.AddRange(mains.Notes);
                pipes = plan.Network.Segments.Where(s => plan.Layers[s.Layer].Kind == MepKind.Tuberia).ToList();
            }
            double? Adjacent(bool above) => catalog.Levels.Select(l => (double?)((l.ElevationFt - level.ElevationFt) * 304.8))
                .Where(mm => above ? mm > SlopeRules.Epsilon : mm < -SlopeRules.Epsilon)
                .OrderBy(mm => Math.Abs(mm!.Value)).FirstOrDefault();
            plan.Risers = PipeRisers.Plan(drawing, pipes, plan.Slopes, plan.Layers.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase),
                k, translation, tol, Adjacent(true), Adjacent(false));
            foreach (var (original, piece) in PipeRisers.Split(plan.Network, plan.Slopes, plan.Risers.Risers))
            {
                CopyPipeChoice(plan, original, piece.Index);
                if (plan.SegmentSizes.TryGetValue(original, out var size)) plan.SegmentSizes[piece.Index] = size;
            }

            int nextNetwork = networks.Count + 1;
            foreach (var riser in plan.Risers.Risers)
            {
                int index = PipeRisers.Append(plan.Network, plan.Slopes, riser);
                plan.RisersBySegment[index] = riser;
                if (riser.AttachedSegment is int source) CopyPipeChoice(plan, source, index);
                else AssignPipeNetwork(plan, catalog,
                    PipeNetworks.InferLoose(drawing, nextNetwork++, riser.Layer, PipeNetworks.InPlan(riser.Base), k, translation, tol), new[] { index });
                if (riser.NominalMm is double d) plan.SegmentSizes[index] = (d, null, "rótulo de bajante");
                PipeRisers.AddJunction(plan.Network, plan.Slopes, riser, index, tol);
            }
            // Arquetas: los tubos acaban en su pared (sin codo ni te dentro) y cada una toma la profundidad de sus tubos.
            CutAtChambers();
            // Bajadas a las tomas de los aparatos sanitarios (las tuberías de agua van por el techo y bajan a cada toma).
            var (drops, dropNotes) = WaterInlets.Plan(drawing, plan.Network.Segments, plan.Network.Junctions, plan.SegmentServices,
                plan.RisersBySegment.Keys.ToHashSet(), k, translation);
            plan.Drops.AddRange(drops);
            plan.PipeNetworkNotes.AddRange(dropNotes);
            if (drops.Count > 0)
                plan.PipeNetworkNotes.Add($"Bajadas a aparatos: {drops.Count} ({drops.Count(d => d.AtEnd)} en el extremo de la tubería, " +
                                          $"{drops.Count(d => !d.AtEnd)} con te); alturas de toma SUPUESTAS en {drops.Count(d => d.Assumed)} " +
                                          "(estándar del aparato: revíselas).");
        }
        if (scope == ModelScope.Conductos && !fromIsometric) CutAtEquipment();
        if (scope is ModelScope.Tuberias or ModelScope.Conductos or ModelScope.Bandejas)
        {
            var byKind = plan.Network.Segments.GroupBy(s => plan.Layers[s.Layer].Kind)
                .ToDictionary(g => g.Key, g => g.Select(s => (s, EffectiveSize(plan, catalog, s).Width)).ToList());
            foreach (var (block, pos, foot) in plan.Blocks)
            {
                if (NetworkBlocks.For(scope, BlockNames.Role(block.BlockName, block.Layer), block.BlockName) is not { } use) continue;
                if (byKind.TryGetValue(use.Kind, out var network))
                {
                    var centre = foot == null ? pos : new P3(foot.CenterX, foot.CenterY, pos.Z);
                    bool useInsert = foot == null || foot.Contains(pos.X, pos.Y, PlanDefaults.BlockFootprintToleranceFactor * Math.Max(foot.SizeX, foot.SizeY));
                    var link = NetworkBlocks.Associate(useInsert ? pos : centre, use.Use, tol, network, block.RotationRadians,
                        useInsert ? null : foot);
                    if (link == null && useInsert && centre != pos)
                        link = NetworkBlocks.Associate(centre, use.Use, tol, network, block.RotationRadians, foot);
                    if (link != null) { plan.BlockLinks[block] = link; continue; }
                }
                res.AssumedValues.Add($"Bloque '{BlockNames.Clean(block.BlockName)}' en {pos}: sin tramo próximo de su red. Cota de colocación SUPUESTA.");
            }
        }
        if (translation.Length > 0)
            res.Notices.Add($"El dibujo está a más de 10 km del origen: se acerca X={translation.X / 1000:0.###} m, Y={translation.Y / 1000:0.###} m (configuración existente).");
        if (plan.Network.Segments.Count == 0 && plan.Blocks.Count == 0)
            res.Error = "Después de limpiar el dibujo no queda ningún tramo: puede que las unidades sean incorrectas (tramos demasiado cortos).";
        res.Plan = plan;
        return res;

        // Bloques de equipo de aire de este botón que quedarán como caja (sin familia): ventiladores, extractores…
        List<CadBlockRef> EquipmentBoxes() => drawing.Blocks.Where(b => b.Footprint is not null &&
            NetworkBlocks.For(scope, b.Role, b.BlockName)?.Use == NetworkBlockKind.Equipo &&
            plan.BlockPlans.FirstOrDefault(p => BuildPlan.Same(p, b))?.Action == BlockAction.Marcador).ToList();

        void CutAtEquipment()
        {
            var boxes = EquipmentBoxes();
            var sites = plan.Blocks.Where(b => b.FootprintMm is not null && boxes.Contains(b.Block)).ToList();
            if (sites.Count == 0) return;
            var cut = DrainageChambers.CutNetwork(plan.Network, null, sites.Select(s => s.FootprintMm!).ToList(),
                s => EffectiveSize(plan, catalog, s).Width, l => plan.Layers.TryGetValue(l, out var lp) && lp.Kind == MepKind.Conducto, tol);
            if (cut.JunctionsRemoved + cut.EndsTrimmed > 0)
                res.DefaultDecisions.Add($"Equipos de aire sin familia ({sites.Count}): {cut.EndsTrimmed} conductos acaban en la cara de su caja y " +
                                         $"{cut.JunctionsRemoved} uniones que caían dentro no se hacen (la caja no tiene conexiones: únalos a mano " +
                                         "si pone la familia del fabricante).");
        }

        void CutAtChambers()
        {
            var sites = plan.Blocks.Where(b => b.FootprintMm is not null &&
                plan.BlockPlans.Any(p => p.IsChamber && BuildPlan.Same(p, b.Block))).ToList();
            if (sites.Count == 0) return;
            var cut = DrainageChambers.CutNetwork(plan.Network, plan.Slopes, sites.Select(s => s.FootprintMm!).ToList(),
                s => EffectiveSize(plan, catalog, s).Width, l => plan.Layers.TryGetValue(l, out var lp) && lp.Kind == MepKind.Tuberia, tol);
            int deepened = 0;
            foreach (var (index, bottom) in cut.LowestBottomMm)
            {
                var (block, pos, _) = sites[index];
                if (!BlockNames.ChamberDepth(block.BlockName).Assumed) continue;   // el nombre dice su profundidad
                var bp = plan.BlockPlans.First(p => BuildPlan.Same(p, block));
                plan.ChamberDepthMm[block] = DrainageChambers.DepthFor(bp.ElevationMm + pos.Z, bottom);
                deepened++;
            }
            if (cut.JunctionsRemoved + cut.EndsTrimmed + deepened > 0)
                plan.ChamberNotes.Add($"Tubos en las arquetas: {cut.EndsTrimmed} extremos acaban en la pared de su arqueta (sin codo ni te dentro; " +
                    $"{cut.JunctionsRemoved} uniones quitadas); {deepened} arquetas toman la profundidad de sus tubos (de la tapa a " +
                    $"{DrainageChambers.BottomClearanceMm:0} mm por debajo del tubo más bajo, SUPUESTA)." +
                    (cut.PassThrough > 0 ? $" {cut.PassThrough} tubos pasan por dentro de una arqueta sin acabar en ella: revíselos." : ""));
        }

        SlopeSolution SolvePipeSlopes(BuildPlan pipePlan, IReadOnlyList<NetSegment> pipes, bool reportAssumptions)
        {
            // Tras girar injertos a 90°: las etiquetas se buscan sobre los tramos como estaban dibujados (sin los tramos nuevos).
            IReadOnlyList<NetSegment> labelled = beforeSquaring is { } before && ReferenceEquals(pipePlan, plan)
                ? pipes.Where(x => before.ContainsKey(x.Index)).Select(x => new NetSegment
                    { Layer = x.Layer, WidthMm = x.WidthMm, Index = x.Index, Start = before[x.Index].Start, End = before[x.Index].End }).ToList()
                : pipes;
            var annotations = SlopeAnnotations.Associate(drawing, labelled, k, translation, tol,
                s =>
                {
                    bool has = pipePlan.SegmentSizes.TryGetValue(s.Index, out var size);
                    bool useNominal = has && (size.Source.StartsWith("cota", StringComparison.Ordinal) || s.WidthMm == null ||
                        Math.Abs(size.ValueMm - s.WidthMm.Value) <= PlanDefaults.PipeNominalOutlineFraction * s.WidthMm.Value);
                    double nominal = has ? size.ValueMm : pipePlan.Layers[s.Layer].SizeMm;
                    double outer = catalog.PipeOuterMm(pipePlan.SegmentPipeTypes.GetValueOrDefault(s.Index) ?? pipePlan.Layers[s.Layer].TypeId,
                        nominal, s.WidthMm, useNominal, out bool assumed);
                    if (assumed && reportAssumptions) pipePlan.Warnings.Add($"Cota inferior junto a {s.Start}: diámetro exterior {outer:0.##} mm SUPUESTO igual al nominal; el tipo no tiene tamaños de segmento. Cargue el segmento correcto y revise la cota de eje.");
                    return outer;
                });
            bool documentBuried = SlopeSolver.IsBuried(drawing, Array.Empty<string>());
            var buriedLayers = pipePlan.Layers.Keys.ToDictionary(l => l, l => PipeRisers.IsBuriedLayer(l, documentBuried), StringComparer.OrdinalIgnoreCase);
            return SlopeSolver.Solve(pipes, annotations, tol, isBuriedLayer: l => buriedLayers[l]);
        }

        Func<GapProposal, string?> ValidatePipeGaps(NetworkResult network)
        {
            var initial = new BuildPlan { Scope = ModelScope.Tuberias, Network = network };
            foreach (var (layer, lp) in plan.Layers) initial.Layers[layer] = lp;
            AssignSizesFromLabels(drawing, initial, catalog, k, translation, tol, new AutoPlanResult());
            foreach (var s in network.Segments)
                originalPipeSizes[(s.Layer, s.Start, s.End, s.WidthMm)] = initial.SegmentSizes.TryGetValue(s.Index, out var size) ? size : null;
            var services = PipeNetworks.Infer(drawing, network.Segments, network.Junctions, k, translation, tol);
            foreach (var service in services) AssignPipeNetwork(initial, catalog, service, service.Segments);
            var slopes = SolvePipeSlopes(initial, network.Segments, reportAssumptions: false);
            return gap =>
            {
                int a = gap.First.Index, b = gap.Other.Index;
                if (initial.SegmentSystems.GetValueOrDefault(a) != initial.SegmentSystems.GetValueOrDefault(b))
                    return "los tramos pertenecen a sistemas distintos";
                if (initial.SegmentPipeTypes.GetValueOrDefault(a) != initial.SegmentPipeTypes.GetValueOrDefault(b))
                    return "el cierre cambiaría el tipo de la red de tubería";
                if (!slopes.Pipes.TryGetValue(a, out var sa) || !slopes.Pipes.TryGetValue(b, out var sb)) return null;
                if (Math.Abs(AxisElevation(sa, gap.Point) - AxisElevation(sb, gap.Point)) > SlopeRules.Epsilon)
                    return "los ejes prolongados tienen cotas distintas; el cierre afectaría a las pendientes existentes";
                if (gap.Kind != GapKind.Te && Math.Abs(sa.PlannedRatio - sb.PlannedRatio) > PlanDefaults.PipeSlopeToleranceRatio)
                    return "los recorridos que se unirían tienen pendientes distintas";
                return null;
            };
        }
    }

    private static double AxisElevation(SlopedPipe pipe, P3 at)
    {
        var start = PipeNetworks.InPlan(pipe.Start);
        var axis = PipeNetworks.InPlan(pipe.End) - start;
        double length2 = axis.Dot(axis);
        double along = length2 > 0 ? (PipeNetworks.InPlan(at) - start).Dot(axis) / length2 : 0;
        return pipe.Start.Z + along * (pipe.End.Z - pipe.Start.Z);
    }

    private static double LayerSize(LayerPlan layer) => layer.SizeMm > 0 ? layer.SizeMm :
        layer.HeightMm > 0 ? DefaultWidthMm(layer.Kind) : DefaultDiameterMm(layer.Kind);

    /// <summary>
    /// Conductos rectangulares sin rótulo de alto (solo el ancho dibujado): toman el alto del conducto rotulado que continúan
    /// en línea recta (por cualquiera de sus extremos, saltando otros sin rótulo). Antes llevaban el alto por defecto de la
    /// capa (200 mm) y, entre un 1300x450 y un 1100x450, salía un 1200x200 con dos reducciones de alto innecesarias.
    /// </summary>
    private static void InheritDuctHeights(BuildPlan plan, RevitCatalog catalog, double tol)
    {
        var ducts = plan.Network.Segments.Where(s => plan.Layers[s.Layer].Kind == MepKind.Conducto &&
            catalog.UsesWidthHeight(MepKind.Conducto, plan.SegmentDuctTypes.GetValueOrDefault(s.Index) ?? plan.Layers[s.Layer].TypeId)).ToList();
        double? LabelHeight(NetSegment s) => plan.SegmentSizes.TryGetValue(s.Index, out var z) && z.HeightMm is double h &&
            !z.Source.StartsWith("alto del conducto", StringComparison.Ordinal) ? h : null;
        bool Collinear(NetSegment a, NetSegment b) => Math.Abs(a.Direction.X * b.Direction.X + a.Direction.Y * b.Direction.Y + a.Direction.Z * b.Direction.Z) > 0.996;
        IEnumerable<NetSegment> Next(NetSegment s, P3 end) => ducts.Where(o => o != s && o.Layer == s.Layer && Collinear(s, o) &&
            (o.Start.DistanceTo(end) <= tol || o.End.DistanceTo(end) <= tol));
        foreach (var s in ducts.Where(d => LabelHeight(d) is null))
        {
            // Hacia los dos lados, en línea recta, hasta el primer conducto con alto rotulado.
            (double Height, NetSegment From)? found = null;
            foreach (var startEnd in new[] { s.Start, s.End })
            {
                var current = s; var end = startEnd; var seen = new HashSet<int> { s.Index };
                for (int step = 0; step < 20 && found is null; step++)
                {
                    var next = Next(current, end).FirstOrDefault(n => !seen.Contains(n.Index));
                    if (next is null) break;
                    seen.Add(next.Index);
                    if (LabelHeight(next) is double h) { found = (h, next); break; }
                    end = next.Start.DistanceTo(end) <= tol ? next.End : next.Start;
                    current = next;
                }
                if (found is not null) break;
            }
            if (found is not { } f) continue;
            double width = plan.SegmentSizes.TryGetValue(s.Index, out var own) ? own.ValueMm : s.WidthMm ?? LayerSize(plan.Layers[s.Layer]);
            plan.SegmentSizes[s.Index] = (width, f.Height, $"alto del conducto contiguo en línea ({f.Height:0} mm)");
        }
    }

    private static (double Width, double? Height) EffectiveSize(BuildPlan plan, RevitCatalog catalog, NetSegment segment)
    {
        var layer = plan.Layers[segment.Layer];
        bool found = plan.SegmentSizes.TryGetValue(segment.Index, out var size);
        double width = (plan.DuctLabelSizes.Contains(segment.Index) ? null : segment.WidthMm) ??
            (found ? size.ValueMm : LayerSize(layer));
        if (found && layer.Kind == MepKind.Tuberia &&
            (size.Source.StartsWith("cota", StringComparison.Ordinal) || size.Source == "rótulo de bajante" ||
             segment.WidthMm is double outer && Math.Abs(size.ValueMm - outer) <= PlanDefaults.PipeNominalOutlineFraction * outer))
            width = size.ValueMm;
        return (width, catalog.UsesWidthHeight(layer.Kind, plan.SegmentDuctTypes.GetValueOrDefault(segment.Index) ?? layer.TypeId)
            ? size.HeightMm ?? layer.HeightMm : null);
    }

    private static Dictionary<NetSegment, (double Width, double? Height)> SizesBeforeMerge(CadDrawing drawing, BuildPlan plan,
        RevitCatalog catalog, IReadOnlyList<NetSegment> segments, double k, P3 translation, double tolerance)
    {
        var targets = segments.Select((s, i) => new SizeTarget
        {
            Id = i.ToString(CultureInfo.InvariantCulture), Layer = s.Layer, Start = s.Start, End = s.End,
            Shape = catalog.UsesWidthHeight(plan.Layers[s.Layer].Kind, plan.Layers[s.Layer].TypeId) ? SizeShape.AnchoAlto : SizeShape.Redonda,
            EitherShape = plan.Layers[s.Layer].Kind == MepKind.Conducto
        }).ToList();
        return SizeAnnotations.Associate(drawing, targets, new SizeAnnotations.Settings
            { UnitToMm = k, OffsetMm = translation, ToleranceMm = tolerance, PropagateAlongRuns = false }).Decisions.ToDictionary(
            pair => segments[int.Parse(pair.Key, CultureInfo.InvariantCulture)], pair =>
            {
                var s = segments[int.Parse(pair.Key, CultureInfo.InvariantCulture)];
                var d = pair.Value;
                double width = d.ValueMm;
                if (plan.Layers[s.Layer].Kind == MepKind.Tuberia && s.WidthMm is double outer &&
                    !d.From.Any(f => f.Source is SizeSource.Cota or SizeSource.TextoDeCota) &&
                    Math.Abs(width - outer) > PlanDefaults.PipeNominalOutlineFraction * outer)
                    width = outer;
                return (width, d.HeightMm);
            });
    }

    /// <summary>
    /// Un conducto cuyo alto cambia (400x300 → 400x200) se dibuja en planta como UN tramo: los dos rótulos caen en el
    /// mismo tramo, se contradicen y no se aplicaba ninguno. Si los rótulos de las dos medidas están cada uno a un lado
    /// (sin mezclarse a lo largo del eje), el tramo se parte entre ellos; luego cada trozo toma su rótulo y entre los dos
    /// queda una reducción. Con tres medidas o rótulos mezclados no se toca (se informa como hasta ahora).
    /// Igual en el botón Bandejas: el alto de una bandeja (300x60 → 300x100) y el diámetro de un tubo eléctrico dibujado
    /// con su eje (Ø32 → Ø25) tampoco se ven en planta.
    /// </summary>
    private static int SplitAtLabelChanges(CadDrawing drawing, BuildPlan plan, RevitCatalog catalog, ModelScope scope, double k,
        P3 translation, double tolerance)
    {
        bool Splits(MepKind kind) => scope == ModelScope.Conductos ? kind == MepKind.Conducto : kind is MepKind.Bandeja or MepKind.TuboElectrico;
        var segments = plan.Network.Segments.ToList();
        var targets = segments.Select(s =>
        {
            var kind = plan.Layers.TryGetValue(s.Layer, out var lp) ? lp.Kind : MepKind.NoImportar;
            return new SizeTarget
            {
                Id = s.Index.ToString(CultureInfo.InvariantCulture), Layer = s.Layer, Start = s.Start, End = s.End,
                Shape = kind == MepKind.Bandeja || kind == MepKind.Conducto && catalog.UsesWidthHeight(MepKind.Conducto, lp!.TypeId)
                    ? SizeShape.AnchoAlto : SizeShape.Redonda,
                EitherShape = kind == MepKind.Conducto
            };
        }).ToList();
        var association = SizeAnnotations.Associate(drawing, targets, new SizeAnnotations.Settings
            { UnitToMm = k, OffsetMm = translation, ToleranceMm = tolerance, PropagateAlongRuns = false });
        int split = 0;
        foreach (var group in association.Annotations
                     .Where(a => a.TargetId != null && a.ValueMm != null && a.Source == SizeSource.Rotulo)
                     .GroupBy(a => a.TargetId!))
        {
            var seg = segments[int.Parse(group.Key, CultureInfo.InvariantCulture)];
            if (!plan.Layers.TryGetValue(seg.Layer, out var layer) || !Splits(layer.Kind) || seg.Length <= 0) continue;
            var dir = seg.Direction;
            double Along(SizeAnnotation a) => (a.PositionMm - seg.Start).Dot(dir);
            var sizes = group.GroupBy(a => (W: Math.Round(a.ValueMm!.Value), H: a.HeightMm is double h ? Math.Round(h) : -1))
                .Select(g => (Min: g.Min(Along), Max: g.Max(Along))).OrderBy(r => r.Min).ToList();
            if (sizes.Count != 2 || sizes[0].Max >= sizes[1].Min) continue;
            double cut = (sizes[0].Max + sizes[1].Min) / 2;
            if (cut < plan.MinLengthMm || seg.Length - cut < plan.MinLengthMm) continue;
            NetworkBuilder.SplitSegment(plan.Network, seg.Index, seg.Start + dir * cut);
            split++;
        }
        return split;
    }

    private static Dictionary<Junction, string> ReadDuctChanges(CadDrawing drawing, BuildPlan plan, RevitCatalog catalog,
        double k, P3 translation, double tolerance)
    {
        var joints = plan.Network.Junctions.Where(j => NetworkBuilder.IsAlignedPair(j, plan.Network)).ToList();
        var unsupported = new Dictionary<Junction, string>();
        if (joints.Count == 0) return unsupported;
        var targets = plan.Network.Segments.Select(s => new SizeTarget
        {
            Id = s.Index.ToString(CultureInfo.InvariantCulture), Layer = s.Layer, Start = s.Start, End = s.End,
            Shape = catalog.UsesWidthHeight(MepKind.Conducto, plan.Layers[s.Layer].TypeId) ? SizeShape.AnchoAlto : SizeShape.Redonda,
            EitherShape = true
        }).ToList();
        var decisions = SizeAnnotations.Associate(drawing, targets, new SizeAnnotations.Settings
            { UnitToMm = k, OffsetMm = translation, ToleranceMm = tolerance, PropagateAlongRuns = false }).Decisions;
        foreach (var joint in joints)
        {
            int a = joint.Ends[0].Segment, b = joint.Ends[1].Segment;
            var first = decisions.GetValueOrDefault(targets[a].Id);
            var second = decisions.GetValueOrDefault(targets[b].Id);
            if (first?.Source != SizeSource.Rotulo || second?.Source != SizeSource.Rotulo ||
                NetworkBuilder.SameSize((first.ValueMm, first.HeightMm), (second.ValueMm, second.HeightMm))) continue;
            foreach (var (index, size) in new[] { (a, first), (b, second) })
            {
                var layer = plan.Layers[joint.Layer];
                bool rectangular = size.HeightMm.HasValue;
                if (rectangular != catalog.UsesWidthHeight(MepKind.Conducto, layer.TypeId))
                {
                    var types = catalog.DuctTypesOf(rectangular ? ConnectorProfileType.Rectangular : ConnectorProfileType.Round);
                    var type = catalog.TeesFirst(types).FirstOrDefault(t => catalog.FittingWarning(t.Name, t.Id) == null) ?? catalog.TeesFirst(types).FirstOrDefault();
                    if (type == null)
                    {
                        unsupported[joint] = "el proyecto carece del tipo de conducto necesario para el cambio de forma indicado por los rótulos";
                        continue;
                    }
                    plan.SegmentDuctTypes[index] = type.Id;
                }
                plan.DuctLabelSizes.Add(index);
            }
        }
        return unsupported;
    }

    private static void CopyPipeChoice(BuildPlan plan, int source, int target)
    {
        plan.SegmentSystems[target] = plan.SegmentSystems[source];
        plan.SegmentPipeTypes[target] = plan.SegmentPipeTypes[source];
    }

    private static void AssignPipeNetwork(BuildPlan plan, RevitCatalog catalog, PipeNetworkDecision network, IReadOnlyList<int> segments)
    {
        foreach (int seg in segments) plan.SegmentServices[seg] = network.Service;
        var systems = catalog.Systems[MepKind.Tuberia];
        NamedId? Classified(params MEPSystemClassification[] classes) => classes.Select(cls => systems
            .Where(s => catalog.PipeClassifications.TryGetValue(s.Id, out var c) && c == cls &&
                PipeNetworks.Recognize(s.Name) == PipeService.Unknown)
            .OrderBy(s => s.Id.Value).FirstOrDefault()).FirstOrDefault(s => s != null);
        NamedId? system = null;
        PipeService selected = network.Service;
        foreach (var service in PipeNetworks.SystemPreferences(network.Service))
        {
            system = systems.FirstOrDefault(s => PipeNetworks.Recognize(s.Name) == service) ?? (service switch
            {
                PipeService.Sanitary => Classified(MEPSystemClassification.Sanitary),
                PipeService.Storm => Classified(MEPSystemClassification.Storm),
                PipeService.Cold => Classified(MEPSystemClassification.DomesticColdWater),
                PipeService.Hot => Classified(MEPSystemClassification.DomesticHotWater),
                PipeService.Recirculation => Classified(MEPSystemClassification.Recirculation),
                PipeService.Fire => Classified(MEPSystemClassification.FireProtectWet, MEPSystemClassification.FireProtectOther,
                    MEPSystemClassification.FireProtectDry, MEPSystemClassification.FireProtectPreaction),
                PipeService.Vent => Classified(MEPSystemClassification.Vent),
                PipeService.Heating => Classified(MEPSystemClassification.SupplyHydronic),
                PipeService.Return => Classified(MEPSystemClassification.ReturnHydronic),
                _ => null
            });
            if (system is not null) { selected = service; break; }
        }
        bool assumed = network.Service == PipeService.Unknown || selected != network.Service || system is null;
        system ??= Classified(MEPSystemClassification.OtherPipe);
        if (network.Service == PipeService.Unknown)
            system ??= systems.OrderBy(s => s.Id.Value).FirstOrDefault();

        var types = catalog.Types[MepKind.Tuberia];
        var complete = types.Where(t => catalog.FittingWarning(t.Name, t.Id) is null).ToList();
        var candidates = complete.Count > 0 ? complete : types;
        bool drainage = PipeNetworks.IsDrainage(network.Service) || PipeNetworks.IsDrainage(selected);
        string? preferredType = drainage ? PipeNetworks.DrainageType(candidates.Select(t => t.Name), network.Material) : null;
        var type = candidates.FirstOrDefault(t => t.Name == preferredType) ?? candidates[0];
        foreach (int index in segments)
        {
            plan.SegmentSystems[index] = system?.Id ?? ElementId.InvalidElementId;
            plan.SegmentPipeTypes[index] = type.Id;
        }
        string choice = system is null ? "sin sistema compatible; cargue un tipo de sistema adecuado y repita"
            : $"«{system.Name}»" + (assumed ? "; sistema SUPUESTO, revise la clasificación en Revit" : "");
        string typeReason = preferredType != null ? "material del rótulo o tipo de saneamiento" :
            drainage ? "sin tipo de material adecuado; cargue un tipo de saneamiento" : "tipo habitual";
        if (complete.Count == 0) typeReason += "; sin preferencias de enrutamiento completas";
        var first = plan.Network.Segments.First(s => s.Index == segments[0]);
        plan.PipeNetworkNotes.Add($"Red {network.Id}{(network.Segments.Count == 0 ? " (vertical suelta)" : "")}, capa '{first.Layer}', junto a {first.Start} mm: {choice} por {network.Reason}; " +
            $"tipo «{type.Name}» ({typeReason}).");
    }

    private static bool Eq(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Medidas escritas en el plano (rótulos «Ø25», «FON. AFS Ø32», «300x150» con o sin directriz, y cotas), asociadas
    /// a cada tramo al modelar. Para tuberías a doble línea, la prioridad entre contorno, cota y rótulo
    /// se resuelve en MepBuilder.ApplySize.
    /// </summary>
    private static void AssignSizesFromLabels(CadDrawing drawing, BuildPlan plan, RevitCatalog catalog, double k, P3 translation, double tol, AutoPlanResult res)
    {
        try
        {
            var targets = new List<SizeTarget>();
            foreach (var s in plan.Network.Segments)
            {
                if (!plan.Layers.TryGetValue(s.Layer, out var lp) || lp.Kind is MepKind.Muro or MepKind.NoImportar) continue;
                var shape = catalog.UsesWidthHeight(lp.Kind, plan.SegmentDuctTypes.GetValueOrDefault(s.Index) ?? lp.TypeId)
                    ? SizeShape.AnchoAlto : SizeShape.Redonda;
                targets.Add(new SizeTarget { Id = s.Index.ToString(CultureInfo.InvariantCulture), Layer = s.Layer, Start = s.Start, End = s.End, Shape = shape });
            }
            if (targets.Count == 0) return;
            var a = SizeAnnotations.Associate(drawing, targets, new SizeAnnotations.Settings { UnitToMm = k, OffsetMm = translation, ToleranceMm = tol });
            foreach (var (id, d) in a.Decisions)
                plan.SegmentSizes[int.Parse(id, CultureInfo.InvariantCulture)] = (d.ValueMm, d.HeightMm,
                    plan.UsesPipeNetwork && d.From.Any(f => f.Source is SizeSource.Cota or SizeSource.TextoDeCota) ? "cota DIMENSION (propagada si procede)" :
                    d.Source == SizeSource.Recorrido ? "rótulo del mismo recorrido" : d.Source == SizeSource.Rotulo ? "rótulo" : "cota");
            if (!plan.UsesPipeNetwork) AssignSystemsFromLabels(plan, catalog, a, res);
            int labels = a.Annotations.Count(x => x.Source == SizeSource.Rotulo);
            if (labels > 0 || a.Decisions.Count > 0)
                res.DefaultDecisions.Add($"Medidas del plano: {a.Annotations.Count(x => x.Applied)} de {a.Annotations.Count} rótulos y cotas asociados a un tramo; " +
                                         $"{a.Decisions.Count} tramos toman su medida de ellos. Las tuberías dibujadas con sus dos bordes toman el diámetro dibujado " +
                                         "(el nominal cuyo diámetro exterior se le parece), salvo que su rótulo coincida con él.");
        }
        catch (Exception ex) { res.Notices.Add("No se pudieron leer los rótulos de tamaño del plano: " + ex.Message); }
    }

    /// <summary>
    /// Tuberías de varias instalaciones en una misma capa (planos de Revit: todo en «P-PIPE»): el rótulo dice de cuál es
    /// cada red («FON. AFS Ø32» → agua fría, «ACS» → caliente, «RACS» → retorno). Cada red conectada toma el tipo de
    /// sistema que indican la mayoría de sus rótulos. Las redes sin rótulo se quedan con el de su capa.
    /// </summary>
    private static void AssignSystemsFromLabels(BuildPlan plan, RevitCatalog catalog, SizeAssociation a, AutoPlanResult res)
    {
        var systems = catalog.Systems.GetValueOrDefault(MepKind.Tuberia) ?? new List<NamedId>();
        if (systems.Count == 0) return;
        var names = new List<string> { "\u0001" }.Concat(systems.Select(s => s.Name)).ToList();
        var prefixBySeg = new Dictionary<int, string>();
        foreach (var (id, d) in a.Decisions)
            if (d.From.FirstOrDefault(f => f.Prefix != null)?.Prefix is string p)
                prefixBySeg[int.Parse(id, CultureInfo.InvariantCulture)] = p.ToUpperInvariant();
        if (prefixBySeg.Count == 0) return;
        var pipeSegs = plan.Network.Segments.Where(s => plan.Layers.TryGetValue(s.Layer, out var lp) && lp.Kind == MepKind.Tuberia).Select(s => s.Index).ToList();
        int nets = 0;
        foreach (var comp in NetworkComponents.Find(pipeSegs, plan.Network.Junctions))
        {
            var votes = comp.Where(prefixBySeg.ContainsKey).GroupBy(i => prefixBySeg[i]).OrderByDescending(g => g.Count()).ToList();
            if (votes.Count == 0) continue;
            string? sysName = PlanChoices.SuggestSystem(votes[0].Key, names);
            if (sysName is null || sysName == "\u0001") continue;
            var sysId = systems.First(s => s.Name == sysName).Id;
            foreach (int i in comp) plan.SegmentSystems[i] = sysId;
            nets++;
        }
        if (nets > 0)
            res.DefaultDecisions.Add($"Tipo de sistema por red: {nets} redes de tubería toman el sistema que dicen sus rótulos (AFS → agua fría, ACS → caliente, RACS → retorno…).");
    }

    /// <summary>Distancia (mm) a la que un rótulo de otra capa cuenta como de los conductos de una capa (ver <see cref="LooksRoundDuct"/>).</summary>
    private const double RoundDuctLabelNearMm = 600;

    /// <summary>
    /// ¿Los conductos de esta capa son redondos? Por las piezas dibujadas como bloque, por los rótulos de su capa (o de su
    /// capa de textos «…_TEXTO») o, si no hay ninguno, por los rótulos de tamaño de cualquier capa escritos junto a sus líneas
    /// (a menos de <see cref="RoundDuctLabelNearMm"/>): muchos planos ponen todos los textos en una capa común.
    /// </summary>
    private static bool LooksRoundDuct(CadDrawing drawing, string layer, double unitToMm)
    {
        int round = 0, rect = 0;
        foreach (var b in drawing.Blocks.Where(b => Eq(b.Layer, layer)))
        {
            string n = b.BlockName.ToUpperInvariant();
            if (n.Contains("REDOND") || n.Contains("ROUND")) round++;
            else if (n.Contains("RECTANG")) rect++;
        }
        if (round + rect > 0) return round > rect;
        string root = System.Text.RegularExpressions.Regex.Replace(layer, @"[-_ ](IDEN|ANNO|TEXT|TEXTO|TEXTOS)$", "", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        foreach (var t in drawing.Texts.Where(t => t.Layer.StartsWith(root, StringComparison.OrdinalIgnoreCase)))
        {
            var l = SizeAnnotations.ParseLabel(t.Value);
            if (l is not { Readable: true }) continue;
            if (l.Shape == SizeShape.Redonda) round++; else rect++;
        }
        if (round + rect > 0) return round > rect;
        var lines = drawing.Segments.Where(s => Eq(s.Layer, layer)).ToList();
        double near = RoundDuctLabelNearMm / Math.Max(unitToMm, 1e-9);
        static double Distance(P3 p, P3 a, P3 b)
        {
            var ab = b - a;
            double len2 = ab.Dot(ab);
            double t = len2 <= 0 ? 0 : Math.Clamp((p - a).Dot(ab) / len2, 0, 1);
            return (a + ab * t - p).Length;
        }
        foreach (var t in drawing.Texts)
        {
            var l = SizeAnnotations.ParseLabel(t.Value);
            if (l is not { Readable: true }) continue;
            var at = new P3(t.Position.X, t.Position.Y, 0);
            if (!lines.Any(s => Distance(at, new P3(s.Start.X, s.Start.Y, 0), new P3(s.End.X, s.End.Y, 0)) <= near)) continue;
            if (l.Shape == SizeShape.Redonda) round++; else rect++;
        }
        return round > rect;
    }

    // Mismas medidas propuestas que el asistente (PlanChoices.DefaultDiameterMm / DefaultWidthMm / DefaultHeightMm).
    private static double DefaultDiameterMm(MepKind kind) =>
        kind is MepKind.Tuberia or MepKind.TuboElectrico ? PlanDefaults.PipeDiameterMm : MepKinds.DefaultSizeMm(kind);

    private static double DefaultWidthMm(MepKind kind) =>
        kind == MepKind.Conducto ? PlanDefaults.DuctWidthMm : MepKinds.DefaultSizeMm(kind);

    private static double DefaultHeightMm(MepKind kind) =>
        kind == MepKind.Conducto ? PlanDefaults.DuctHeightMm : MepKinds.DefaultHeightMm(kind);

    /// <summary>Distancia (mm) del nivel al siguiente nivel superior, si está entre 500 y 20 000 mm (como el asistente).</summary>
    private static double? NextLevelHeightMm(RevitCatalog catalog, (string Name, ElementId Id, double ElevationFt) level)
    {
        var next = catalog.Levels.Where(l => l.ElevationFt > level.ElevationFt + 1e-6).OrderBy(l => l.ElevationFt).FirstOrDefault();
        if (next.Id is null) return null;
        double mm = (next.ElevationFt - level.ElevationFt) * 304.8;
        return mm is > 500 and < 20000 ? mm : null;
    }
}
