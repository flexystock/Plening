using System.Globalization;
using System.Text.RegularExpressions;

namespace CadMepRevit.Core;

/// <summary>
/// Una rejilla, boca o difusor del isométrico: centro 3D local (mm), normal hacia la estancia (un eje), medidas de la cara
/// (ancho horizontal y alto, o largo y ancho si es de techo), rótulo y su «h» si la da.
/// </summary>
public sealed record IsoTerminal(string Name, string Kind, string Layer, P3 Center, P3 Normal, double WidthMm, double HeightMm,
    string Text, double? LabelHeightMm);

/// <summary>
/// Un equipo dibujado como caja (fancoil, plénum, campana, termostato…): su caja 3D local (mm), qué es
/// (<paramref name="Kind"/>: fancoil, plenum, campana, termostato, equipo), su rótulo y si su altura es supuesta.
/// <paramref name="Normal"/>: cara principal (la del termostato, hacia la estancia), si se sabe.
/// </summary>
public sealed record IsoBoxItem(string Name, string Kind, string Layer, P3 Min, P3 Max, string Text, bool PositionAssumed, P3? Normal = null)
{
    public P3 Center => new((Min.X + Max.X) / 2, (Min.Y + Max.Y) / 2, (Min.Z + Max.Z) / 2);
    public P3 Size => Max - Min;
}

/// <summary>
/// Lee isométricos en los que los conductos, equipos y rejillas están dibujados como cajas (aristas en los tres ejes del
/// isométrico) en lugar de con una línea por eje: climatización (impulsión y retorno rectangulares, fancoil, plénum,
/// rejillas, ida y retorno de agua, termostato) y los símbolos de ventilación (bocas, campana).
/// <list type="number">
/// <item>Caras: paralelogramos con lados en dos ejes del isométrico (una rejilla, la tapa de un conducto).</item>
/// <item>Cajas: tres o cuatro aristas iguales y paralelas en las esquinas de un rectángulo, o una cara con sus aristas
/// de extrusión. Las aristas en los ejes tienen su longitud real.</item>
/// <item>Altura: el papel no da la profundidad. La fijan las plomadas (líneas discontinuas verticales que bajan de un
/// elemento al suelo, donde llevan una cruz: su longitud es la altura) y se pasa de un elemento a los que toca (mismo
/// punto 3D) o a los que une una transición (se supone horizontal). Sin plomada, la «h=» del rótulo.</item>
/// <item>Cada caja de conducto da un eje con su ancho y alto; los ejes se unen en codos, tes y transiciones (las
/// transiciones excéntricas se modelan concéntricas, se avisa).</item>
/// </list>
/// No usa Revit: se prueba fuera con CadMepRevit.Tests.
/// </summary>
public static class IsoBoxReader
{
    private static readonly double C30 = Math.Sqrt(3) / 2;
    /// <summary>Dirección en el papel de los ejes X (30°), Y (150°) y Z (90°).</summary>
    private static readonly (double U, double V)[] Axes = { (C30, 0.5), (-C30, 0.5), (0, 1) };
    private const double AngleTolDeg = 3;
    /// <summary>Tolerancia de coincidencia en el papel (mm).</summary>
    private const double Tol = 12;
    /// <summary>Diámetro que se supone en las tuberías de agua sin rótulo (mm).</summary>
    public const double DefaultWaterMm = 20;

    private static readonly Regex Title = new(@"ISOM[EÉ]TRIC", RegexOptions.IgnoreCase);
    private static readonly Regex LabelLayer = new(@"TEXT|ANNO|ANOT|COTA|COORD|IDEN|ROTUL|REJILLA_COORD|GRID", RegexOptions.IgnoreCase);
    private static readonly Regex TerminalLayer = new(@"REJILL|BOCA|DIFUS|TERMINAL|GRILLE|DIFFUS", RegexOptions.IgnoreCase);
    private static readonly Regex EquipmentLayer = new(@"EQUIP|MAQUIN|CAMPANA", RegexOptions.IgnoreCase);
    private static readonly Regex WaterLayer = new(@"AGUA|HIDR|TUBER|PIPE|CALEF|FRIGO|REFRIG|WATER", RegexOptions.IgnoreCase);
    private static readonly Regex TerminalText = new(@"REJILLA|BOCA|DIFUSOR|GRILLE|DIFFUSER", RegexOptions.IgnoreCase);
    private static readonly Regex EquipmentText = new(@"FANCOIL|FAN\s*-?\s*COIL|FAN\s*COIL|PL[EÉ]NUM|CAMPANA|TERMOSTATO|UNIDAD\s+(INTERIOR|DE\s+CONDUCTOS)|RECUPERADOR|EXTRACTOR|CLIMATIZADOR|M[AÁ]QUINA", RegexOptions.IgnoreCase);

    // ---------------------------------------------------------------- geometría del papel

    private sealed class Seg
    {
        public string Layer = "";
        public (double U, double V) A, B;
        /// <summary>0 = X, 1 = Y, 2 = Z (vertical); -1 = otra dirección. A → B va en sentido positivo del eje.</summary>
        public int Axis = -1;
        public double Len;
        public bool Used;
    }

    private sealed class Piece
    {
        public int Id;
        public string Layer = "";
        /// <summary>caja, cara o linea.</summary>
        public string Shape = "";
        /// <summary>Caja: eje largo; cara: eje normal; línea: su eje.</summary>
        public int Axis;
        /// <summary>Esquina de referencia en el papel (mm).</summary>
        public (double U, double V) Ref;
        /// <summary>Extensión 3D respecto a la esquina de referencia.</summary>
        public P3 Lo, Hi;
        /// <summary>Cota (mm) de la esquina de referencia, cuando se conoce.</summary>
        public double? Z;
        public string How = "";
        public string Label = "";
        public string LabelText = "";
        public double? LabelH;
        public bool Assumed;

        // La geometría de una pieza no cambia una vez creada (solo su cota Z): esquinas, aristas y su dibujo en el papel se
        // calculan una vez (se consultan miles de veces en los isométricos grandes).
        private List<P3>? _corners;
        private List<(P3 A, P3 B)>? _edges;
        private List<(double U, double V)>? _paperCorners;
        private List<((double U, double V) A, (double U, double V) B)>? _paperEdges;
        private (double MinU, double MinV, double MaxU, double MaxV)? _paperBox;
        private bool? _ductLayer;

        public List<P3> Corners()
        {
            if (_corners is not null) return _corners;
            var xs = new[] { Lo.X, Hi.X }.Distinct().ToArray();
            var ys = new[] { Lo.Y, Hi.Y }.Distinct().ToArray();
            var zs = new[] { Lo.Z, Hi.Z }.Distinct().ToArray();
            return _corners = xs.SelectMany(x => ys.SelectMany(y => zs.Select(z => new P3(x, y, z)))).ToList();
        }

        public List<(P3 A, P3 B)> Edges()
        {
            if (_edges is not null) return _edges;
            var c = Corners();
            var list = new List<(P3, P3)>();
            for (int i = 0; i < c.Count; i++)
                for (int j = i + 1; j < c.Count; j++)
                {
                    int diff = (Math.Abs(c[i].X - c[j].X) > 1e-6 ? 1 : 0) + (Math.Abs(c[i].Y - c[j].Y) > 1e-6 ? 1 : 0) + (Math.Abs(c[i].Z - c[j].Z) > 1e-6 ? 1 : 0);
                    if (diff == 1) list.Add((c[i], c[j]));
                }
            return _edges = list;
        }

        /// <summary>Esquinas en el papel (mismo orden que <see cref="Corners"/>).</summary>
        public List<(double U, double V)> PaperCorners() => _paperCorners ??= Corners().Select(Paper).ToList();

        /// <summary>Aristas en el papel (mismo orden que <see cref="Edges"/>).</summary>
        public List<((double U, double V) A, (double U, double V) B)> PaperEdges() => _paperEdges ??= Edges().Select(e => (Paper(e.A), Paper(e.B))).ToList();

        /// <summary>Rectángulo que ocupa en el papel.</summary>
        public (double MinU, double MinV, double MaxU, double MaxV) PaperBox()
        {
            if (_paperBox is { } b) return b;
            var c = PaperCorners();
            var box = (c.Min(q => q.U), c.Min(q => q.V), c.Max(q => q.U), c.Max(q => q.V));
            _paperBox = box;
            return box;
        }

        public (double U, double V) Paper(P3 rel) { var p = ProjectVec(rel); return (Ref.U + p.U, Ref.V + p.V); }
        public P3 Size => Hi - Lo;
        public P3 RelCenter => new((Lo.X + Hi.X) / 2, (Lo.Y + Hi.Y) / 2, (Lo.Z + Hi.Z) / 2);
        public bool IsDuctLayer => _ductLayer ??= MepKinds.Suggest(Layer) == MepKind.Conducto && !TerminalLayer.IsMatch(Layer) && !EquipmentLayer.IsMatch(Layer) && !WaterLayer.IsMatch(Layer);
    }

    private static (double U, double V) ProjectVec(P3 p) => ((p.X - p.Y) * C30, (p.X + p.Y) * 0.5 + p.Z);
    private static P3 Unit(int axis) => axis switch { 0 => new P3(1, 0, 0), 1 => new P3(0, 1, 0), _ => new P3(0, 0, 1) };
    private static double Get(P3 p, int axis) => axis switch { 0 => p.X, 1 => p.Y, _ => p.Z };
    private static P3 With(P3 p, int axis, double value) => axis switch { 0 => p with { X = value }, 1 => p with { Y = value }, _ => p with { Z = value } };
    private static double Dist((double U, double V) a, (double U, double V) b) => Math.Sqrt((a.U - b.U) * (a.U - b.U) + (a.V - b.V) * (a.V - b.V));

    /// <summary>Descompone un vector del papel en los ejes <paramref name="i"/> y <paramref name="j"/> (longitudes reales).</summary>
    private static (double A, double B) Decompose((double U, double V) v, int i, int j)
    {
        var (ui, vi) = Axes[i]; var (uj, vj) = Axes[j];
        double det = ui * vj - uj * vi;
        return ((v.U * vj - uj * v.V) / det, (ui * v.V - v.U * vi) / det);
    }

    private static double DistToSegment((double U, double V) p, (double U, double V) a, (double U, double V) b, out double t)
    {
        double du = b.U - a.U, dv = b.V - a.V, l2 = du * du + dv * dv;
        t = l2 < 1e-12 ? 0 : ((p.U - a.U) * du + (p.V - a.V) * dv) / l2;
        double tc = Math.Max(0, Math.Min(1, t));
        return Dist(p, (a.U + du * tc, a.V + dv * tc));
    }

    private static int AxisOf(double du, double dv)
    {
        double deg = (Math.Atan2(dv, du) * 180 / Math.PI + 360) % 180;
        for (int a = 0; a < 3; a++)
        {
            double target = a switch { 0 => 30, 1 => 150, _ => 90 };
            if (Math.Abs(((deg - target) % 180 + 270) % 180 - 90) <= AngleTolDeg) return a;
        }
        return -1;
    }

    // ---------------------------------------------------------------- lectura

    /// <summary>
    /// Lee los isométricos dibujados con cajas (climatización). Cada uno se nombra por su título («ISOMÉTRICO … TIPO 1A»).
    /// Los conductos van en <see cref="IsoView.Pipes"/> (ancho y alto), las rejillas en <see cref="IsoView.Terminals"/>,
    /// fancoil, plénum y termostato en <see cref="IsoView.Boxes"/> y las tuberías de agua en <see cref="IsoView.Water"/>.
    /// </summary>
    public static List<IsoView> Read(CadDrawing drawing)
    {
        double k = DrawingUnits.ToMillimeters(drawing.HeaderUnit ?? DrawingUnit.Milimetros);
        var grids = IsoGrids.Find(drawing);
        var gridSegments = grids.SelectMany(g => g.GridSegments).ToHashSet();
        var segs = Segments(drawing, k, gridSegments);
        var pieces = FindPieces(segs, out var looseSkew);
        if (pieces.Count == 0) return new List<IsoView>();

        var titles = drawing.Texts.Where(t => Title.IsMatch(t.Value)).ToList();
        var titleNames = IsometricReader.TitleNames(titles);
        var groups = new Dictionary<string, List<Piece>>();
        var order = new List<string>();
        foreach (var p in pieces.OrderBy(p => p.Paper(p.RelCenter).U))
        {
            var c = p.Paper(p.RelCenter);
            string key = titles.Count == 0 ? "Isométrico 1"
                : titleNames[Enumerable.Range(0, titles.Count).OrderBy(i => Dist((titles[i].Center.X * k, titles[i].Center.Y * k), c)).First()];
            if (!groups.TryGetValue(key, out var list)) { groups[key] = list = new List<Piece>(); order.Add(key); }
            list.Add(p);
        }
        var plumbs = Plumbs(drawing, k);
        var labelSegments = LabelSegments(drawing);
        var views = new List<IsoView>();
        foreach (string key in order)
        {
            var mine = groups[key];
            // Solo isométricos de climatización: con algún conducto en caja (no un plano con cuatro rectángulos sueltos).
            if (!mine.Any(p => p.Shape == "caja" && p.IsDuctLayer)) continue;
            var view = BuildView(key, mine, looseSkew, plumbs, drawing, grids, k, labelSegments);
            if (view.Pipes.Count > 0) views.Add(view);
        }
        return views;
    }

    /// <summary>
    /// ISO-REV › Conductos (también ventilación): los isométricos de conductos del dibujo, sea cual sea su forma. Los
    /// dibujados con una línea por eje los lee <see cref="IsometricReader"/> y se les añaden las bocas, rejillas y la
    /// campana dibujadas (<see cref="AddSymbols"/>); los dibujados en volumen (cajas), <see cref="Read"/>, porque leídos con
    /// una línea por eje cada arista sería un conducto. Ordenados de izquierda a derecha en el dibujo.
    /// </summary>
    public static List<IsoView> ReadDucts(CadDrawing drawing)
    {
        // Primero los dibujados en volumen; sus líneas no se leen como conductos de una línea (sería cada arista un
        // conducto, y además muy lento: leerlas para luego descartarlas era lo que más tardaba).
        var boxes = Read(drawing);
        double k = DrawingUnits.ToMillimeters(drawing.HeaderUnit ?? DrawingUnit.Milimetros);
        double margin = 500 / k;
        bool InBoxView(P3 p) => boxes.Any(v => p.X >= v.DrawingBox.MinX - margin && p.X <= v.DrawingBox.MaxX + margin &&
                                               p.Y >= v.DrawingBox.MinY - margin && p.Y <= v.DrawingBox.MaxY + margin);
        var lines = IsometricReader.Read(drawing, kind => kind == MepKind.Conducto,
            boxes.Count == 0 ? null : s => !InBoxView(s.Start) || !InBoxView(s.End));
        static bool Overlap((double MinX, double MinY, double MaxX, double MaxY) a, (double MinX, double MinY, double MaxX, double MaxY) b) =>
            a.MinX <= b.MaxX && b.MinX <= a.MaxX && a.MinY <= b.MaxY && b.MinY <= a.MaxY;
        lines.RemoveAll(v => boxes.Any(b => Overlap(v.DrawingBox, b.DrawingBox)));
        if (lines.Count > 0)
        {
            var source = new SymbolSource(drawing, lines[0].UnitToMm);
            foreach (var v in lines) AddSymbols(v, drawing, source);
        }
        return lines.Concat(boxes).OrderBy(v => v.DrawingBox.MinX).ToList();
    }

    /// <summary>
    /// Lo que <see cref="AddSymbols(IsoView, CadDrawing)"/> lee del dibujo entero (líneas de bocas y equipos, plomadas,
    /// directrices): una vez por dibujo, no una por isométrico.
    /// </summary>
    private sealed class SymbolSource
    {
        public readonly List<Seg> Segs;
        public readonly List<Plumb> Plumbs;
        public readonly List<CadSegment> LabelSegs;

        public SymbolSource(CadDrawing drawing, double k)
        {
            var gridSegments = IsoGrids.Find(drawing).SelectMany(g => g.GridSegments).ToHashSet();
            Segs = Segments(drawing, k, gridSegments).Where(s => TerminalLayer.IsMatch(s.Layer) || EquipmentLayer.IsMatch(s.Layer)).ToList();
            Plumbs = IsoBoxReader.Plumbs(drawing, k);
            LabelSegs = LabelSegments(drawing);
        }
    }

    /// <summary>
    /// Ventilación (conductos de una línea ya leídos por <see cref="IsometricReader"/>): añade a <paramref name="view"/> las
    /// bocas y rejillas dibujadas como caras y la campana u otros equipos dibujados como cajas, en el mismo sistema local.
    /// </summary>
    public static void AddSymbols(IsoView view, CadDrawing drawing) => AddSymbols(view, drawing, new SymbolSource(drawing, view.UnitToMm));

    private static void AddSymbols(IsoView view, CadDrawing drawing, SymbolSource source)
    {
        double k = view.UnitToMm;
        var box = view.DrawingBox;
        double margin = 1500 / k;
        var segs = source.Segs.Where(s =>
            s.A.U / k >= box.MinX - margin && s.A.U / k <= box.MaxX + margin && s.A.V / k >= box.MinY - margin && s.A.V / k <= box.MaxY + margin).ToList();
        foreach (var s in segs) s.Used = false;
        var pieces = FindPieces(segs, out _);
        if (pieces.Count == 0) return;
        var origin = (view.FloorOrigin.X * k, view.FloorOrigin.Y * k);
        var plumbs = source.Plumbs;
        var texts = Texts(drawing, k, pieces);
        var labelSegs = source.LabelSegs;
        Label(pieces, texts, labelSegs, drawing, k);
        // Las bocas van en el extremo del conducto que llega a ellas (el aparato que ya leyó IsometricReader, a la «h» de
        // su rótulo); lo demás (la campana), por su plomada o su «h».
        var matched = new Dictionary<Piece, IsoFixture>();
        foreach (var p in pieces.Where(p => p.Shape == "cara"))
        {
            var c = p.Paper(p.RelCenter);
            var fixture = view.Fixtures.Select(f => (f, d: Dist(ToPaper(f.Point, origin), c))).Where(x => x.d <= 400).OrderBy(x => x.d).Select(x => x.f).FirstOrDefault();
            if (fixture is null) continue;
            p.Z = fixture.Point.Z - p.RelCenter.Z;
            p.How = $"en el extremo de su conducto ({fixture.Name})";
            matched[p] = fixture;
        }
        AnchorByPlumbs(pieces, plumbs, view.Notes);
        foreach (var p in pieces.Where(p => p.Z is null && p.LabelH is not null))
        {
            p.Z = p.LabelH!.Value - (p.Shape == "cara" ? p.RelCenter.Z : p.Hi.Z);
            p.How = "por la «h» de su rótulo";
        }
        foreach (var p in pieces.Where(p => p.Z is not null))
        {
            if (p.Shape == "cara" && !EquipmentLayer.IsMatch(p.Layer))
            {
                var t = Terminal(p, origin, null, view.Notes);
                view.Terminals.Add(matched.TryGetValue(p, out var f) ? t with { Center = f.Point } : t);
            }
            else if (p.Shape is "caja" or "cara")
                view.Boxes.Add(BoxItem(p, origin));
        }
    }

    private static List<Seg> Segments(CadDrawing drawing, double k, HashSet<int> gridSegments)
    {
        var list = new List<Seg>();
        for (int i = 0; i < drawing.Segments.Count; i++)
        {
            var s = drawing.Segments[i];
            if (gridSegments.Contains(i) || LabelLayer.IsMatch(s.Layer)) continue;
            // Solo conductos, rejillas y bocas, equipos y agua: un cuadro eléctrico dibujado como caja no es un conducto.
            if (MepKinds.Suggest(s.Layer) != MepKind.Conducto && !TerminalLayer.IsMatch(s.Layer) && !EquipmentLayer.IsMatch(s.Layer) && !WaterLayer.IsMatch(s.Layer)) continue;
            var a = (s.Start.X * k, s.Start.Y * k); var b = (s.End.X * k, s.End.Y * k);
            double len = Dist(a, b);
            if (len < 3) continue;
            int axis = AxisOf(b.Item1 - a.Item1, b.Item2 - a.Item2);
            if (axis >= 0 && (b.Item1 - a.Item1) * Axes[axis].U + (b.Item2 - a.Item2) * Axes[axis].V < 0) (a, b) = (b, a);
            list.Add(new Seg { Layer = s.Layer, A = a, B = b, Axis = axis, Len = len });
        }
        return list;
    }

    /// <summary>Caras y cajas del dibujo (todavía sin cota) y las líneas sueltas en direcciones que no son de eje.</summary>
    private static List<Piece> FindPieces(List<Seg> segs, out List<Seg> skew)
    {
        var pieces = new List<Piece>();
        var byAxis = Enumerable.Range(0, 3).Select(a => segs.Where(s => s.Axis == a).ToList()).ToArray();

        // Índices por eje (extremos y segmentos) para no comparar cada línea con todas: en un isométrico de un edificio
        // entero son miles. Los candidatos se recorren en el orden de la lista, como antes, así que el resultado es el mismo.
        double cell = Math.Max(Tol * 4, 300);
        var ends = new PointIndex<(int I, int End)>[3];
        var starts = new PointIndex<int>[3];
        var lineIndex = new SegmentIndex<int>[3];
        for (int ax = 0; ax < 3; ax++)
        {
            ends[ax] = new PointIndex<(int, int)>(cell);
            starts[ax] = new PointIndex<int>(1600);
            lineIndex[ax] = new SegmentIndex<int>(cell, Tol);
            for (int i = 0; i < byAxis[ax].Count; i++)
            {
                var l = byAxis[ax][i];
                ends[ax].Add(l.A.U, l.A.V, (i, 0));
                ends[ax].Add(l.B.U, l.B.V, (i, 1));
                starts[ax].Add(l.A.U, l.A.V, i);
                lineIndex[ax].Add(l.A, l.B, i);
            }
        }
        bool Covered((double U, double V) p, (double U, double V) q, int axis, string layer) =>
            lineIndex[axis].At(p.U, p.V).Any(i =>
            {
                var s = byAxis[axis][i];
                return s.Layer == layer && DistToSegment(p, s.A, s.B, out _) <= Tol && DistToSegment(q, s.A, s.B, out _) <= Tol;
            });

        // 1 · Caras: dos lados en ejes distintos que comparten esquina y los otros dos lados cubiertos.
        var faces = new List<Piece>();
        var faceKeys = new HashSet<string>();
        for (int a = 0; a < 3; a++)
            for (int b = a + 1; b < 3; b++)
                foreach (var s in byAxis[a])
                {
                    // Lados del otro eje que acaban junto a un extremo de este (en el orden de antes: lado, extremo, extremo).
                    var combos = new List<(int T, int Cs, int Ct)>();
                    for (int cs = 0; cs < 2; cs++)
                    {
                        var at = cs == 0 ? s.A : s.B;
                        foreach (var hit in ends[b].Near(at.U, at.V, Tol)) combos.Add((hit.Item.I, cs, hit.Item.End));
                    }
                    foreach (var (ti, csi, cti) in combos.Distinct().OrderBy(x => x.T).ThenBy(x => x.Cs).ThenBy(x => x.Ct))
                    {
                        var t = byAxis[b][ti];
                        if (t.Layer != s.Layer) continue;
                        var cs = csi == 0 ? s.A : s.B;
                        var ct = cti == 0 ? t.A : t.B;
                        if (Dist(cs, ct) > Tol) continue;
                        var corner = cs;
                        var vs = (U: (cs == s.A ? s.B : s.A).U - corner.U, V: (cs == s.A ? s.B : s.A).V - corner.V);
                        var vt = (U: (ct == t.A ? t.B : t.A).U - corner.U, V: (ct == t.A ? t.B : t.A).V - corner.V);
                        var far = (corner.U + vs.U + vt.U, corner.V + vs.V + vt.V);
                        if (!Covered((corner.U + vs.U, corner.V + vs.V), far, b, s.Layer) || !Covered((corner.U + vt.U, corner.V + vt.V), far, a, s.Layer)) continue;
                        double la = (cs == s.A ? 1 : -1) * s.Len, lb = (ct == t.A ? 1 : -1) * t.Len;
                        var rel = Unit(a) * la + Unit(b) * lb;
                        var piece = new Piece { Layer = s.Layer, Shape = "cara", Axis = 3 - a - b, Ref = corner, Lo = Min(new P3(0, 0, 0), rel), Hi = Max(new P3(0, 0, 0), rel) };
                        if (faceKeys.Add(Key(piece))) faces.Add(piece);
                    }
                }
        // Caras por sus esquinas y por sus lados (en el papel).
        var faceCornerIndex = new PointIndex<Piece>(cell);
        var faceSides = new SegmentIndex<Piece>(cell, Tol);
        foreach (var f in faces)
        {
            foreach (var c in f.PaperCorners()) faceCornerIndex.Add(c.U, c.V, f);
            foreach (var e in f.PaperEdges()) faceSides.Add(e.A, e.B, f);
        }
        IEnumerable<Piece> FacesNear(IEnumerable<(double U, double V)> points) =>
            points.SelectMany(q => faceCornerIndex.Near(q.U, q.V, Tol).Select(x => x.Item)).Distinct();

        // 2 · Cajas de aristas paralelas: 3 o 4 iguales en las esquinas de un rectángulo.
        var boxes = new List<Piece>();
        var boxKeys = new HashSet<string>();
        void AddBox(Piece p) { if (boxKeys.Add(Key(p))) boxes.Add(p); }
        for (int a = 0; a < 3; a++)
        {
            int b = a == 0 ? 1 : 0, c = 3 - a - b;
            foreach (var seed in byAxis[a])
            {
                // A menos de 1600 en cada eje de la sección: a menos de 3200 en el papel.
                var near = starts[a].Near(seed.A.U, seed.A.V, 3201).Select(x => x.Item).OrderBy(i => i).Select(i => byAxis[a][i])
                    .Where(o => o.Layer == seed.Layer && Math.Abs(o.Len - seed.Len) <= Math.Max(10, 0.02 * seed.Len))
                    .Select(o => (o, d: Decompose((o.A.U - seed.A.U, o.A.V - seed.A.V), b, c)))
                    .Where(x => Math.Abs(x.d.A) <= 1600 && Math.Abs(x.d.B) <= 1600).ToList();
                var wbs = near.Select(x => x.d.A).Where(v => Math.Abs(v) > 20).ToList();
                var wcs = near.Select(x => x.d.B).Where(v => Math.Abs(v) > 20).ToList();
                Piece? best = null; int bestCount = 0; double bestArea = double.MaxValue; List<Seg>? bestMembers = null;
                foreach (double wb in wbs)
                    foreach (double wc in wcs)
                    {
                        var members = new[] { (0.0, 0.0), (wb, 0.0), (0.0, wc), (wb, wc) }
                            .Select(t => near.FirstOrDefault(x => Math.Abs(x.d.A - t.Item1) <= 8 && Math.Abs(x.d.B - t.Item2) <= 8).o).OfType<Seg>().ToList();
                        int count = members.Count;
                        double area = Math.Abs(wb * wc);
                        if (count < 3 || count < bestCount || count == bestCount && area >= bestArea) continue;
                        var rel = Unit(b) * wb + Unit(c) * wc;
                        var lo = Min(new P3(0, 0, 0), rel); var hi = Max(new P3(0, 0, 0), rel);
                        best = new Piece { Layer = seed.Layer, Shape = "caja", Axis = a, Ref = seed.A, Lo = lo, Hi = With(hi, a, seed.Len) };
                        bestCount = count; bestArea = area; bestMembers = members;
                    }
                // Aristas que son lados de caras de otra orientación (las tapas de dos conductos vecinos) no forman una caja,
                // salvo que la caja tenga también su tapa (un fancoil dibujado entero).
                if (best is not null && bestMembers is not null)
                {
                    bool allFaceSides = bestMembers.All(m => faceSides.At(m.A.U, m.A.V).Any(f => f.Axis != a && f.PaperEdges().Any(e =>
                        DistToSegment(m.A, e.A, e.B, out _) <= Tol && DistToSegment(m.B, e.A, e.B, out _) <= Tol)));
                    var capCorners = best.Corners().Where(q => Math.Abs(Get(q, a)) < 1e-6).Select(best.Paper).ToList();
                    bool hasCap = FacesNear(capCorners).Any(f => f.Axis == a && f.PaperCorners().All(q => capCorners.Any(r => Dist(q, r) <= Tol)));
                    if (!allFaceSides || hasCap) AddBox(best);
                }
            }
        }
        // 3 · Cajas de cara + aristas de extrusión desde sus esquinas.
        var lineBoxes = boxes.ToList();
        var lineBoxCorners = new PointIndex<Piece>(cell);
        foreach (var bx in lineBoxes) foreach (var q in bx.PaperCorners()) lineBoxCorners.Add(q.U, q.V, bx);
        foreach (var f in faces)
        {
            int c = f.Axis;
            var corners = f.PaperCorners();
            if (lineBoxCorners.Near(corners[0].U, corners[0].V, Tol).Select(x => x.Item).Distinct()
                .Any(bx => corners.All(q => bx.PaperCorners().Any(r => Dist(r, q) <= Tol)))) continue;
            var ext = corners.SelectMany(q => ends[c].Near(q.U, q.V, Tol).Select(x => x.Item.I)).Distinct().OrderBy(i => i)
                .Select(i => byAxis[c][i]).Where(s => s.Layer == f.Layer)
                .Select(s => (s, atA: corners.Any(q => Dist(q, s.A) <= Tol), atB: corners.Any(q => Dist(q, s.B) <= Tol)))
                .Where(x => x.atA != x.atB).ToList();
            foreach (var g in ext.GroupBy(x => (Math.Round(x.s.Len / 10), x.atA)).Where(g => g.Count() >= 2))
            {
                double len = g.First().s.Len * (g.Key.atA ? 1 : -1);
                // Con solo dos aristas, la tapa del otro lado tiene que estar dibujada.
                var shiftPaper = ProjectVec(Unit(c) * len);
                var shifted = corners.Select(r => (r.U + shiftPaper.U, r.V + shiftPaper.V)).ToList();
                if (g.Count() == 2 && !FacesNear(shifted).Any(o => o != f && o.Axis == c && o.PaperCorners()
                        .All(q => shifted.Any(r => Dist(r, q) <= Tol)))) continue;
                var lo = f.Lo; var hi = f.Hi;
                if (len > 0) hi = With(hi, c, Get(hi, c) + len); else lo = With(lo, c, Get(lo, c) + len);
                AddBox(new Piece { Layer = f.Layer, Shape = "caja", Axis = c, Ref = f.Ref, Lo = lo, Hi = hi });
            }
        }
        // Una caja dentro de otra mayor de la misma capa (las tres aristas de un lado de un conducto largo) se descarta;
        // de dos cajas casi iguales queda una.
        // ¿Están todas las esquinas de «inner» (en el papel) sobre esquinas de «outer»? Las candidatas salen de un índice de
        // esquinas: «outer» tiene que tener una esquina junto a la primera de «inner».
        static bool CornersInside(Piece inner, Piece outer) =>
            inner.PaperCorners().All(q => outer.PaperCorners().Any(r => Dist(r, q) <= Tol));
        static IEnumerable<Piece> Candidates(PointIndex<Piece> index, Piece p) =>
            index.Near(p.PaperCorners()[0].U, p.PaperCorners()[0].V, Tol).Select(x => x.Item).Distinct();
        static void AddCorners(PointIndex<Piece> index, Piece p) { foreach (var c in p.PaperCorners()) index.Add(c.U, c.V, p); }
        var keptBoxes = new List<Piece>();
        var boxCorners = new PointIndex<Piece>(Math.Max(Tol * 4, 100));
        // A igual caja (la misma leída por ejes distintos, si está dibujada entera), la de su lado más largo como eje.
        foreach (var bx in boxes.OrderByDescending(p => Volume(p)).ThenByDescending(p => Get(p.Size, p.Axis)))
        {
            if (Candidates(boxCorners, bx).Any(o => o.Layer == bx.Layer && CornersInside(bx, o))) continue;
            keptBoxes.Add(bx);
            AddCorners(boxCorners, bx);
        }
        // Las caras que son de una caja no son rejillas.
        var keptFaces = faces.Where(f => !Candidates(boxCorners, f).Any(bx => CornersInside(f, bx))).ToList();
        // Dos caras iguales superpuestas (contorno y relleno): una.
        var uniqueFaces = new List<Piece>();
        var faceCorners = new PointIndex<Piece>(Math.Max(Tol * 4, 100));
        foreach (var f in keptFaces.OrderByDescending(f => Area(f)))
        {
            if (Candidates(faceCorners, f).Any(o => CornersInside(f, o))) continue;
            uniqueFaces.Add(f);
            AddCorners(faceCorners, f);
        }
        pieces.AddRange(keptBoxes);
        pieces.AddRange(uniqueFaces);

        // Líneas usadas por cajas y caras.
        var pieceIndex = new SegmentIndex<Piece>(Math.Max(Tol * 4, 300), Tol);
        foreach (var p in pieces) { var b = p.PaperBox(); pieceIndex.Add((b.MinU, b.MinV), (b.MaxU, b.MaxV), p); }
        foreach (var s in segs)
            foreach (var p in pieceIndex.At(s.A.U, s.A.V))
            {
                if (p.Layer != s.Layer) continue;
                bool OnEdges((double U, double V) q) => p.PaperEdges().Any(e => DistToSegment(q, e.A, e.B, out _) <= Tol);
                if (OnEdges(s.A) && OnEdges(s.B)) { s.Used = true; break; }
            }
        // Tuberías de agua: líneas sueltas en los ejes, en capas de agua.
        foreach (var s in segs.Where(s => !s.Used && s.Axis >= 0 && WaterLayer.IsMatch(s.Layer) && s.Len >= 50))
        {
            s.Used = true;
            pieces.Add(new Piece { Layer = s.Layer, Shape = "linea", Axis = s.Axis, Ref = s.A, Lo = new P3(0, 0, 0), Hi = Unit(s.Axis) * s.Len });
        }
        for (int i = 0; i < pieces.Count; i++) pieces[i].Id = i;
        skew = segs.Where(s => !s.Used && s.Axis < 0 && !WaterLayer.IsMatch(s.Layer)).ToList();
        return pieces;
    }

    private static P3 Min(P3 a, P3 b) => new(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Min(a.Z, b.Z));
    private static P3 Max(P3 a, P3 b) => new(Math.Max(a.X, b.X), Math.Max(a.Y, b.Y), Math.Max(a.Z, b.Z));
    private static double Volume(Piece p) { var s = p.Size; return Math.Max(s.X, 1) * Math.Max(s.Y, 1) * Math.Max(s.Z, 1); }
    private static double Area(Piece p) { var s = p.Size; return Math.Max(s.X, 1) * Math.Max(s.Y, 1) * Math.Max(s.Z, 1); }
    private static string Key(Piece p) =>
        p.Layer + "|" + string.Join(";", p.Corners().Select(p.Paper).Select(q => $"{Math.Round(q.U / 10)},{Math.Round(q.V / 10)}").OrderBy(s => s, StringComparer.Ordinal));

    // ---------------------------------------------------------------- plomadas y cotas

    /// <summary>Una plomada: línea discontinua vertical; su pie está en el suelo y su altura es la del punto de arriba.</summary>
    private sealed record Plumb((double U, double V) Foot, (double U, double V) Top)
    {
        public double HeightMm => Top.V - Foot.V;
    }

    private static List<Plumb> Plumbs(CadDrawing drawing, double k)
    {
        var dashes = drawing.Segments.Select(s => (A: (U: s.Start.X * k, V: s.Start.Y * k), B: (U: s.End.X * k, V: s.End.Y * k)))
            .Where(s => Math.Abs(s.A.U - s.B.U) <= 1.5 && Math.Abs(s.A.V - s.B.V) is > 3 and < 250)
            .Select(s => (U: (s.A.U + s.B.U) / 2, Lo: Math.Min(s.A.V, s.B.V), Hi: Math.Max(s.A.V, s.B.V))).ToList();
        var result = new List<Plumb>();
        foreach (var column in dashes.GroupBy(d => Math.Round(d.U / 3)))
        {
            var list = column.OrderBy(d => d.Lo).ToList();
            int start = 0;
            for (int i = 1; i <= list.Count; i++)
            {
                bool breaks = i == list.Count || list[i].Lo - list[i - 1].Hi > Math.Max(150, 4 * (list[i - 1].Hi - list[i - 1].Lo));
                if (!breaks) continue;
                var run = list.GetRange(start, i - start);
                if (run.Count >= 4 && run[^1].Hi - run[0].Lo >= 300)
                    result.Add(new Plumb((run[0].U, run[0].Lo), (run[0].U, run[^1].Hi)));
                start = i;
            }
        }
        return result;
    }

    /// <summary>Puntos 3D relativos de las aristas de la pieza que caen sobre el punto del papel.</summary>
    private static List<P3> RelAt(Piece p, (double U, double V) q, double tol = Tol)
    {
        var list = new List<P3>();
        var edges = p.Edges();
        var paper = p.PaperEdges();
        for (int i = 0; i < edges.Count; i++)
        {
            if (DistToSegment(q, paper[i].A, paper[i].B, out double t) > tol) continue;
            var (a, b) = edges[i];
            t = Math.Max(0, Math.Min(1, t));
            list.Add(a + (b - a) * t);
        }
        if (p.Shape == "linea" && list.Count == 0 && DistToSegment(q, p.Paper(p.Lo), p.Paper(p.Hi), out double tl) <= tol)
            list.Add(p.Lo + (p.Hi - p.Lo) * Math.Max(0, Math.Min(1, tl)));
        return list;
    }

    /// <summary>Puntos 3D relativos de las caras de la pieza (por dentro) que caen sobre el punto del papel.</summary>
    private static List<P3> RelOnFaces(Piece p, (double U, double V) q)
    {
        var list = new List<P3>();
        if (p.Shape == "linea") return list;
        var size = p.Size;
        for (int n = 0; n < 3; n++)
        {
            int i = n == 0 ? 1 : 0, j = 3 - n - i;
            double ei = Get(size, i), ej = Get(size, j);
            if (ei < 1 || ej < 1) continue;
            foreach (double value in Get(size, n) < 1 ? new[] { Get(p.Lo, n) } : new[] { Get(p.Lo, n), Get(p.Hi, n) })
            {
                var o = With(p.Lo, n, value);
                var op = p.Paper(o);
                var (da, db) = Decompose((q.U - op.U, q.V - op.V), i, j);
                if (da < -1 || da > ei + 1 || db < -1 || db > ej + 1) continue;
                list.Add(o + Unit(i) * da + Unit(j) * db);
            }
        }
        return list;
    }

    /// <summary>¿Se meten las dos piezas una dentro de la otra (más de 5 mm en los tres ejes) con esas cotas?</summary>
    private static bool Interpenetrate(Piece a, double za, Piece b, double zb)
    {
        var ra = IsometricReader.Lift(a.Ref.U, a.Ref.V, za); var rb = IsometricReader.Lift(b.Ref.U, b.Ref.V, zb);
        P3 loA = ra + a.Lo, hiA = ra + a.Hi, loB = rb + b.Lo, hiB = rb + b.Hi;
        for (int k = 0; k < 3; k++)
            if (Math.Min(Get(hiA, k), Get(hiB, k)) - Math.Max(Get(loA, k), Get(loB, k)) <= 5) return false;
        return true;
    }

    private static int Priority(Piece p) =>
        p.Shape == "cara" || TerminalLayer.IsMatch(p.Layer) || EquipmentLayer.IsMatch(p.Layer) || EquipmentText.IsMatch(p.Label) ? 0 : p.Shape == "caja" ? 1 : 2;

    private static void AnchorByPlumbs(List<Piece> pieces, List<Plumb> plumbs, List<string> notes)
    {
        foreach (var plumb in plumbs)
        {
            var hit = pieces.Where(p => p.Z is null).Select(p => (p, rel: RelAt(p, plumb.Top)))
                .Where(x => x.rel.Count > 0).OrderBy(x => Priority(x.p)).ThenBy(x => Volume(x.p)).FirstOrDefault();
            if (hit.p is null) continue;
            // La plomada cuelga de lo más bajo del elemento.
            double zRel = hit.rel.Min(r => r.Z);
            hit.p.Z = plumb.HeightMm - zRel;
            hit.p.How = $"plomada de {plumb.HeightMm:0} mm";
        }
    }

    // ---------------------------------------------------------------- rótulos

    private sealed record Label2(string Text, string Full, (double U, double V) At, (double U, double V)? Target, CadText Source);

    private static List<CadSegment> LabelSegments(CadDrawing drawing) =>
        drawing.Segments.Concat(drawing.AnnotationGeometry).Where(s => LabelLayer.IsMatch(s.Layer) || MepKinds.Suggest(s.Layer) == MepKind.NoImportar).ToList();

    private static List<CadText> Texts(CadDrawing drawing, double k, List<Piece> pieces)
    {
        double minU = pieces.Min(p => p.Corners().Select(p.Paper).Min(q => q.U)) - 3000, maxU = pieces.Max(p => p.Corners().Select(p.Paper).Max(q => q.U)) + 3000;
        double minV = pieces.Min(p => p.Corners().Select(p.Paper).Min(q => q.V)) - 3000, maxV = pieces.Max(p => p.Corners().Select(p.Paper).Max(q => q.V)) + 3000;
        return drawing.Texts.Where(t => t.Center.X * k >= minU && t.Center.X * k <= maxU && t.Center.Y * k >= minV && t.Center.Y * k <= maxV).ToList();
    }

    /// <summary>Pone a cada pieza el rótulo que la señala (directriz) y su «h=»; el texto sigue en la línea de debajo.</summary>
    private static void Label(List<Piece> pieces, List<CadText> texts, List<CadSegment> labelSegs, CadDrawing drawing, double k)
    {
        double textH = texts.Where(t => t.Height > 0).Select(t => t.Height).DefaultIfEmpty(50 / k).Average();
        foreach (var t in texts.Where(t => TerminalText.IsMatch(t.Value) || EquipmentText.IsMatch(t.Value)))
        {
            // Segunda línea del rótulo: justo debajo, alineada a la izquierda.
            var below = texts.Where(o => o != t && Math.Abs(o.Position.X - t.Position.X) <= 2 * textH && t.Position.Y - o.Position.Y is > 0 && t.Position.Y - o.Position.Y <= 2.2 * textH)
                .OrderBy(o => t.Position.Y - o.Position.Y).FirstOrDefault();
            string full = Clean(t.Value + (below is null ? "" : " · " + below.Value));
            var target = IsometricReader.LeaderTarget(t, labelSegs, textH, k) ?? (below is null ? null : IsometricReader.LeaderTarget(below, labelSegs, textH, k));
            var at = target is { } tg ? (tg.X * k, tg.Y * k) : (t.Center.X * k, t.Center.Y * k);
            var piece = pieces.Select(p => (p, d: p.PaperEdges().Count == 0 ? double.MaxValue
                    : p.PaperEdges().Min(e => DistToSegment(at, e.A, e.B, out _))))
                .Where(x => x.d <= (target is null ? 600 : 150)).OrderBy(x => Matches(t.Value, x.p) ? 0 : 1).ThenBy(x => x.d).Select(x => x.p).FirstOrDefault();
            if (piece is null || piece.Label.Length > 0) continue;
            piece.Label = Clean(t.Value);
            piece.LabelText = full;
            piece.LabelH = IsometricReader.ParseLevel(full, true);
        }
    }

    /// <summary>¿El rótulo encaja con la pieza (rejilla con una cara, fancoil con una caja de equipos)?</summary>
    private static bool Matches(string text, Piece p) =>
        TerminalText.IsMatch(text) ? p.Shape == "cara" || TerminalLayer.IsMatch(p.Layer)
                                   : p.Shape == "caja" && (EquipmentLayer.IsMatch(p.Layer) || Regex.IsMatch(text, "PL[EÉ]NUM", RegexOptions.IgnoreCase)) ||
                                     Regex.IsMatch(text, "TERMOSTATO", RegexOptions.IgnoreCase) && p.Shape == "cara";

    // ---------------------------------------------------------------- un isométrico

    private static IsoView BuildView(string title, List<Piece> pieces, List<Seg> skew, List<Plumb> plumbs, CadDrawing drawing, List<IsoGrid> grids, double k,
        List<CadSegment> labelSegments)
    {
        var view = new IsoView { Title = title, UnitToMm = k, Kind = MepKind.Conducto, BoxDrawn = true };
        var paper = pieces.SelectMany(p => p.Corners().Select(p.Paper)).ToList();
        double minU = paper.Min(q => q.U), maxU = paper.Max(q => q.U), minV = paper.Min(q => q.V), maxV = paper.Max(q => q.V);
        view.DrawingBox = (minU / k, minV / k, maxU / k, maxV / k);
        double GridDistance(IsoGrid g) => Math.Sqrt(Math.Pow(Math.Max(0, Math.Max(g.Box.MinX * k - maxU, minU - g.Box.MaxX * k)), 2) +
                                                    Math.Pow(Math.Max(0, Math.Max(g.Box.MinY * k - maxV, minV - g.Box.MaxY * k)), 2));
        view.Grid = grids.Where(g => GridDistance(g) <= 3000).OrderBy(GridDistance).FirstOrDefault();

        var texts = Texts(drawing, k, pieces);
        Label(pieces, texts, labelSegments, drawing, k);
        var mine = plumbs.Where(p => p.Top.U >= minU - 50 && p.Top.U <= maxU + 50 && p.Top.V >= minV - 50 && p.Top.V <= maxV + 50).ToList();
        AnchorByPlumbs(pieces, mine, view.Notes);
        int anchored = pieces.Count(p => p.Z is not null);
        Propagate(pieces, skew);
        // Sin plomada ni unión: la «h=» de su rótulo (centro de rejillas, base de equipos).
        foreach (var p in pieces.Where(p => p.Z is null && p.LabelH is not null))
        {
            p.Z = p.LabelH!.Value - (p.Shape == "cara" ? p.RelCenter.Z : p.Lo.Z);
            p.How = "«h» de su rótulo";
            Propagate(pieces, skew);
        }
        // Ida y retorno de agua dibujadas juntas: la que no toca nada va a la altura de su pareja.
        foreach (var p in pieces.Where(p => p.Z is null && p.Shape == "linea"))
        {
            var twin = pieces.Where(o => o.Z is not null && o.Shape == "linea" && o.Axis == p.Axis && Dist(o.Ref, p.Ref) <= 300).OrderBy(o => Dist(o.Ref, p.Ref)).FirstOrDefault();
            if (twin is null) continue;
            p.Z = twin.Z;
            p.How = "a la altura de la tubería que va a su lado";
            Propagate(pieces, skew);
        }
        var known = pieces.Where(p => p.Z is not null && p.Shape == "caja" && p.IsDuctLayer).ToList();
        double typicalTop = known.Count > 0 ? known.Select(p => p.Z!.Value + p.Hi.Z).OrderBy(z => z).ElementAt(known.Count / 2) : 2700;
        foreach (var p in pieces.Where(p => p.Z is null))
        {
            p.Z = typicalTop - p.Hi.Z;
            p.Assumed = true;
            p.How = "SUPUESTO";
            Propagate(pieces, skew);
        }
        if (pieces.Any(p => p.Assumed))
            view.Assumed.Add($"{pieces.Count(p => p.Assumed)} elemento(s) sin plomada, sin unión con otro situado ni «h=» en su rótulo: " +
                             $"se ponen con la parte de arriba a {typicalTop:0} mm (la de los demás conductos).");
        view.Notes.Add($"Alturas: {anchored} elemento(s) por su plomada al suelo; el resto, por los elementos que tocan.");

        // Origen local: el pie de la primera plomada (en el suelo) o la esquina del isométrico.
        var origin = mine.Count > 0 ? mine.OrderBy(p => p.Foot.U).First().Foot : (minU, minV);
        view.FloorOrigin = (origin.Item1 / k, origin.Item2 / k);
        view.PaperOrigin = view.FloorOrigin;

        // Conductos.
        // Una caja corta (menos larga que ancha) pegada a una rejilla es su plénum, no un conducto: se modela como caja con lo
        // dibujado y el conducto acaba contra ella (unirla como conducto obligaba a mover uno de los dos hasta 20 cm).
        var grilleFaces = pieces.Where(p => p.Shape == "cara" && (TerminalLayer.IsMatch(p.Layer) || TerminalText.IsMatch(p.Label))).ToList();
        bool GrillePlenum(Piece d)
        {
            var size = d.Size;
            double along = Get(size, d.Axis), across = Math.Max(Get(size, (d.Axis + 1) % 3), Get(size, (d.Axis + 2) % 3));
            if (along >= across || grilleFaces.Count == 0) return false;
            var lo = Abs(d, d.Lo, origin); var hi = Abs(d, d.Hi, origin);
            double Gap(double v, double min, double max) => v < min ? min - v : v > max ? v - max : 0;
            return grilleFaces.Any(g =>
            {
                var c = (Abs(g, g.Lo, origin) + Abs(g, g.Hi, origin)) * 0.5;
                double dx = Gap(c.X, lo.X, hi.X), dy = Gap(c.Y, lo.Y, hi.Y), dz = Gap(c.Z, lo.Z, hi.Z);
                return Math.Sqrt(dx * dx + dy * dy + dz * dz) <= 150;
            });
        }
        var plenums = pieces.Where(p => p.Shape == "caja" && p.IsDuctLayer && !EquipmentText.IsMatch(p.Label) && GrillePlenum(p)).ToHashSet();
        var ducts = pieces.Where(p => p.Shape == "caja" && p.IsDuctLayer && !EquipmentText.IsMatch(p.Label) && !plenums.Contains(p)).ToList();
        var sizeLabels = texts.Where(t => IsometricReader.ParseRect(t.Value) is not null && !TerminalText.IsMatch(t.Value) && !EquipmentText.IsMatch(t.Value)).ToList();
        var axes = new List<DuctAxis>();
        foreach (var d in ducts)
        {
            var lo = Abs(d, d.Lo, origin); var hi = Abs(d, d.Hi, origin);
            var center = (lo + hi) * 0.5;
            int a = d.Axis;
            var start = With(center, a, Get(lo, a)); var end = With(center, a, Get(hi, a));
            var size = hi - lo;
            double w = a == 0 ? size.Y : size.X, h = a == 2 ? size.Y : size.Z;
            string source = "medida dibujada";
            // Rótulo «200x150» junto al conducto.
            var mid = d.Paper(d.RelCenter);
            // Rótulos «200x150» cerca: vale el que coincide con lo dibujado; uno distinto solo si está pegado al conducto
            // (los rótulos de dos conductos paralelos quedan cerca de los dos).
            var near = sizeLabels.Select(t => (t, dist: d.Edges().Where(e => Math.Abs(Get(e.B - e.A, a)) > 1).Select(e => DistToSegment((t.Center.X * k, t.Center.Y * k), d.Paper(e.A), d.Paper(e.B), out _)).DefaultIfEmpty(double.MaxValue).Min()))
                .Where(x => x.dist <= 350).OrderBy(x => x.dist).ToList();
            bool Same((double Width, double Height) r) => Math.Abs(r.Width - w) <= 5 && Math.Abs(r.Height - h) <= 5 || Math.Abs(r.Width - h) <= 5 && Math.Abs(r.Height - w) <= 5;
            var match = near.FirstOrDefault(x => IsometricReader.ParseRect(x.t.Value) is { } r0 && Same(r0)).t;
            if (match is not null && IsometricReader.ParseRect(match.Value) is { } rm)
            {
                if (a == 2) (w, h) = (rm.Width, rm.Height);
                source = $"rótulo «{Clean(match.Value)}»";
            }
            // Una caja corta (menos larga que ancha: el plénum de una rejilla, una pieza de unión) no toma el rótulo del
            // conducto vecino aunque quede pegado: se queda con lo dibujado.
            else if (Get(size, a) < Math.Max(w, h) && near.Count > 0 && near[0].dist <= 120 && IsometricReader.ParseRect(near[0].t.Value) is { } rs)
                view.Notes.Add($"Tramo corto de {Get(size, a):0} mm dibujado de {w:0}x{h:0} junto al rótulo «{Clean(near[0].t.Value)}» de otro conducto: " +
                               $"se modela con lo dibujado (revíselo: puede ser el plénum de una rejilla).");
            else if (near.Count > 0 && near[0].dist <= 120 && IsometricReader.ParseRect(near[0].t.Value) is { } r)
            {
                view.Notes.Add($"Conducto dibujado de {w:0}x{h:0} con el rótulo «{Clean(near[0].t.Value)}»: manda el rótulo.");
                (w, h) = (r.Width, r.Height);
                source = $"rótulo «{Clean(near[0].t.Value)}» (dibujado {size.X:0}x{size.Y:0}x{size.Z:0})";
            }
            axes.Add(new DuctAxis { Layer = d.Layer, Axis = a, A = start, B = end, W = w, H = h, Source = source, PieceId = d.Id });
        }
        JoinDucts(axes, view.Notes);
        foreach (var x in axes)
            foreach (var (s, e) in x.Pieces())
                view.Pipes.Add(new IsoPipe(x.Layer, s, e, Math.Round(x.W), x.Source, 0, x.Axis == 2, 0, Math.Round(x.H)));
        var layerLength = view.Pipes.GroupBy(p => p.Layer).ToDictionary(g => g.Key, g => g.Sum(p => p.Length));
        view.Layer = layerLength.OrderByDescending(kv => kv.Value).Select(kv => kv.Key).FirstOrDefault() ?? "";
        view.SeveralServices = layerLength.Count > 1;

        // Rejillas, equipos, termostato y agua.
        foreach (var p in pieces.Where(p => p.Shape == "cara"))
        {
            bool thermostat = Regex.IsMatch(p.Label, "TERMOSTATO|SONDA|MANDO", RegexOptions.IgnoreCase) ||
                              EquipmentLayer.IsMatch(p.Layer) && Math.Max(Math.Max(p.Size.X, p.Size.Y), p.Size.Z) <= 250;
            if (thermostat) view.Boxes.Add(BoxItem(p, origin) with { Kind = "termostato", Name = p.Label.Length > 0 ? p.Label : "TERMOSTATO", Normal = Unit(p.Axis) });
            else if (TerminalLayer.IsMatch(p.Layer) || TerminalText.IsMatch(p.Label))
                view.Terminals.Add(Terminal(p, origin, axes, view.Notes));
        }
        foreach (var p in pieces.Where(p => p.Shape == "caja" && !ducts.Contains(p)))
            view.Boxes.Add(plenums.Contains(p)
                ? BoxItem(p, origin) with { Kind = "plenum", Name = "PLÉNUM DE REJILLA", Text = "Plénum de rejilla (caja corta junto a una rejilla)" }
                : BoxItem(p, origin));
        if (plenums.Count > 0)
            view.Notes.Add($"{plenums.Count} caja(s) corta(s) junto a una rejilla se modelan como plénum de rejilla (caja con su medida dibujada), " +
                           "no como conducto: el conducto acaba contra ella. Revíselo.");
        foreach (var p in pieces.Where(p => p.Shape == "linea"))
        {
            var s = Abs(p, p.Lo, origin); var e = Abs(p, p.Hi, origin);
            view.Water.Add(new IsoPipe(p.Layer, s, e, DefaultWaterMm, "SUPUESTO", 0, p.Axis == 2));
        }
        if (view.Water.Count > 0)
            view.Assumed.Add($"Tuberías de agua del fancoil sin rótulo de diámetro: Ø{DefaultWaterMm:0} mm SUPUESTO.");
        foreach (var p in pieces.Where(p => p.Assumed)) view.Trace.Add($"Pieza {p.Shape} {p.Layer} «{p.Label}»: altura SUPUESTA.");
        foreach (var t in view.Terminals.Where(t => t.LabelHeightMm is double h && Math.Abs(h - t.Center.Z) > 60))
            view.Notes.Add($"{t.Name}: el rótulo dice h={t.LabelHeightMm / 1000:0.00} m y el dibujo la pone a {t.Center.Z / 1000:0.00} m (centro): se respeta el dibujo, que la une a su conducto.");
        return view;
    }

    private static P3 Abs(Piece p, P3 rel, (double U, double V) origin)
    {
        var refPoint = IsometricReader.Lift(p.Ref.U - origin.U, p.Ref.V - origin.V, p.Z ?? 0);
        return refPoint + rel;
    }

    private static (double U, double V) ToPaper(P3 local, (double U, double V) origin)
    {
        var q = ProjectVec(local);
        return (origin.U + q.U, origin.V + q.V);
    }

    private static IsoBoxItem BoxItem(Piece p, (double U, double V) origin)
    {
        string text = p.LabelText.Length > 0 ? p.LabelText : p.Label;
        // Primero lo que dice su propio rótulo («PLENUM DE RETORNO · aspiración del fancoil» es el plénum).
        string own = p.Label.Length > 0 ? p.Label : text;
        string kind = Regex.IsMatch(own, "PL[EÉ]NUM", RegexOptions.IgnoreCase) ? "plenum"
            : Regex.IsMatch(own, "FAN\\s*-?\\s*COIL|UNIDAD", RegexOptions.IgnoreCase) ? "fancoil"
            : Regex.IsMatch(text, "PL[EÉ]NUM", RegexOptions.IgnoreCase) ? "plenum"
            : Regex.IsMatch(text, "CAMPANA", RegexOptions.IgnoreCase) || Regex.IsMatch(p.Layer, "CAMPANA", RegexOptions.IgnoreCase) ? "campana"
            : Regex.IsMatch(text, "TERMOSTATO", RegexOptions.IgnoreCase) ? "termostato"
            : "equipo";
        return new IsoBoxItem(p.Label.Length > 0 ? p.Label : kind.ToUpperInvariant(), kind, p.Layer, Abs(p, p.Lo, origin), Abs(p, p.Hi, origin), text, p.Assumed);
    }

    /// <summary>Rejilla o boca: hacia la estancia es el lado contrario al conducto que la alimenta (de techo: hacia abajo).</summary>
    private static IsoTerminal Terminal(Piece p, (double U, double V) origin, List<DuctAxis>? ducts, List<string> notes)
    {
        var lo = Abs(p, p.Lo, origin); var hi = Abs(p, p.Hi, origin);
        var center = (lo + hi) * 0.5;
        int n = p.Axis;
        double sign = n == 2 ? -1 : 0;
        var feed = ducts?.SelectMany(d => new[] { (d, end: d.A), (d, end: d.B) })
            .OrderBy(x => x.end.DistanceTo(center)).FirstOrDefault();
        if (feed is { } f && f.d is not null && f.end.DistanceTo(center) <= 1500)
        {
            var other = f.end == f.d.A ? f.d.B : f.d.A;
            double side = Get(center, n) - Get((f.end + other) * 0.5, n);
            if (Math.Abs(side) > 1) sign = Math.Sign(side);
        }
        if (sign == 0) sign = 1;
        var size = hi - lo;
        double w, h;
        if (n == 2) { w = Math.Max(size.X, size.Y); h = Math.Min(size.X, size.Y); }
        else { w = n == 0 ? size.Y : size.X; h = size.Z; }
        string text = p.LabelText.Length > 0 ? p.LabelText : p.Label;
        string kind = Regex.IsMatch(text, "IMPULSI", RegexOptions.IgnoreCase) ? "impulsión"
            : Regex.IsMatch(text, "RETORNO", RegexOptions.IgnoreCase) ? "retorno"
            : Regex.IsMatch(text, "EXTRACC|BOCA", RegexOptions.IgnoreCase) ? "extracción" : "";
        if (IsometricReader.ParseRect(p.Label) is { } r && (Math.Abs(r.Width - w) > 5 || Math.Abs(r.Height - h) > 5))
        {
            notes.Add($"{p.Label}: dibujada de {w:0}x{h:0}; manda el rótulo.");
            (w, h) = (r.Width, r.Height);
        }
        return new IsoTerminal(p.Label.Length > 0 ? p.Label : (n == 2 ? "BOCA" : "REJILLA"), kind, p.Layer, center, Unit(n) * sign, w, h, text, p.LabelH);
    }

    // ---------------------------------------------------------------- uniones entre piezas (cotas)

    /// <summary>
    /// Pasa la cota de las piezas situadas a las que tocan: dos piezas que comparten puntos del papel en sus aristas están
    /// en el mismo punto 3D (se vota la diferencia de cota con todos los puntos comunes); una línea suelta (transición)
    /// entre dos piezas se toma horizontal.
    /// </summary>
    private static void Propagate(List<Piece> pieces, List<Seg> skew)
    {
        // Cola de prioridad de uniones de una pieza situada a otra sin situar: la más segura (más votos) primero y, a
        // igualdad, en el mismo orden de siempre (pares de piezas por su orden; después las transiciones). Cada vez que se
        // sitúa una pieza se añaden solo sus uniones (antes se recalculaban todas en cada vuelta: muy lento con cientos de
        // piezas). El resultado es el mismo.
        if (!pieces.Any(p => p.Z is null)) return;
        var pos = new Dictionary<Piece, int>();
        for (int i = 0; i < pieces.Count; i++) pos[pieces[i]] = i;
        bool Overlap(Piece a, Piece b)
        {
            var x = a.PaperBox(); var y = b.PaperBox();
            return x.MinU <= y.MaxU + Tol && y.MinU <= x.MaxU + Tol && x.MinV <= y.MaxV + Tol && y.MinV <= x.MaxV + Tol;
        }
        // Extremos de cada línea suelta (transición) sobre las piezas, con sus puntos 3D relativos; y de qué líneas es cada pieza.
        var index = new SegmentIndex<Piece>(Math.Max(Tol * 4, 300), Tol);
        foreach (var p in pieces) { var bx = p.PaperBox(); index.Add((bx.MinU, bx.MinV), (bx.MaxU, bx.MaxV), p); }
        var skewEnds = new List<List<(int Pos, List<P3> Ra, List<P3> Rb)>>();
        var skewOf = pieces.Select(_ => new List<int>()).ToList();
        for (int si = 0; si < skew.Count; si++)
        {
            var near = index.At(skew[si].A.U, skew[si].A.V).Concat(index.At(skew[si].B.U, skew[si].B.V)).Distinct()
                .Where(pos.ContainsKey).Select(p => (Pos: pos[p], Ra: RelAt(p, skew[si].A), Rb: RelAt(p, skew[si].B)))
                .Where(x => x.Ra.Count > 0 || x.Rb.Count > 0).OrderBy(x => x.Pos).ToList();
            skewEnds.Add(near);
            foreach (var x in near) skewOf[x.Pos].Add(si);
        }
        var queue = new PriorityQueue<(Piece A, Piece B, double Delta, double Support), (double, int, int, int, int)>();
        void AddLinksFrom(Piece a)
        {
            int ia = pos[a];
            foreach (var b in pieces)
            {
                if (b.Z is not null || !Overlap(a, b)) continue;
                // Votos: esquinas de una pieza sobre las aristas o las caras de la otra (mismo punto 3D: misma cota).
                var votes = new List<(double Delta, bool Corner)>();
                foreach (var c in a.Corners())
                    foreach (var r in RelAt(b, a.Paper(c)).Concat(RelOnFaces(b, a.Paper(c))))
                        votes.Add((c.Z - r.Z, b.Corners().Any(bc => (bc - r).Length < 1)));
                foreach (var c in b.Corners())
                    foreach (var r in RelAt(a, b.Paper(c)).Concat(RelOnFaces(a, b.Paper(c))))
                        votes.Add((r.Z - c.Z, a.Corners().Any(ac => (ac - r).Length < 1)));
                // Una solución que mete una pieza dentro de la otra es una coincidencia del papel, no un contacto.
                votes = votes.Where(v => !Interpenetrate(a, a.Z!.Value, b, a.Z!.Value + v.Delta)).ToList();
                if (votes.Count == 0) continue;
                var best = votes.GroupBy(v => Math.Round(v.Delta / 5)).Select(g => (Delta: g.Average(v => v.Delta), Support: g.Count() + 0.5 * g.Count(v => v.Corner)))
                    .OrderByDescending(g => g.Support).First();
                // Un solo punto común que no es esquina de las dos puede ser un cruce del papel.
                if (best.Support < 1.5 && a.Shape == "caja" && b.Shape == "caja") continue;
                queue.Enqueue((a, b, best.Delta, best.Support), (-best.Support, 0, ia, pos[b], 0));
            }
            // Transición horizontal: la misma cota en los dos extremos; se toma la pareja de puntos más parecida.
            foreach (int si in skewOf[ia])
            {
                var ends = skewEnds[si];
                foreach (var x in ends.Where(e => e.Ra.Count > 0))
                    foreach (var y in ends.Where(e => e.Rb.Count > 0 && e.Pos != x.Pos))
                    {
                        var px = pieces[x.Pos]; var py = pieces[y.Pos];
                        if (px.Z is null == (py.Z is null)) continue;
                        if (px != a && py != a) continue;      // las de las demás piezas situadas ya están en la cola
                        var (anchored, ra, other, rb) = px.Z is not null ? (px, x.Ra, py, y.Rb) : (py, y.Rb, px, x.Ra);
                        if (anchored != a) continue;
                        double pair = 0, bestAbs = double.MaxValue;
                        foreach (var p in ra) foreach (var q in rb) if (Math.Abs(p.Z - q.Z) < bestAbs) { bestAbs = Math.Abs(p.Z - q.Z); pair = p.Z - q.Z; }
                        queue.Enqueue((anchored, other, pair, 0.75), (-0.75, 1, si, x.Pos, y.Pos));
                    }
            }
        }
        foreach (var p in pieces.Where(p => p.Z is not null)) AddLinksFrom(p);
        // Solo la unión más segura en cada paso: así una pieza se sitúa por la vecina que más la toca, no por una
        // coincidencia del papel con otra que se situó antes.
        while (queue.TryDequeue(out var link, out _))
        {
            if (link.B.Z is not null) continue;
            link.B.Z = link.A.Z + link.Delta;
            link.B.How = link.Support >= 1 ? "unida a otra pieza situada" : "por una transición (supuesta horizontal)";
            AddLinksFrom(link.B);
        }
    }

    // ---------------------------------------------------------------- ejes de conducto

    private sealed class DuctAxis
    {
        public string Layer = "";
        public int Axis;
        public P3 A, B;
        public double W, H;
        public string Source = "";
        public int PieceId;
        /// <summary>Puntos donde le llega una te (se parte ahí).</summary>
        public List<P3> Tees = new();
        public double HalfAcross(int axis) => axis == Axis ? 0 : (Axis == 2 ? (axis == 0 ? W : H) : axis == 2 ? H : W) / 2;

        public IEnumerable<(P3, P3)> Pieces()
        {
            var cuts = new List<P3> { A };
            cuts.AddRange(Tees.Where(t => t.DistanceTo(A) > 30 && t.DistanceTo(B) > 30).OrderBy(t => t.DistanceTo(A)));
            cuts.Add(B);
            for (int i = 0; i + 1 < cuts.Count; i++)
                if (cuts[i].DistanceTo(cuts[i + 1]) > 1) yield return (cuts[i], cuts[i + 1]);
        }
    }

    /// <summary>
    /// Une los ejes de las cajas de conducto: en línea (transición: se encuentran en medio del hueco, concéntricos), en
    /// esquina (codo: los dos ejes acaban en su cruce) o en T (el ramal acaba en el eje del principal, que se parte ahí).
    /// Se recorre desde el conducto mayor; cada conducto que se une se mueve lo justo (pocos mm) para que su eje corte el
    /// del que ya está colocado.
    /// </summary>
    private static void JoinDucts(List<DuctAxis> ducts, List<string> notes)
    {
        var placed = new HashSet<DuctAxis>();
        int shifted = 0; double maxShift = 0;
        foreach (var seed in ducts.OrderByDescending(d => d.W * d.H).ThenByDescending(d => d.A.DistanceTo(d.B)))
        {
            if (placed.Contains(seed)) continue;
            placed.Add(seed);
            var queue = new Queue<DuctAxis>(new[] { seed });
            while (queue.Count > 0)
            {
                var p = queue.Dequeue();
                foreach (var q in ducts.Where(q => !placed.Contains(q) && q.Layer == p.Layer).ToList())
                {
                    if (!Attach(q, p, out double shift) && !Attach(p, q, out shift)) continue;
                    placed.Add(q);
                    queue.Enqueue(q);
                    if (shift > 1) { shifted++; maxShift = Math.Max(maxShift, shift); }
                }
            }
        }
        if (shifted > 0)
            notes.Add($"{shifted} conducto(s) se han alineado con el que les llega (hasta {maxShift:0} mm) para que sus ejes se corten: " +
                      "las transiciones excéntricas y los cambios de alto se modelan concéntricos.");
    }

    /// <summary>
    /// ¿Acaba un extremo de <paramref name="q"/> contra <paramref name="p"/> (ya colocado)? Si es así, alinea
    /// <paramref name="q"/> con <paramref name="p"/> y fija la unión.
    /// </summary>
    private static bool Attach(DuctAxis q, DuctAxis p, out double shift)
    {
        shift = 0;
        foreach (bool atB in new[] { false, true })
        {
            var end = atB ? q.B : q.A;
            var other = atB ? q.A : q.B;
            var outward = (end - other).Normalized();
            if (q.Axis == p.Axis)
            {
                // En línea: el hueco hasta el extremo de p que mira al de q.
                int a = q.Axis;
                foreach (bool pAtB in new[] { false, true })
                {
                    var pe = pAtB ? p.B : p.A;
                    double gap = (Get(pe, a) - Get(end, a)) * Math.Sign(Get(outward, a));
                    var pOther = pAtB ? p.A : p.B;
                    bool facing = Math.Sign(Get(pe, a) - Get(pOther, a)) == -Math.Sign(Get(outward, a));
                    if (!facing || gap < -20 || gap > 1500) continue;
                    double off = Enumerable.Range(0, 3).Where(c => c != a).Max(c => Math.Abs(Get(pe, c) - Get(end, c)));
                    double allow = Enumerable.Range(0, 3).Where(c => c != a).Max(c => Math.Abs(p.HalfAcross(c) - q.HalfAcross(c))) + 25;
                    if (off > allow) continue;
                    shift = off;
                    Shift(q, Enumerable.Range(0, 3).Where(c => c != a).ToDictionary(c => c, c => Get(pe, c) - Get(end, c)));
                    end = atB ? q.B : q.A;
                    var meet = With(end, a, (Get(end, a) + Get(pe, a)) / 2);
                    if (atB) q.B = meet; else q.A = meet;
                    if (pAtB) p.B = meet; else p.A = meet;
                    return true;
                }
            }
            else
            {
                int a = q.Axis, b = p.Axis, c = 3 - a - b;
                // El cruce de los dos ejes: la coordenada «a» de p y la «b» de q; la tercera debe coincidir (± medio alto).
                double third = Math.Abs(Get(end, c) - Get(p.A, c));
                if (third > Math.Max(Math.Abs(p.HalfAcross(c) - q.HalfAcross(c)) + 25, 25)) continue;
                double reach = Get(p.A, a) - Get(end, a);
                double gap = reach * Math.Sign(Get(outward, a));
                double half = p.HalfAcross(a);
                if (gap < -(half + 50) || gap > half + 300) continue;
                double lo = Math.Min(Get(p.A, b), Get(p.B, b)), hi = Math.Max(Get(p.A, b), Get(p.B, b));
                double along = Get(end, b);
                double qHalf = q.HalfAcross(b);
                if (along < lo - qHalf - 50 || along > hi + qHalf + 50) continue;
                shift = third;
                Shift(q, new Dictionary<int, double> { [c] = Get(p.A, c) - Get(end, c) });
                end = atB ? q.B : q.A;
                var meet = With(end, a, Get(p.A, a));
                if (atB) q.B = meet; else q.A = meet;
                // Codo si el cruce está en un extremo de p (dentro de su mitad de ancho); te si está en medio.
                if (Math.Abs(along - Get(p.A, b)) <= qHalf + 50) p.A = With(p.A, b, along);
                else if (Math.Abs(along - Get(p.B, b)) <= qHalf + 50) p.B = With(p.B, b, along);
                else p.Tees.Add(meet);
                return true;
            }
        }
        return false;
    }

    private static void Shift(DuctAxis d, Dictionary<int, double> by)
    {
        foreach (var (axis, delta) in by)
        {
            d.A = With(d.A, axis, Get(d.A, axis) + delta);
            d.B = With(d.B, axis, Get(d.B, axis) + delta);
            for (int i = 0; i < d.Tees.Count; i++) d.Tees[i] = With(d.Tees[i], axis, Get(d.Tees[i], axis) + delta);
        }
    }

    private static string Clean(string s) => Regex.Replace(s ?? "", @"\s+", " ").Trim();
}
