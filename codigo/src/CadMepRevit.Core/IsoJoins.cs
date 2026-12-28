namespace CadMepRevit.Core;

/// <summary>
/// Un bote sifónico (o registro) del isométrico de saneamiento: el punto donde llegan varios desagües y sale uno, con su
/// tapa subiendo al suelo. Se modela como una pieza (familia o cilindro genérico) y los tubos acaban en su pared.
/// </summary>
/// <param name="Point">Centro, a la cota de los tubos (mm locales).</param>
/// <param name="BottomZ">Fondo del bote (mm sobre el suelo del nivel; negativo bajo el suelo).</param>
/// <param name="TopZ">Tapa (normalmente el suelo, 0).</param>
public sealed record IsoTrap(string Name, P3 Point, double DiameterMm, double BottomZ, double TopZ, bool DiameterAssumed);

public sealed partial class IsoView
{
    /// <summary>Botes sifónicos (nudos de saneamiento con su tapa al suelo): pieza o cilindro genérico, tubos hasta su pared.</summary>
    public List<IsoTrap> Traps { get; } = new();
}

/// <summary>
/// Arreglos de las uniones de saneamiento del isométrico para que Revit pueda crearlas todas (Revit no une más de tres tubos
/// en un punto ni hace una te con el ramal a 45° con las familias habituales):
/// <list type="bullet">
/// <item><see cref="Traps"/>: el bote sifónico (desagües + salida + tapa al suelo en un mismo punto) pasa a ser una pieza;</item>
/// <item><see cref="LowerExtraArrivals"/>: si dos colectores llegan a la bajante en el mismo punto, el de menor Ø baja con
/// toda su red para entrar con su propia te un poco más abajo;</item>
/// <item><see cref="SquareObliqueBranches"/>: sin familia de injerto en Y, el ramal que llega a 45° gira a 90° justo antes del
/// colector (un codo y una te normal).</item>
/// </list>
/// Todo lo que cambia queda en las notas del isométrico (SUPUESTO donde la medida no sale del plano).
/// </summary>
public static class IsoJoins
{
    /// <summary>Distancia para considerar que dos extremos son el mismo nudo (mm).</summary>
    public const double NodeToleranceMm = 2;
    /// <summary>Ø del bote sifónico cuando el plano no lo da (el de los botes de PVC habituales).</summary>
    public const double DefaultTrapDiameterMm = 110;
    /// <summary>Fondo del bote bajo la cota de los tubos que llegan (mm).</summary>
    public const double TrapBelowPipesMm = 60;

    /// <summary>Bote sifónico y llegadas dobles a la bajante. Solo redes por gravedad.</summary>
    public static void Apply(IsoView view, bool trapLabel)
    {
        if (!view.Gravity) return;
        Traps(view, trapLabel);
        LowerExtraArrivals(view);
    }

    // ------------------------------------------------------------------------------------------------ bote sifónico

    /// <summary>
    /// Un nudo con cuatro o más tubos donde uno sube vertical hasta un extremo libre sin aparato (la tapa del bote, hasta
    /// el suelo) es un bote sifónico (si el isométrico lo rotula, o si la tapa llega al suelo): se quita la tapa, se pone la
    /// pieza y los demás tubos acaban en su pared.
    /// </summary>
    public static void Traps(IsoView view, bool trapLabel)
    {
        for (int guard = 0; guard < 50; guard++)
        {
            bool changed = false;
            foreach (var point in Nodes(view.Pipes))
            {
                var at = view.Pipes.Where(p => Touches(p, point)).ToList();
                if (at.Count < 4) continue;
                var lids = at.Where(p => p.IsVertical && Far(p, point).Z > point.Z + 100 && IsFree(view.Pipes, p, Far(p, point)) &&
                                         !view.Fixtures.Any(f => f.Point.DistanceTo(Far(p, point)) <= 30)).ToList();
                if (lids.Count != 1) continue;
                var lid = lids[0];
                double top = Far(lid, point).Z;
                if (!trapLabel && Math.Abs(top) > 50) continue;
                var others = at.Where(p => p != lid).ToList();
                if (others.Any(p => p.IsVertical)) continue;
                double d = DefaultTrapDiameterMm, r = d / 2;
                // Cada tubo acaba en la pared del bote, siguiendo su propio eje (conserva su pendiente).
                var trimmed = new List<(IsoPipe Old, IsoPipe New)>();
                foreach (var p in others)
                {
                    var far = Far(p, point);
                    double xy = Math.Sqrt(Sq(far.X - point.X) + Sq(far.Y - point.Y));
                    if (xy < r + 50) { trimmed.Clear(); break; }
                    var end = point + (far - point) * (r / xy);
                    trimmed.Add((p, Near(p, point) ? p with { Start = end } : p with { End = end }));
                }
                if (trimmed.Count != others.Count) continue;
                view.Pipes.Remove(lid);
                foreach (var (old, @new) in trimmed) view.Pipes[view.Pipes.IndexOf(old)] = @new;
                double bottom = point.Z - TrapBelowPipesMm;
                view.Traps.Add(new IsoTrap("BOTE SIFÓNICO", point, d, bottom, top, true));
                view.Notes.Add($"Bote sifónico en ({point.X:0}, {point.Y:0}) mm: pieza de Ø{d:0} mm (SUPUESTO, la habitual) desde {bottom:0} mm " +
                               $"hasta la tapa a {top:0} mm; los {others.Count} tubos que llegan acaban en su pared (Revit no une cuatro tubos en un punto).");
                changed = true;
                break;
            }
            if (!changed) break;
        }
        if (view.Traps.Count > 0)
            view.Notes.RemoveAll(n => n.StartsWith("«BOTE", StringComparison.OrdinalIgnoreCase));
    }

    // ------------------------------------------------------------------------------------------------ llegadas a la bajante

    /// <summary>
    /// Dos o más colectores que llegan a la bajante en el mismo punto (con la bajante, que sigue arriba y abajo, serían cuatro
    /// tubos en un nudo): entra a su cota el de mayor Ø; cada uno de los demás baja con toda su red (tramos horizontales y
    /// el pie de sus bajadas; los aparatos no se mueven) <see cref="ArrivalStepMm"/> más por cada uno, para entrar con su te.
    /// </summary>
    public static void LowerExtraArrivals(IsoView view)
    {
        for (int si = 0; si < view.Stacks.Count; si++)
        {
            var stack = view.Stacks[si];
            var p = stack.Point;
            bool AtStack(P3 q, double dz = 20) => Math.Abs(q.X - p.X) <= 5 && Math.Abs(q.Y - p.Y) <= 5 && Math.Abs(q.Z - p.Z) <= dz;
            var arrivals = view.Pipes.Where(x => !x.IsVertical && (AtStack(x.Start) || AtStack(x.End))).ToList();
            if (arrivals.Count < 2) continue;
            double stackD = stack.DiameterMm ?? view.Pipes.Select(x => x.DiameterMm ?? 0).DefaultIfEmpty(IsometricReader.DefaultDiameterMm).Max();
            double step = ArrivalStepMm(stackD);
            var otherStacks = view.Stacks.Where((s, i) => i != si).Select(s => s.Point).ToList();
            var nets = arrivals.Select(a => (Arrival: a, Net: Subnet(view.Pipes, a, q => AtStack(q, step * arrivals.Count + 50) ||
                otherStacks.Any(o => Math.Abs(q.X - o.X) <= 5 && Math.Abs(q.Y - o.Y) <= 5)))).ToList();
            // Si dos llegadas son la misma red (un anillo), no se puede bajar una sola: se deja como está.
            if (nets.Any(a => nets.Any(b => a.Arrival != b.Arrival && a.Net.Overlaps(b.Net))))
            {
                view.Notes.Add($"{stack.Name}: llegan {arrivals.Count} colectores al mismo punto y están unidos entre sí antes de la bajante; " +
                               "se dejan como en el dibujo (Revit no los une todos ahí): revíselo.");
                continue;
            }
            var ordered = nets.OrderByDescending(n => n.Arrival.DiameterMm ?? 0).ThenByDescending(n => n.Net.Sum(x => x.Length)).ToList();
            double lowest = p.Z;
            for (int i = 1; i < ordered.Count; i++)
            {
                double drop = step * i;
                var net = ordered[i].Net;
                var moved = new Dictionary<IsoPipe, IsoPipe>();
                foreach (var x in net)
                {
                    bool keepStart = x.IsVertical && x.Start.Z > x.End.Z && IsFreeIn(net, x, x.Start);
                    bool keepEnd = x.IsVertical && x.End.Z > x.Start.Z && IsFreeIn(net, x, x.End);
                    moved[x] = x with
                    {
                        Start = keepStart ? x.Start : x.Start with { Z = x.Start.Z - drop },
                        End = keepEnd ? x.End : x.End with { Z = x.End.Z - drop }
                    };
                }
                foreach (var (old, @new) in moved) view.Pipes[view.Pipes.IndexOf(old)] = @new;
                // Botes de esa red: bajan igual (la tapa sigue en el suelo).
                for (int t = 0; t < view.Traps.Count; t++)
                {
                    var trap = view.Traps[t];
                    if (!net.Any(x => Math.Min(Xy(x.Start, trap.Point), Xy(x.End, trap.Point)) <= trap.DiameterMm / 2 + 5 &&
                                      Math.Abs(Math.Min(Math.Abs(x.Start.Z - trap.Point.Z), Math.Abs(x.End.Z - trap.Point.Z))) <= 30)) continue;
                    view.Traps[t] = trap with { Point = trap.Point with { Z = trap.Point.Z - drop }, BottomZ = trap.BottomZ - drop };
                }
                lowest = Math.Min(lowest, p.Z - drop);
                view.Notes.Add($"{stack.Name}: llegan {ordered.Count} colectores al mismo punto. El de Ø{ordered[0].Arrival.DiameterMm:0} entra a su cota; " +
                               $"el de Ø{ordered[i].Arrival.DiameterMm:0} baja {drop:0} mm con toda su red ({net.Count} tramos; las bajadas a los aparatos " +
                               "se alargan, los aparatos no se mueven) y entra en la bajante con su propia te (SUPUESTO: Revit no une cuatro tubos en un punto).");
            }
            view.Stacks[si] = stack with { Point = p with { Z = lowest } };
            for (int k = 0; k < view.Parts.Count; k++)
                if (view.Parts[k].AnchorName == stack.Name && view.Parts[k].Anchor.DistanceTo(p) < 1)
                    view.Parts[k] = view.Parts[k] with { Anchor = p with { Z = lowest } };
        }
    }

    /// <summary>Separación vertical entre dos llegadas a la bajante: sitio para dos tes (dos veces su Ø, al menos 150 mm).</summary>
    public static double ArrivalStepMm(double stackDiameterMm) => Math.Max(150, Math.Ceiling(2 * stackDiameterMm / 10) * 10);

    /// <summary>Red que sale de <paramref name="start"/> sin pasar por los puntos <paramref name="stop"/> (la bajante).</summary>
    private static HashSet<IsoPipe> Subnet(List<IsoPipe> pipes, IsoPipe start, Func<P3, bool> stop)
    {
        var net = new HashSet<IsoPipe> { start };
        var queue = new Queue<P3>(new[] { start.Start, start.End }.Where(q => !stop(q)));
        while (queue.Count > 0)
        {
            var q = queue.Dequeue();
            foreach (var x in pipes.Where(x => !net.Contains(x) && Touches(x, q)))
            {
                net.Add(x);
                var far = Far(x, q);
                if (!stop(far)) queue.Enqueue(far);
            }
        }
        return net;
    }

    // ------------------------------------------------------------------------------------------------ tramos cortos

    /// <summary>
    /// Largo (mm) que ocupa una pieza de unión desde su centro hasta su boca, aproximado: un codo de 60° o más, un
    /// diámetro; uno menor, 0,6 diámetros; una te o cruz, 0,8 diámetros (codos y tes de PVC, cobre o multicapa).
    /// </summary>
    public static double TakeoffMm(double diameterMm, double turnDeg, int pipesAtNode) =>
        pipesAtNode >= 3 ? 0.8 * diameterMm : turnDeg >= 60 ? diameterMm : 0.6 * diameterMm;

    /// <summary>
    /// Tramo horizontal entre dos uniones más corto de lo que ocupan sus dos piezas (Revit lo recorta y no puede crear la
    /// segunda): se alarga lo justo (más 20 mm) desplazando en bloque todo lo que cuelga del lado libre (hasta los aparatos),
    /// sin cambiar ningún ángulo, diámetro ni pendiente. Lado libre: el que no vuelve a unirse con el resto, no contiene
    /// la bajante ni una válvula (<paramref name="fixedPoints"/>) y es el más corto. Hasta 100 mm; más, se deja y se avisa.
    /// </summary>
    public static (List<IsoPipe> Pipes, List<string> Notes) LengthenShortLinks(IReadOnlyList<IsoPipe> input, IReadOnlyList<P3>? fixedPoints = null)
    {
        const double Tol = 2, Margin = 20, MaxShift = 100;
        var pipes = input.ToList();
        var notes = new List<string>();
        for (int guard = 0; guard < 50; guard++)
        {
            // Nudos: extremos a menos de 2 mm.
            var nodes = new List<P3>();
            int Node(P3 p)
            {
                for (int i = 0; i < nodes.Count; i++) if (nodes[i].DistanceTo(p) < Tol) return i;
                nodes.Add(p); return nodes.Count - 1;
            }
            var ends = pipes.Select(p => (A: Node(p.Start), B: Node(p.End))).ToList();
            var at = new List<int>[nodes.Count];
            for (int i = 0; i < nodes.Count; i++) at[i] = new List<int>();
            for (int i = 0; i < pipes.Count; i++) { at[ends[i].A].Add(i); at[ends[i].B].Add(i); }
            P3 Dir(int pipe, int node)
            {
                var p = pipes[pipe]; var (from, to) = ends[pipe].A == node ? (p.Start, p.End) : (p.End, p.Start);
                double l = from.DistanceTo(to);
                return new P3((to.X - from.X) / l, (to.Y - from.Y) / l, (to.Z - from.Z) / l);
            }
            double Turn(int node, int pipe)
            {
                // Giro en el nudo entre este tramo y el otro (codo); en tes, 90.
                if (at[node].Count != 2) return 90;
                int other = at[node][0] == pipe ? at[node][1] : at[node][0];
                var u = Dir(pipe, node); var w = Dir(other, node);
                double dot = Math.Clamp(u.X * w.X + u.Y * w.Y + u.Z * w.Z, -1, 1);
                return 180 - Math.Acos(dot) * 180 / Math.PI;
            }
            bool changed = false;
            for (int i = 0; i < pipes.Count && !changed; i++)
            {
                var p = pipes[i];
                int a = ends[i].A, b = ends[i].B;
                if (at[a].Count < 2 || at[b].Count < 2 || p.IsStack || Math.Abs(p.End.Z - p.Start.Z) > 0.1 * p.Length) continue;
                double turnA = Turn(a, i), turnB = Turn(b, i);
                if ((at[a].Count == 2 && turnA < 5) || (at[b].Count == 2 && turnB < 5)) continue;
                double d = p.DiameterMm ?? 50;
                double need = TakeoffMm(d, turnA, at[a].Count) + TakeoffMm(d, turnB, at[b].Count) + Margin;
                if (p.Length >= need) continue;
                double shift = need - p.Length;
                // Lado que se mueve: lo que cuelga de b sin pasar por este tramo (o de a), si no vuelve al otro lado.
                List<int>? Side(int start, int stop)
                {
                    var seen = new HashSet<int> { start }; var stack = new Stack<int>(new[] { start }); var moved = new HashSet<int>();
                    while (stack.Count > 0)
                    {
                        int n = stack.Pop();
                        foreach (int e in at[n])
                        {
                            if (e == i || !moved.Add(e)) continue;
                            if (pipes[e].IsStack) return null;
                            int m = ends[e].A == n ? ends[e].B : ends[e].A;
                            if (m == stop) return null;
                            if (seen.Add(m)) stack.Push(m);
                        }
                    }
                    if (fixedPoints is not null && moved.Any(e => fixedPoints.Any(f => OnPipe(pipes[e], f)))) return null;
                    return moved.ToList();
                }
                var sideB = Side(b, a); var sideA = Side(a, b);
                double Len(List<int>? s) => s is null ? double.MaxValue : s.Sum(e => pipes[e].Length);
                bool moveB = Len(sideB) <= Len(sideA);
                var side = moveB ? sideB : sideA;
                if (side is null || shift > MaxShift)
                {
                    notes.Add($"Tramo Ø{d:0} de {p.Length:0} mm entre dos uniones en ({p.Start.X:0}, {p.Start.Y:0}) mm: sus piezas necesitan unos {need:0} mm " +
                              "y no se puede alargar sin mover la bajante, una válvula o una parte unida por los dos lados: puede faltar una unión; revísela.");
                    continue;
                }
                var dir = moveB ? Dir(i, a) : Dir(i, b);
                var delta = new P3(dir.X * shift, dir.Y * shift, dir.Z * shift);
                P3 Move(P3 q) => new(q.X + delta.X, q.Y + delta.Y, q.Z + delta.Z);
                var moveNodes = new HashSet<int>(side.SelectMany(e => new[] { ends[e].A, ends[e].B }));
                for (int e = 0; e < pipes.Count; e++)
                {
                    bool sa = moveNodes.Contains(ends[e].A), sb = moveNodes.Contains(ends[e].B);
                    if (!sa && !sb) continue;
                    pipes[e] = pipes[e] with { Start = sa ? Move(pipes[e].Start) : pipes[e].Start, End = sb ? Move(pipes[e].End) : pipes[e].End };
                }
                notes.Add($"Tramo Ø{d:0} de {p.Length:0} mm entre dos uniones en ({p.Start.X:0}, {p.Start.Y:0}) mm: sus dos piezas necesitan unos {need:0} mm; " +
                          $"se alarga {shift:0} mm desplazando {side.Count} tramo(s) que cuelgan de él (mismos ángulos y pendientes). Revise su posición.");
                changed = true;
            }
            if (!changed) break;
        }
        return (pipes, notes);
    }

    /// <summary>
    /// Bajada vertical con un extremo libre (hasta una boca o toma) más corta que el codo que la une a su tramo: Revit no
    /// puede poner el codo, da la vuelta a la bajada y la borra. Se quita la bajada: el tramo acaba encima de la boca, que
    /// se coloca igualmente a su altura. Devuelve los tramos y una nota por cada bajada quitada.
    /// </summary>
    public static (List<IsoPipe> Pipes, List<string> Notes) TrimShortDrops(IReadOnlyList<IsoPipe> input)
    {
        const double Tol = 2;
        var pipes = input.ToList();
        var notes = new List<string>();
        int Count(P3 q, int except) => pipes.Where((p, i) => i != except && (p.Start.DistanceTo(q) < Tol || p.End.DistanceTo(q) < Tol)).Count();
        for (int i = pipes.Count - 1; i >= 0; i--)
        {
            var p = pipes[i];
            if (!p.IsVertical || p.IsStack) continue;
            double need = TakeoffMm(p.DiameterMm ?? 100, 90, 2) + 50;   // el codo y algo de tramo para la boca
            if (p.Length >= need) continue;
            int atStart = Count(p.Start, i), atEnd = Count(p.End, i);
            // Un extremo libre (la boca) y el otro unido a un solo tramo (el codo).
            if (!((atStart == 0 && atEnd == 1) || (atStart == 1 && atEnd == 0))) continue;
            pipes.RemoveAt(i);
            var top = atStart == 1 ? p.Start : p.End;
            notes.Add($"Bajada Ø{p.DiameterMm ?? 0:0} de {p.Length:0} mm en ({top.X:0}, {top.Y:0}) mm: más corta que su codo (unos {need:0} mm), Revit no " +
                      "podría unirla; el tramo acaba encima de la boca, que va a su altura.");
        }
        return (pipes, notes);
    }

    private static bool OnPipe(IsoPipe p, P3 q)
    {
        double vx = p.End.X - p.Start.X, vy = p.End.Y - p.Start.Y, vz = p.End.Z - p.Start.Z, l2 = vx * vx + vy * vy + vz * vz;
        if (l2 < 1e-9) return p.Start.DistanceTo(q) < 50;
        double t = Math.Clamp(((q.X - p.Start.X) * vx + (q.Y - p.Start.Y) * vy + (q.Z - p.Start.Z) * vz) / l2, 0, 1);
        return new P3(p.Start.X + t * vx, p.Start.Y + t * vy, p.Start.Z + t * vz).DistanceTo(q) < 50;
    }

    // ------------------------------------------------------------------------------------------------ ramales a 45°

    /// <summary>
    /// Ramales que llegan en ángulo (no a 90°) a un colector horizontal, para cuando no hay familia de injerto en Y: el ramal
    /// gira a 90° justo antes del colector (un codo en el ramal y la te un poco más arriba del colector, a
    /// <see cref="StubMm"/> de él). El colector no se mueve (solo cambia el punto donde se parte); el ramal conserva su
    /// recorrido hasta el codo. Devuelve los tramos nuevos y una nota por cada cambio.
    /// </summary>
    public static (List<IsoPipe> Pipes, List<string> Notes) SquareObliqueBranches(IReadOnlyList<IsoPipe> input, bool gravity)
    {
        var pipes = input.ToList();
        var notes = new List<string>();
        var done = new HashSet<(long, long, long)>();
        for (int guard = 0; guard < 200; guard++)
        {
            bool changed = false;
            foreach (var n in Nodes(pipes))
            {
                var key = Key(n);
                if (done.Contains(key)) continue;
                var at = pipes.Where(p => Touches(p, n)).ToList();
                if (at.Count != 3 || at.Any(p => p.IsVertical || Math.Abs(p.End.Z - p.Start.Z) > 0.3 * p.Length)) continue;
                P3 Out(IsoPipe p) { var f = Far(p, n); return new P3(f.X - n.X, f.Y - n.Y, 0).Normalized(); }
                // El colector: los dos tramos en línea.
                (IsoPipe A, IsoPipe B)? main = null;
                for (int i = 0; i < 3 && main is null; i++)
                for (int j = i + 1; j < 3; j++)
                    if (Out(at[i]).Dot(Out(at[j])) < -Math.Cos(5 * Math.PI / 180)) { main = (at[i], at[j]); break; }
                if (main is not { } m) continue;
                var branch = at.First(p => p != m.A && p != m.B);
                var b = Out(branch);
                double cos = b.Dot(Out(m.A));
                if (Math.Abs(cos) <= Math.Cos(80 * Math.PI / 180)) { done.Add(key); continue; }   // ya llega a 90°
                var up = cos > 0 ? m.A : m.B;      // el lado del colector hacia el que se inclina el ramal
                var down = up == m.A ? m.B : m.A;
                var u = Out(up);
                double sin = Math.Sqrt(Math.Max(1e-9, 1 - cos * cos)), cot = Math.Abs(cos) / sin;
                double db = branch.DiameterMm ?? IsometricReader.DefaultDiameterMm, dm = up.DiameterMm ?? db;
                double stub = StubMm(db, dm);
                double alongBranch = stub / sin, alongMain = stub * cot;
                double branchXy = Xy(Far(branch, n), n), upXy = Xy(Far(up, n), n);
                done.Add(key);
                // Ramal corto (lo que quedaría en diagonal no da para dos codos): sale a 90° desde su otro extremo (el pie de
                // la bajada del aparato), sin tramo en diagonal.
                bool direct = branchXy - alongBranch < Math.Max(100, 2 * db);
                if (direct)
                {
                    stub = branchXy * sin;
                    alongMain = branchXy * Math.Abs(cos);
                }
                if (stub < Math.Max(100, 2 * db) || upXy < alongMain + Math.Max(60, dm) || (!direct && branchXy < alongBranch + Math.Max(60, db)))
                {
                    notes.Add($"Ramal Ø{db:0} que llega a {Angle(cos):0}° al colector en ({n.X:0}, {n.Y:0}) mm: no cabe el giro a 90° " +
                              "(tramos demasiado cortos); queda sin unir: póngale un injerto en Y a mano.");
                    continue;
                }
                var k = direct ? Far(branch, n) : PointAlong(branch, n, alongBranch);
                var t = PointAlong(up, n, alongMain);
                if (gravity && k.Z < t.Z + 0.005 * stub)
                {
                    var farB = Far(branch, n);
                    var lifted = k with { Z = t.Z + 0.01 * stub };
                    if (direct || farB.Z <= lifted.Z)
                    {
                        notes.Add($"Ramal en ({n.X:0}, {n.Y:0}) mm: el giro a 90° dejaría el ramal sin pendiente hacia el colector; queda sin unir: " +
                                  "póngale un injerto en Y a mano.");
                        continue;
                    }
                    k = lifted;
                }
                if (direct) pipes.Remove(branch);
                else pipes[pipes.IndexOf(branch)] = Near(branch, n) ? branch with { Start = k } : branch with { End = k };
                pipes[pipes.IndexOf(up)] = Near(up, n) ? up with { Start = t } : up with { End = t };
                pipes[pipes.IndexOf(down)] = Near(down, n) ? down with { Start = t } : down with { End = t };
                pipes.Add(new IsoPipe(branch.Layer, k, t, branch.DiameterMm, "giro a 90° antes del colector", branch.SlopeRatio, false, branch.Part, branch.HeightMm));
                done.Add(Key(t));
                notes.Add($"Ramal Ø{db:0} que llega a {Angle(cos):0}° al colector Ø{dm:0} en ({n.X:0}, {n.Y:0}) mm: sin familia de injerto en Y en el proyecto, " +
                          (direct ? $"sale a 90° desde el pie de su bajada ({stub:0} mm, sin el tramo en diagonal, que era demasiado corto para dos codos)"
                                  : $"gira a 90° {stub:0} mm antes del colector (un codo y una te)") +
                          $"; la te queda {alongMain:0} mm aguas arriba en el colector." +
                          (Math.Abs((up.DiameterMm ?? 0) - (down.DiameterMm ?? 0)) > 0.5 ? " La reducción del colector se desplaza lo mismo." : ""));
                changed = true;
                break;
            }
            if (!changed) break;
        }
        return (pipes, notes);
    }

    /// <summary>Largo del tramo que entra a 90° en el colector: sitio para el codo y la te (dos veces el Ø mayor, al menos 150 mm).</summary>
    public static double StubMm(double branchMm, double mainMm) => Math.Max(150, Math.Ceiling(2 * Math.Max(branchMm, mainMm) / 10) * 10);

    private static double Angle(double cos) { double a = Math.Acos(Math.Min(1, Math.Abs(cos))) * 180 / Math.PI; return a; }

    // ------------------------------------------------------------------------------------------------ ayudas

    private static P3 PointAlong(IsoPipe p, P3 from, double xyDistance)
    {
        var far = Far(p, from);
        double xy = Xy(far, from);
        return from + (far - from) * (xyDistance / xy);
    }

    private static IEnumerable<P3> Nodes(List<IsoPipe> pipes)
    {
        var nodes = new List<P3>();
        foreach (var q in pipes.SelectMany(p => new[] { p.Start, p.End }))
            if (!nodes.Any(n => n.DistanceTo(q) <= NodeToleranceMm)) nodes.Add(q);
        return nodes;
    }

    private static (long, long, long) Key(P3 p) => ((long)Math.Round(p.X), (long)Math.Round(p.Y), (long)Math.Round(p.Z));
    private static bool Touches(IsoPipe p, P3 q) => p.Start.DistanceTo(q) <= NodeToleranceMm || p.End.DistanceTo(q) <= NodeToleranceMm;
    private static bool Near(IsoPipe p, P3 q) => p.Start.DistanceTo(q) <= p.End.DistanceTo(q);
    private static P3 Far(IsoPipe p, P3 q) => Near(p, q) ? p.End : p.Start;
    private static bool IsFree(List<IsoPipe> pipes, IsoPipe self, P3 q) => !pipes.Any(x => x != self && Touches(x, q));
    private static bool IsFreeIn(HashSet<IsoPipe> pipes, IsoPipe self, P3 q) => !pipes.Any(x => x != self && Touches(x, q));
    private static double Xy(P3 a, P3 b) => Math.Sqrt(Sq(a.X - b.X) + Sq(a.Y - b.Y));
    private static double Sq(double v) => v * v;
}
