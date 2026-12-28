using System.Text;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using CadMepRevit.Core;
using CadMepRevit.Ui;
using View = Autodesk.Revit.DB.View;

namespace TraceBIM.Addin.Commands.Etiquetado;

/// <summary>
/// Botón «Etiquetado» (panel Anotación): etiqueta en la vista activa tuberías, conductos, bandejas, tubos y familias de
/// instalaciones con la etiqueta elegida por categoría (la misma para todos), sin pisar otras etiquetas, textos, cotas ni lo
/// modelado; si no cabe junto a su elemento, con directriz; si no cabe, se informa. Un solo Ctrl+Z.
/// Escrito desde cero según docs/ESPEC_ETIQUETADO_2026-12-14.md.
/// </summary>
[Transaction(TransactionMode.Manual)]
[Regeneration(RegenerationOption.Manual)]
public sealed class EtiquetadoCommand : IExternalCommand
{
    // Distancias en milímetros del plano impreso (se pasan a pies con la escala de la vista).
    private const double GapMm = 1.0, StepMm = 1.0, LeaderFromMm = 4.0, ClearanceMm = 0.4, CellMm = 25;

    /// <summary>Categorías que ocupan sitio aunque no se etiqueten (piezas, equipos, puertas, pilares, anotaciones).</summary>
    private static readonly BuiltInCategory[] Obstaculos =
    {
        BuiltInCategory.OST_PipeFitting, BuiltInCategory.OST_DuctFitting, BuiltInCategory.OST_CableTrayFitting, BuiltInCategory.OST_ConduitFitting,
        BuiltInCategory.OST_Doors, BuiltInCategory.OST_Windows, BuiltInCategory.OST_Columns, BuiltInCategory.OST_StructuralColumns,
        BuiltInCategory.OST_GenericModel, BuiltInCategory.OST_SpecialityEquipment, BuiltInCategory.OST_Furniture,
        BuiltInCategory.OST_RoomTags, BuiltInCategory.OST_MEPSpaceTags, BuiltInCategory.OST_GenericAnnotation,
        BuiltInCategory.OST_SpotElevations, BuiltInCategory.OST_SpotCoordinates
    };

    private static readonly System.Text.RegularExpressions.Regex Medidas =
        new("tamañ|tamano|size|diám|diam|medida|dimens|sección|seccion|ancho", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        var uidoc = commandData.Application.ActiveUIDocument;
        var doc = uidoc?.Document;
        if (doc is null || doc.IsFamilyDocument)
        {
            Messages.Error("No hay ningún proyecto abierto.", "Abra un proyecto de Revit (.rvt) y vuelva a pulsar «Etiquetado».");
            return Result.Cancelled;
        }
        var view = doc.ActiveView;
        if (view is not (ViewPlan or ViewSection) || view.IsTemplate)
        {
            Messages.Error("La vista activa no es una planta, un plano de techo ni una sección.",
                "Abra la planta (o sección) donde quiere las etiquetas y vuelva a pulsar «Etiquetado».");
            return Result.Cancelled;
        }

        // Qué hay en la vista y en la selección, por categoría, y qué etiquetas hay cargadas.
        var seleccion = new HashSet<ElementId>(uidoc!.Selection.GetElementIds());
        var etiquetados = YaEtiquetados(doc, view);
        var multicategoria = TiposDeEtiqueta(doc, BuiltInCategory.OST_MultiCategoryTags);
        var filas = new List<FilaEtiquetado>();
        var enVista = new Dictionary<string, List<Element>>();
        var tipos = new Dictionary<string, Dictionary<string, ElementId>>();
        foreach (var c in Categorias.Todas)
        {
            var lista = new FilteredElementCollector(doc, view.Id).OfCategory(c.Elemento).WhereElementIsNotElementType().ToList();
            if (lista.Count == 0) continue;
            enVista[c.Nombre] = lista;
            var propias = TiposDeEtiqueta(doc, c.Etiqueta);
            var todas = propias.Concat(multicategoria).GroupBy(p => p.Key).ToDictionary(g => g.Key, g => g.First().Value);
            tipos[c.Nombre] = todas;
            var orden = todas.Keys.OrderByDescending(n => c.Tramo && Medidas.IsMatch(n)).ThenBy(n => propias.ContainsKey(n) ? 0 : 1)
                             .ThenBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToList();
            filas.Add(new FilaEtiquetado(c.Nombre, lista.Count, lista.Count(e => seleccion.Contains(e.Id)), orden));
        }
        if (filas.Count == 0)
        {
            Messages.Error("En la vista no hay nada que se pueda etiquetar.",
                "Etiquetado trabaja con tuberías, conductos, bandejas, tubos y familias de instalaciones visibles en la vista activa.");
            return Result.Cancelled;
        }

        string clave = string.IsNullOrEmpty(doc.PathName) ? doc.Title : doc.PathName;
        var ajustes = EtiquetadoAjustes.Leer(clave);
        int seleccionados = filas.Sum(f => f.EnSeleccion);
        using var form = new EtiquetadoForm(filas, seleccionados, ajustes);
        if (form.ShowDialog() != System.Windows.Forms.DialogResult.OK) return Result.Cancelled;
        var elegidas = form.Elegidas;
        ajustes.Marcadas = elegidas.Keys.ToList();
        foreach (var p in form.EtiquetasDeTodas) ajustes.Etiquetas[p.Key] = p.Value;
        ajustes.LongitudMinimaCm = form.LongitudMinimaCm;
        ajustes.DistanciaMaximaMm = form.DistanciaMaximaMm;
        ajustes.Guardar(clave);

        // Distancias del plano impreso a pies del modelo.
        double scale = Math.Max(1, view.Scale);
        double Ft(double mm) => mm * scale / 304.8;
        var rules = new TagRules(Ft(GapMm), Ft(StepMm), Ft(LeaderFromMm), Ft(form.DistanciaMaximaMm), Ft(ClearanceMm));
        double minimo = form.LongitudMinimaCm / 30.48;
        var plano = new Plano(view);
        var scene = Escena(doc, view, plano);

        var resultado = new Resultado();
        var trabajos = new List<Trabajo>();
        foreach (var c in Categorias.Todas.Where(c => elegidas.ContainsKey(c.Nombre)))
        {
            var tipo = tipos[c.Nombre][elegidas[c.Nombre]];
            foreach (var e in enVista[c.Nombre].Where(e => !form.SoloSeleccion || seleccion.Contains(e.Id)))
            {
                if (etiquetados.Contains(e.Id)) { resultado.Anotar(c.Nombre, "ya tenían etiqueta"); continue; }
                var t = Preparar(e, c, tipo, view, plano, minimo);
                if (t is null) { resultado.Anotar(c.Nombre, c.Tramo ? "demasiado cortos" : "sin forma en la vista"); continue; }
                trabajos.Add(t);
            }
        }
        if (trabajos.Count == 0)
        {
            Messages.Info("No hay nada nuevo que etiquetar.", resultado.Resumen());
            return Result.Cancelled;
        }

        using (var tx = new Transaction(doc, "Etiquetado"))
        {
            var opciones = tx.GetFailureHandlingOptions();
            opciones.SetFailuresPreprocessor(new SinAvisos());
            tx.SetFailureHandlingOptions(opciones);
            tx.Start();
            // 1 · Cada etiqueta en su elemento, para medir lo que ocupa (su texto depende del elemento: diámetro, tamaño…).
            foreach (var t in trabajos)
            {
                try { t.Etiqueta = Crear(doc, view, t); }
                catch (Exception ex) { t.Error = ex.Message; }
            }
            doc.Regenerate();
            // 2 · Sitio para cada una: primero las familias y los tramos cortos, que tienen menos sitios donde ir.
            foreach (var t in trabajos.OrderBy(t => t.Peticion.IsRun ? 1 : 0).ThenBy(t => t.Peticion.Length))
            {
                if (t.Etiqueta is null) { resultado.Anotar(t.Categoria, "no se pudieron crear", t.Elemento, t.Error); continue; }
                var caja = plano.Caja(t.Etiqueta.get_BoundingBox(view));
                if (caja is null) { doc.Delete(t.Etiqueta.Id); resultado.Anotar(t.Categoria, "no se pudieron crear", t.Elemento, "la etiqueta no se ve en la vista"); continue; }
                var cabeza = plano.A2(t.Etiqueta.TagHeadPosition);
                double ox = caja.Value.CenterX - cabeza.X, oy = caja.Value.CenterY - cabeza.Y;
                var peticion = t.Peticion with { Width = caja.Value.Width, Height = caja.Value.Height };
                var sitio = TagPlacer.Place(scene, peticion, rules);
                if (sitio is null)
                {
                    doc.Delete(t.Etiqueta.Id);
                    resultado.Anotar(t.Categoria, "sin sitio (no se pusieron)", t.Elemento);
                    continue;
                }
                if (sitio.Leader)
                {
                    t.Etiqueta.HasLeader = true;
                    t.Etiqueta.LeaderEndCondition = LeaderEndCondition.Attached;
                }
                t.Etiqueta.TagHeadPosition = plano.A3(sitio.X - ox, sitio.Y - oy, t.Profundidad);
                resultado.Anotar(t.Categoria, sitio.Leader ? "etiquetados con directriz" : "etiquetados junto a su elemento");
            }
            tx.Commit();
        }

        string informe = resultado.Guardar(doc, view);
        Messages.Info($"Etiquetado: {resultado.Puestas} etiqueta(s) en «{view.Name}».",
            resultado.Resumen() + "\n\nCtrl+Z lo deshace todo.\nInforme: " + informe, resultado.Detalle());
        return Result.Succeeded;
    }

    // ------------------------------------------------------------------ preparación

    private sealed class Trabajo
    {
        public Trabajo(Element e, string categoria, ElementId tipo, TagRequest peticion, XYZ ancla, double profundidad, bool vertical)
        { Elemento = e; Categoria = categoria; Tipo = tipo; Peticion = peticion; Ancla = ancla; Profundidad = profundidad; Vertical = vertical; }
        public Element Elemento { get; }
        public string Categoria { get; }
        public ElementId Tipo { get; }
        public TagRequest Peticion { get; }
        public XYZ Ancla { get; }
        public double Profundidad { get; }
        public bool Vertical { get; }
        public IndependentTag? Etiqueta { get; set; }
        public string? Error { get; set; }
    }

    /// <summary>Lo que hace falta para colocar la etiqueta de un elemento; null si no se etiqueta (corto o sin forma).</summary>
    private static Trabajo? Preparar(Element e, CategoriaEtiqueta c, ElementId tipo, View view, Plano plano, double minimo)
    {
        if (c.Tramo && e.Location is LocationCurve lc && lc.Curve is { } curva)
        {
            if (curva.Length < minimo) return null;
            XYZ a3 = curva.GetEndPoint(0), b3 = curva.GetEndPoint(1), m3 = curva.Evaluate(0.5, true);
            var a = plano.A2(a3); var b = plano.A2(b3); var m = plano.A2(m3);
            double half = MedioAncho(e), dx = b.X - a.X, dy = b.Y - a.Y, len = Math.Sqrt(dx * dx + dy * dy);
            if (len > 2 * half && len > 1e-6)
                return new Trabajo(e, c.Nombre, tipo, new TagRequest(m.X, m.Y, dx / len, dy / len, len, half, null, 0, 0), m3,
                                   plano.Fondo(m3), Math.Abs(dy) > Math.Abs(dx));
            // Visto de punta (montante en planta): como una familia, alrededor de su círculo.
            return new Trabajo(e, c.Nombre, tipo, new TagRequest(m.X, m.Y, 0, 0, 0, half, Box2.Around(m.X, m.Y, 2 * half, 2 * half), 0, 0), m3,
                               plano.Fondo(m3), false);
        }
        var caja = plano.Caja(e.get_BoundingBox(view));
        if (caja is null) return null;
        var centro = (e.get_BoundingBox(view).Min + e.get_BoundingBox(view).Max) / 2;
        var p = e.Location is LocationPoint lp ? lp.Point : centro;
        return new Trabajo(e, c.Nombre, tipo, new TagRequest(caja.Value.CenterX, caja.Value.CenterY, 0, 0, 0, 0, caja, 0, 0), p, plano.Fondo(p), false);
    }

    private static IndependentTag Crear(Document doc, View view, Trabajo t)
    {
        var referencia = new Reference(t.Elemento);
        try
        {
            return IndependentTag.Create(doc, t.Tipo, view.Id, referencia, false,
                t.Vertical ? TagOrientation.Vertical : TagOrientation.Horizontal, t.Ancla);
        }
        catch (Autodesk.Revit.Exceptions.ArgumentException) when (t.Vertical)
        {
            // La familia de etiqueta no admite giro: horizontal.
            return IndependentTag.Create(doc, t.Tipo, view.Id, referencia, false, TagOrientation.Horizontal, t.Ancla);
        }
    }

    /// <summary>Medio ancho del tramo visto en la vista (diámetro exterior, ancho del conducto o de la bandeja).</summary>
    private static double MedioAncho(Element e)
    {
        foreach (var p in new[] { BuiltInParameter.RBS_PIPE_OUTER_DIAMETER, BuiltInParameter.RBS_CURVE_DIAMETER_PARAM, BuiltInParameter.RBS_CURVE_WIDTH_PARAM,
                                  BuiltInParameter.RBS_CABLETRAY_WIDTH_PARAM, BuiltInParameter.RBS_CONDUIT_OUTER_DIAM_PARAM })
        {
            var v = e.get_Parameter(p);
            if (v != null && v.HasValue && v.AsDouble() > 0) return v.AsDouble() / 2;
        }
        return 0.05;
    }

    private static Dictionary<string, ElementId> TiposDeEtiqueta(Document doc, BuiltInCategory categoria)
    {
        var r = new Dictionary<string, ElementId>();
        foreach (var s in new FilteredElementCollector(doc).OfClass(typeof(FamilySymbol)).OfCategory(categoria).Cast<FamilySymbol>())
            r[$"{s.FamilyName} : {s.Name}"] = s.Id;
        return r;
    }

    private static HashSet<ElementId> YaEtiquetados(Document doc, View view)
    {
        var r = new HashSet<ElementId>();
        foreach (var t in new FilteredElementCollector(doc, view.Id).OfClass(typeof(IndependentTag)).Cast<IndependentTag>())
            foreach (var id in t.GetTaggedLocalElementIds()) r.Add(id);
        return r;
    }

    /// <summary>
    /// Lo que ya ocupa sitio en la vista: tramos y muros como segmentos con su grosor; etiquetas, textos, cotas, piezas,
    /// familias, puertas y pilares como rectángulos.
    /// </summary>
    private static TagScene Escena(Document doc, View view, Plano plano)
    {
        var scene = new TagScene(Math.Max(1, view.Scale) * CellMm / 304.8);
        void Caja(Element e) { if (plano.Caja(e.get_BoundingBox(view)) is { } b) scene.AddBox(b); }
        foreach (var bic in new[] { BuiltInCategory.OST_PipeCurves, BuiltInCategory.OST_DuctCurves, BuiltInCategory.OST_CableTray, BuiltInCategory.OST_Conduit,
                                    BuiltInCategory.OST_FlexPipeCurves, BuiltInCategory.OST_FlexDuctCurves })
            foreach (var e in new FilteredElementCollector(doc, view.Id).OfCategory(bic).WhereElementIsNotElementType())
            {
                if (e.Location is LocationCurve lc && lc.Curve is Line l)
                {
                    var a = plano.A2(l.GetEndPoint(0)); var b = plano.A2(l.GetEndPoint(1));
                    scene.AddSegment(a.X, a.Y, b.X, b.Y, MedioAncho(e));
                }
                else Caja(e);
            }
        foreach (var w in new FilteredElementCollector(doc, view.Id).OfClass(typeof(Wall)).Cast<Wall>())
        {
            if (w.Location is LocationCurve lc && lc.Curve is Line l)
            {
                var a = plano.A2(l.GetEndPoint(0)); var b = plano.A2(l.GetEndPoint(1));
                scene.AddSegment(a.X, a.Y, b.X, b.Y, w.Width / 2);
            }
            else Caja(w);
        }
        foreach (var bic in Obstaculos.Concat(Categorias.Todas.Where(c => !c.Tramo).Select(c => c.Elemento)))
            foreach (var e in new FilteredElementCollector(doc, view.Id).OfCategory(bic).WhereElementIsNotElementType()) Caja(e);
        foreach (var t in new[] { typeof(IndependentTag), typeof(TextNote), typeof(Dimension) })
            foreach (var e in new FilteredElementCollector(doc, view.Id).OfClass(t)) Caja(e);
        return scene;
    }

    /// <summary>Paso entre el modelo y el plano de la vista (derecha y arriba de la vista).</summary>
    private sealed class Plano
    {
        private readonly XYZ _r, _u, _d;
        public Plano(View v) { _r = v.RightDirection; _u = v.UpDirection; _d = v.ViewDirection; }
        public (double X, double Y) A2(XYZ p) => (p.DotProduct(_r), p.DotProduct(_u));
        public double Fondo(XYZ p) => p.DotProduct(_d);
        public XYZ A3(double x, double y, double fondo) => _r * x + _u * y + _d * fondo;

        public Box2? Caja(BoundingBoxXYZ? b)
        {
            if (b is null) return null;
            double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
            foreach (var x in new[] { b.Min.X, b.Max.X })
                foreach (var y in new[] { b.Min.Y, b.Max.Y })
                    foreach (var z in new[] { b.Min.Z, b.Max.Z })
                    {
                        var p = A2(b.Transform.OfPoint(new XYZ(x, y, z)));
                        x0 = Math.Min(x0, p.X); y0 = Math.Min(y0, p.Y); x1 = Math.Max(x1, p.X); y1 = Math.Max(y1, p.Y);
                    }
            return x1 > x0 && y1 > y0 ? new Box2(x0, y0, x1, y1) : null;
        }
    }

    /// <summary>Los avisos de Revit al crear o mover etiquetas no interrumpen: se ignoran (el informe dice lo que pasó).</summary>
    private sealed class SinAvisos : IFailuresPreprocessor
    {
        public FailureProcessingResult PreprocessFailures(FailuresAccessor a)
        {
            foreach (var f in a.GetFailureMessages())
                if (f.GetSeverity() == FailureSeverity.Warning) a.DeleteWarning(f);
            return FailureProcessingResult.Continue;
        }
    }

    // ------------------------------------------------------------------ informe

    private sealed class Resultado
    {
        private readonly Dictionary<string, Dictionary<string, int>> _cuentas = new();
        private readonly List<string> _detalle = new();
        public int Puestas { get; private set; }

        public void Anotar(string categoria, string que, Element? e = null, string? motivo = null)
        {
            if (!_cuentas.TryGetValue(categoria, out var c)) _cuentas[categoria] = c = new Dictionary<string, int>();
            c[que] = c.TryGetValue(que, out int n) ? n + 1 : 1;
            if (que.StartsWith("etiquetados", StringComparison.Ordinal)) Puestas++;
            if (e != null) _detalle.Add($"{categoria} · {que} · Id {e.Id}{(motivo is null ? "" : " · " + motivo)}");
        }

        public string Resumen() => string.Join("\n", _cuentas.Select(c => $"{c.Key}: " + string.Join(", ", c.Value.Select(v => $"{v.Value} {v.Key}"))));
        public string Detalle() => _detalle.Count == 0 ? "Todo lo elegido se etiquetó o ya tenía etiqueta."
            : "Sin etiqueta (busque el Id con Gestionar › ID de selección):\n" + string.Join("\n", _detalle.Take(200));

        public string Guardar(Document doc, View view)
        {
            var sb = new StringBuilder();
            sb.AppendLine("ETIQUETADO");
            sb.AppendLine($"Fecha: {DateTime.Now:yyyy-MM-dd HH:mm}");
            sb.AppendLine($"Proyecto: {doc.Title} · Vista: {view.Name} (1:{view.Scale})");
            sb.AppendLine();
            sb.AppendLine(Resumen());
            sb.AppendLine();
            sb.AppendLine(Detalle());
            string ruta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CadMepRevit", "ultimo_informe_etiquetado.txt");
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
                File.WriteAllText(ruta, sb.ToString(), new UTF8Encoding(true));
                return ruta;
            }
            catch (Exception) { return "(no se pudo guardar)"; }
        }
    }
}
