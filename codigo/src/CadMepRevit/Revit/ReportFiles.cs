using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using CadMepRevit.Core;
using CadMepRevit.Revit;

namespace CadMepRevit.Revit;

/// <summary>Archivos del informe de CAD-REV (antes en el asistente ImportCadCommand, retirado el 10-12-2026).</summary>
internal static class ReportFiles
{
    /// <summary>
    /// Guarda el informe en un archivo de texto para poder revisarlo o enviarlo: siempre en
    /// ultimo_informe.txt y, además, una copia con fecha en la carpeta "informes" (así una prueba no borra
    /// el informe de la anterior). Se guarda también cuando la construcción falla. Devuelve la ruta o "".
    /// </summary>
    internal static string SaveReport(Document doc, BuildPlan plan, BuildReport? report, string? failure, string? header = null)
    {
        try
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CadMepRevit");
            Directory.CreateDirectory(dir);
            string file = Path.Combine(dir, "ultimo_informe.txt");
            var now = DateTime.Now;
            var sb = new System.Text.StringBuilder();
            if (header != null)
            {
                // Informe de «Modelar desde CAD» (resumen para el técnico) seguido del detalle técnico de siempre.
                sb.AppendLine(header);
                sb.AppendLine();
                sb.AppendLine("==================== DETALLE TÉCNICO ====================");
            }
            sb.AppendLine("CAD-REV · " + now.ToString("yyyy-MM-dd HH:mm:ss") + " · " + doc.Title);
            try
            {
                var app = doc.Application;
                var asm = System.Reflection.Assembly.GetExecutingAssembly();
                sb.AppendLine($"Revit: {app.VersionName} (compilación {app.VersionBuild}), idioma {app.Language}");
                sb.AppendLine($"Complemento: versión {asm.GetName().Version}, compilado el {File.GetLastWriteTime(asm.Location):yyyy-MM-dd HH:mm}, en {asm.Location}");
            }
            catch { /* datos informativos */ }
            sb.AppendLine($"Plano: {plan.SourcePath}");
            sb.AppendLine($"Unidades {plan.UnitsLabel}, tolerancia de unión {plan.ToleranceMm:0.#} mm, longitud mínima {plan.MinLengthMm:0.#} mm" +
                          (plan.TranslationMm.Length > 0 ? $", dibujo desplazado X={plan.TranslationMm.X / 1000:0.###} m Y={plan.TranslationMm.Y / 1000:0.###} m" : ""));
            sb.AppendLine($"Nivel {plan.LevelName}, altura {plan.HeightAboveLevelMm:0} mm, uniones {(plan.CreateFittings ? "sí" : "no")}, conexión automática {(plan.AutoConnect ? "sí" : "no")}");
            if (failure != null) { sb.AppendLine(); sb.AppendLine(failure); }

            sb.AppendLine();
            sb.AppendLine("CAPAS");
            foreach (var lp in plan.Layers.Values)
            {
                var type = lp.TypeId is null ? null : doc.GetElement(lp.TypeId);
                sb.AppendLine($"Capa {lp.Layer}: {lp.Kind}, tipo {type?.Name ?? "(automático)"}, sistema {(lp.SystemTypeId is null ? "-" : doc.GetElement(lp.SystemTypeId)?.Name)}, " +
                              $"tamaño {lp.SizeMm} x {lp.HeightMm}, doble línea {lp.DoubleLine}, {plan.Network.Segments.Count(s => string.Equals(s.Layer, lp.Layer, StringComparison.OrdinalIgnoreCase))} tramos previstos");
                if (type is MEPCurveType mt && !(plan.Scope == ModelScope.Bandejas && lp.Kind == MepKind.TuboElectrico))
                    sb.AppendLine($"   Tipo '{mt.Name}': {RevitCatalog.DescribeRouting(doc, mt)}");
            }
            if (plan.BlockPlans.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("BLOQUES");
                foreach (var bp in plan.BlockPlans)
                    sb.AppendLine($"Bloque {BlockNames.Clean(bp.BlockName)} (capa {bp.Layer}): {bp.Action}" +
                                  (bp.Action == BlockAction.Familia ? $" '{doc.GetElement(bp.SymbolId)?.Name}'" : "") +
                                  $", altura {bp.ElevationMm:0} mm, alto de marcador {bp.HeightMm:0} mm, {plan.Blocks.Count(b => BuildPlan.Same(bp, b.Block))} veces");
            }
            sb.AppendLine();
            sb.AppendLine("UNIONES PREVISTAS");
            foreach (var j in plan.Network.Junctions.Where(j => plan.AllowsFitting(plan.Layers[j.Layer].Kind, j.Kind) ||
                j.Kind == JunctionKind.NoAdmitida && ModelScopes.AllowsAnyFitting(plan.Scope, plan.Layers[j.Layer].Kind)))
                sb.AppendLine($"Unión prevista: {j.Kind} en {j.Point} ({j.Layer}) {j.Note}");
            foreach (var w in plan.Warnings) sb.AppendLine("Aviso: " + w);
            if (report != null)
            {
                sb.AppendLine();
                sb.AppendLine("RESULTADO");
                sb.AppendLine(report.Summary());
                foreach (var p in report.Problems) sb.AppendLine("- " + p);
                sb.AppendLine();
                sb.AppendLine("DIAGNÓSTICO (lo que Revit ha creado realmente)");
                foreach (var d in report.Diagnostics) sb.AppendLine("· " + d);
            }
            var encoding = new System.Text.UTF8Encoding(true);
            File.WriteAllText(file, sb.ToString(), encoding);
            try
            {
                string history = Path.Combine(dir, "informes");
                Directory.CreateDirectory(history);
                File.WriteAllText(Path.Combine(history, "informe_" + now.ToString("yyyyMMdd_HHmmss") + ".txt"), sb.ToString(), encoding);
            }
            catch { /* la copia con fecha es una ayuda */ }
            return file;
        }
        catch { return ""; }
    }
}
