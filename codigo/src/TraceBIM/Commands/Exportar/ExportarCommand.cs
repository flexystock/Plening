using System.Text;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using CadMepRevit.Compat;
using CadMepRevit.Core;
using CadMepRevit.Ui;
using View = Autodesk.Revit.DB.View;

namespace TraceBIM.Addin.Commands.Exportar;

/// <summary>
/// Botón «Exportar» (panel Documentación): láminas, conjuntos de láminas y vistas a PDF (uno por lámina o combinado), DWG,
/// DXF y DGN, con nombres «{proyecto}_{número} - {nombre}», en una carpeta que se recuerda por proyecto. No cambia el modelo.
/// Escrito desde cero según docs/ESPEC_EXPORTAR_2026-12-14.md.
/// </summary>
[Transaction(TransactionMode.Manual)]
[Regeneration(RegenerationOption.Manual)]
public sealed class ExportarCommand : IExternalCommand
{
    /// <summary>Tipos de vista que se ofrecen como «vistas sueltas».</summary>
    private static readonly HashSet<ViewType> Imprimibles = new()
    {
        ViewType.FloorPlan, ViewType.CeilingPlan, ViewType.EngineeringPlan, ViewType.AreaPlan, ViewType.Elevation,
        ViewType.Section, ViewType.Detail, ViewType.ThreeD, ViewType.DraftingView, ViewType.Legend
    };

    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        var doc = commandData.Application.ActiveUIDocument?.Document;
        if (doc is null || doc.IsFamilyDocument)
        {
            Messages.Error("No hay ningún proyecto abierto.", "Abra un proyecto de Revit (.rvt) y vuelva a pulsar «Exportar».");
            return Result.Cancelled;
        }

        var items = Elementos(doc);
        if (items.Count == 0)
        {
            Messages.Error("El proyecto no tiene láminas ni vistas que se puedan exportar.", "Cree al menos una lámina o una vista de planta y vuelva a pulsar «Exportar».");
            return Result.Cancelled;
        }
        string clave = string.IsNullOrEmpty(doc.PathName) ? doc.Title : doc.PathName;
        var ajustes = ExportarAjustes.Leer(clave);
        if (ajustes.Carpeta.Length == 0)
            ajustes.Carpeta = string.IsNullOrEmpty(doc.PathName) ? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) : Path.GetDirectoryName(doc.PathName)!;

        var configuraciones = new Configuraciones(doc);
        using var form = new ExportarForm(items, configuraciones.OpcionesDwg, configuraciones.OpcionesDgn, ajustes);
        if (form.ShowDialog() != System.Windows.Forms.DialogResult.OK) return Result.Cancelled;

        var marcados = form.Marcados;
        var formatos = form.Formatos;
        string carpeta = form.Carpeta;
        ajustes.Carpeta = carpeta;
        ajustes.Formatos = formatos.Select(f => f.ToString()).ToList();
        ajustes.ConfiguracionDwg = form.ConfiguracionDwg;
        ajustes.ConfiguracionDgn = form.ConfiguracionDgn;
        ajustes.Guardar(clave);

        // Láminas y vistas a exportar, sin repetir y en orden: láminas por número, luego vistas por nombre.
        var ids = new List<long>();
        foreach (var i in items.Where(i => i.Tipo != "Conjunto"))
            if (marcados.Any(m => m.Ids.Contains(i.Ids[0]))) ids.Add(i.Ids[0]);
        if (ids.Count == 0)
        {
            Messages.Error("Los conjuntos marcados no tienen láminas ni vistas que se puedan exportar.", "Marque láminas o vistas, o revise los conjuntos en Revit.");
            return Result.Cancelled;
        }
        var conjuntos = marcados.Where(m => m.Tipo == "Conjunto").ToList();
        string proyecto = doc.ProjectInformation?.Number ?? "";
        var trabajos = Trabajos(doc, ids, formatos, proyecto, conjuntos.Count == 1 ? conjuntos[0].Nombre : null);

        var existentes = trabajos.Select(t => t.Ruta(carpeta)).Where(File.Exists).ToList();
        if (existentes.Count > 0 && !Messages.Confirm($"Ya hay {existentes.Count} archivo(s) con esos nombres en la carpeta.",
                "¿Sobrescribirlos? Si no, cancele y elija otra carpeta.", "Sobrescribir", string.Join("\n", existentes.Select(Path.GetFileName))))
            return Result.Cancelled;

        var hechos = new List<Trabajo>();
        var fallos = new List<(Trabajo T, string Motivo)>();
        foreach (var t in trabajos)
        {
            try
            {
                if (Exportar(doc, carpeta, t, configuraciones, form.ConfiguracionDwg, form.ConfiguracionDgn) && File.Exists(t.Ruta(carpeta))) hechos.Add(t);
                else fallos.Add((t, "Revit no creó el archivo."));
            }
            catch (Exception ex) { fallos.Add((t, ex.Message)); }
        }

        string informe = Informe(doc, carpeta, hechos, fallos);
        var resumen = new StringBuilder();
        foreach (var g in hechos.GroupBy(h => h.Formato)) resumen.AppendLine($"{Nombre(g.Key)}: {g.Count()} archivo(s)");
        if (fallos.Count > 0) resumen.AppendLine($"\nNo se pudieron exportar {fallos.Count}: vea el detalle.");
        resumen.AppendLine($"\nCarpeta: {carpeta}\nInforme: {informe}");
        string detalle = string.Join("\n", fallos.Select(f => $"{f.T.Archivo}: {f.Motivo}"));
        if (Messages.Confirm(hechos.Count > 0 ? $"Exportados {hechos.Count} archivo(s)." : "No se ha exportado ningún archivo.",
                resumen.ToString(), "Abrir la carpeta", detalle.Length > 0 ? detalle : null))
        {
            try { System.Diagnostics.Process.Start("explorer.exe", $"\"{carpeta}\""); }
            catch (Exception) { /* abrir la carpeta es solo una comodidad: la ruta está en el mensaje */ }
        }
        return hechos.Count > 0 ? Result.Succeeded : Result.Failed;
    }

    /// <summary>Láminas (por número), conjuntos (por nombre) y vistas sueltas (por nombre) del proyecto.</summary>
    private static List<ExportItem> Elementos(Document doc)
    {
        var laminas = new FilteredElementCollector(doc).OfClass(typeof(ViewSheet)).Cast<ViewSheet>()
            .Where(s => !s.IsPlaceholder && !s.IsTemplate && s.CanBePrinted)
            .OrderBy(s => s.SheetNumber, StringComparer.CurrentCultureIgnoreCase)
            .Select(s => new ExportItem("Lámina", $"{s.SheetNumber} - {s.Name}", new[] { s.Id.Value })).ToList();
        var vistas = new FilteredElementCollector(doc).OfClass(typeof(View)).Cast<View>()
            .Where(v => !v.IsTemplate && v.CanBePrinted && Imprimibles.Contains(v.ViewType))
            .OrderBy(v => v.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(v => new ExportItem("Vista", $"{v.Name}  ({Tipo(v.ViewType)})", new[] { v.Id.Value })).ToList();
        var validos = new HashSet<long>(laminas.Concat(vistas).Select(i => i.Ids[0]));
        var conjuntos = new FilteredElementCollector(doc).OfClass(typeof(ViewSheetSet)).Cast<ViewSheetSet>()
            .OrderBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(s => (s.Name, Ids: s.Views.Cast<View>().Select(v => v.Id.Value).Where(validos.Contains).ToList()))
            .Where(c => c.Ids.Count > 0)
            .Select(c => new ExportItem("Conjunto", $"{c.Name}  ({c.Ids.Count})", c.Ids, c.Name)).ToList();
        return laminas.Concat(conjuntos).Concat(vistas).ToList();
    }

    private static string Tipo(ViewType t) => t switch
    {
        ViewType.FloorPlan => "planta", ViewType.CeilingPlan => "techo", ViewType.EngineeringPlan => "estructura", ViewType.AreaPlan => "áreas",
        ViewType.Elevation => "alzado", ViewType.Section => "sección", ViewType.Detail => "detalle", ViewType.ThreeD => "3D",
        ViewType.DraftingView => "dibujo", ViewType.Legend => "leyenda", _ => t.ToString()
    };

    private static string Nombre(ExportFormat f) => f switch
    {
        ExportFormat.PdfPorLamina => "PDF (uno por lámina)", ExportFormat.PdfCombinado => "PDF combinado",
        ExportFormat.Dwg => "DWG", ExportFormat.Dxf => "DXF", _ => "DGN"
    };

    /// <summary>Un archivo que hay que crear: formato, láminas o vistas que lleva y nombre sin extensión.</summary>
    private sealed record Trabajo(ExportFormat Formato, IReadOnlyList<long> Ids, string Archivo)
    {
        public string Extension => Formato switch { ExportFormat.Dwg => ".dwg", ExportFormat.Dxf => ".dxf", ExportFormat.Dgn => ".dgn", _ => ".pdf" };
        public string Ruta(string carpeta) => Path.Combine(carpeta, Archivo + Extension);
    }

    private static List<Trabajo> Trabajos(Document doc, List<long> ids, HashSet<ExportFormat> formatos, string proyecto, string? conjunto)
    {
        string NombreDe(long id) => doc.GetElement(RevitIds.FromValue(id)) is ViewSheet s
            ? ExportNames.ForSheet(proyecto, s.SheetNumber, s.Name)
            : ExportNames.ForView(proyecto, (doc.GetElement(RevitIds.FromValue(id)) as View)?.Name ?? id.ToString());
        var lista = new List<Trabajo>();
        if (formatos.Contains(ExportFormat.PdfCombinado))
            lista.Add(new Trabajo(ExportFormat.PdfCombinado, ids, ExportNames.ForCombined(proyecto, conjunto, DateTime.Now)));
        foreach (var f in new[] { ExportFormat.PdfPorLamina, ExportFormat.Dwg, ExportFormat.Dxf, ExportFormat.Dgn }.Where(formatos.Contains))
        {
            var unicos = new ExportNames.Unique();
            if (f == ExportFormat.PdfPorLamina && formatos.Contains(ExportFormat.PdfCombinado)) unicos.Take(lista[0].Archivo);
            foreach (long id in ids) lista.Add(new Trabajo(f, new[] { id }, unicos.Take(NombreDe(id))));
        }
        return lista;
    }

    private static bool Exportar(Document doc, string carpeta, Trabajo t, Configuraciones c, string dwg, string dgn)
    {
        var ids = t.Ids.Select(RevitIds.FromValue).ToList();
        return t.Formato switch
        {
            ExportFormat.PdfPorLamina or ExportFormat.PdfCombinado => doc.Export(carpeta, ids, new PDFExportOptions { Combine = true, FileName = t.Archivo }),
            ExportFormat.Dwg => doc.Export(carpeta, t.Archivo, ids, c.Dwg(dwg)),
            ExportFormat.Dxf => doc.Export(carpeta, t.Archivo, ids, c.Dxf(dwg)),
            _ => doc.Export(carpeta, t.Archivo, ids, c.Dgn(dgn))
        };
    }

    /// <summary>
    /// Configuraciones de exportación que se ofrecen: la de Revit, las guardadas en el proyecto (Archivo › Exportar ›
    /// Opciones › Configuraciones de exportación) y, para DWG/DXF, las cuatro normas de capas que trae Revit.
    /// </summary>
    private sealed class Configuraciones
    {
        private const string Revit = "Predeterminada de Revit";
        private const string Proyecto = "Del proyecto: ";
        private static readonly (string Texto, string Codigo)[] Capas =
        {
            ("Capas según AIA (norma de EE. UU.)", "AIA"), ("Capas según ISO 13567 (norma europea)", "ISO13567"),
            ("Capas según BS 1192 (norma británica)", "BS1192"), ("Capas según CP83 (norma de Singapur)", "CP83")
        };
        private readonly Document _doc;
        private readonly Dictionary<string, ExportDWGSettings> _dwg = new();
        private readonly Dictionary<string, ExportDGNSettings> _dgn = new();

        public Configuraciones(Document doc)
        {
            _doc = doc;
            foreach (var s in new FilteredElementCollector(doc).OfClass(typeof(ExportDWGSettings)).Cast<ExportDWGSettings>()) _dwg[s.Name] = s;
            foreach (var s in new FilteredElementCollector(doc).OfClass(typeof(ExportDGNSettings)).Cast<ExportDGNSettings>()) _dgn[s.Name] = s;
            var nombres = new SortedSet<string>(_dwg.Keys, StringComparer.CurrentCultureIgnoreCase);
            try { foreach (var n in BaseExportOptions.GetPredefinedSetupNames(doc)) nombres.Add(n); }
            catch (Exception) { /* sin configuraciones guardadas: quedan la de Revit y las normas de capas */ }
            OpcionesDwg = new[] { Revit }.Concat(nombres.Select(n => Proyecto + n)).Concat(Capas.Select(c => c.Texto)).ToList();
            OpcionesDgn = new[] { Revit }.Concat(_dgn.Keys.OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).Select(n => Proyecto + n)).ToList();
        }

        public IReadOnlyList<string> OpcionesDwg { get; }
        public IReadOnlyList<string> OpcionesDgn { get; }

        private static string? Nombre(string opcion) => opcion.StartsWith(Proyecto, StringComparison.Ordinal) ? opcion.Substring(Proyecto.Length) : null;
        private static string? Norma(string opcion) => Capas.FirstOrDefault(c => c.Texto == opcion).Codigo;

        public DWGExportOptions Dwg(string opcion)
        {
            if (Nombre(opcion) is { } n) return _dwg.TryGetValue(n, out var s) ? s.GetDWGExportOptions() : DWGExportOptions.GetPredefinedOptions(_doc, n);
            var o = new DWGExportOptions();
            if (Norma(opcion) is { } capas) o.LayerMapping = capas;
            return o;
        }

        public DXFExportOptions Dxf(string opcion)
        {
            if (Nombre(opcion) is { } n) return DXFExportOptions.GetPredefinedOptions(_doc, n);
            var o = new DXFExportOptions();
            if (Norma(opcion) is { } capas) o.LayerMapping = capas;
            return o;
        }

        public DGNExportOptions Dgn(string opcion) =>
            Nombre(opcion) is { } n && _dgn.TryGetValue(n, out var s) ? s.GetDGNExportOptions() : new DGNExportOptions();
    }

    private static string Informe(Document doc, string carpeta, List<Trabajo> hechos, List<(Trabajo T, string Motivo)> fallos)
    {
        var sb = new StringBuilder();
        sb.AppendLine("EXPORTAR");
        sb.AppendLine($"Fecha: {DateTime.Now:yyyy-MM-dd HH:mm}");
        sb.AppendLine($"Proyecto: {doc.Title}");
        sb.AppendLine($"Carpeta: {carpeta}");
        sb.AppendLine();
        sb.AppendLine($"EXPORTADOS ({hechos.Count})");
        foreach (var h in hechos) sb.AppendLine($"  {h.Archivo}{h.Extension}  [{h.Ids.Count} lámina(s)/vista(s)]");
        sb.AppendLine();
        sb.AppendLine($"NO EXPORTADOS ({fallos.Count})");
        foreach (var (t, motivo) in fallos) sb.AppendLine($"  {t.Archivo}{t.Extension}: {motivo}");
        string ruta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CadMepRevit", "ultimo_informe_exportar.txt");
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);
            File.WriteAllText(ruta, sb.ToString(), new UTF8Encoding(true));
            return ruta;
        }
        catch (Exception) { return "(no se pudo guardar)"; }
    }
}
