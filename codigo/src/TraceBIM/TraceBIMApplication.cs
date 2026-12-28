using System.Reflection;
using Autodesk.Revit.UI;
using CadMepRevit;

namespace TraceBIM.Addin;

/// <summary>
/// Crea la pestaña única «TraceBIM» al arrancar Revit, con los paneles en el orden de trabajo:
/// <list type="number">
/// <item>Proyecto: Preparar proyecto (antes que todo lo demás).</item>
/// <item>Del CAD a Revit: CAD-REV (desde la planta) e ISO-REV (desde el isométrico).</item>
/// <item>Anotación: Etiquetado.</item>
/// <item>Documentación: Exportar.</item>
/// </list>
/// Etiquetado y Exportar se escribieron de nuevo desde cero el 14-12-2026 (los anteriores venían de otro proyecto y se
/// retiraron).
/// Todos los botones se desactivan solos donde no sirven (editor de familias, sin proyecto abierto).
/// </summary>
public sealed class TraceBIMApplication : IExternalApplication
{
    public const string TabName = "TraceBIM";

#if NETFRAMEWORK
    // Revit 2023 y 2024 (.NET Framework 4.8) no tienen redirecciones de ensamblados para los complementos: las bibliotecas
    // que acompañan al DLL (System.Text.Json, System.Memory…) se buscan aquí en la carpeta del complemento, sea cual sea
    // la versión que pida quien las usa.
    static TraceBIMApplication() => AppDomain.CurrentDomain.AssemblyResolve += ResolverDesdeCarpeta;

    private static Assembly? ResolverDesdeCarpeta(object? sender, ResolveEventArgs args)
    {
        try
        {
            string nombre = new AssemblyName(args.Name).Name ?? "";
            if (nombre.Length == 0 || nombre.EndsWith(".resources", StringComparison.OrdinalIgnoreCase)) return null;
            string carpeta = Path.GetDirectoryName(typeof(TraceBIMApplication).Assembly.Location) ?? "";
            string ruta = Path.Combine(carpeta, nombre + ".dll");
            if (!File.Exists(ruta)) return null;
            foreach (var cargado in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    if (!cargado.IsDynamic && string.Equals(cargado.Location, ruta, StringComparison.OrdinalIgnoreCase)) return cargado;
                }
                catch (NotSupportedException) { /* ensamblado sin ubicación en disco: no es el que se busca */ }
            }
            return Assembly.LoadFrom(ruta);
        }
        catch
        {
            return null;
        }
    }
#endif

    public Result OnStartup(UIControlledApplication application)
    {
        try
        {
            try { application.CreateRibbonTab(TabName); }
            catch (Autodesk.Revit.Exceptions.ArgumentException) { /* la pestaña ya existe */ }
            string asm = Assembly.GetExecutingAssembly().Location;
            // Nombres de la cinta en el idioma de Revit: español si Revit está en español; si no, inglés.
            RibbonLanguage.Set(application.ControlledApplication.Language);
            string L(string es, string en) => RibbonLanguage.T(es, en);

            // 0 · Proyecto: completar el proyecto con lo que le falte de la plantilla «Sistemas» (para todas las herramientas).
            var projectPanel = application.CreateRibbonPanel(TabName, L("Proyecto", "Project"));
            var prepare = (PushButton)projectPanel.AddItem(new PushButtonData("TraceBIM_PrepararProyecto", L("Preparar\nproyecto", "Prepare\nproject"), asm,
                typeof(Commands.Proyecto.PrepararProyectoCommand).FullName!)
            {
                AvailabilityClassName = Availability
            });
            prepare.ToolTip = L("Copia de la plantilla «Sistemas» de Revit lo que le falte al proyecto: tipos y sistemas de tubería, " +
                              "conducto, bandeja y tubo con sus uniones, accesorios, familias de red, etiquetas, cajetines, plantillas de vista " +
                              "y aislamientos. No sobrescribe nada de lo que ya tiene el proyecto; un solo Ctrl+Z lo deshace. " +
                              "Úselo antes de las demás herramientas en proyectos creados con otra plantilla.",
                              "Copies from Revit's Systems template whatever the project lacks: pipe, duct, cable tray and conduit types and systems " +
                              "with their fittings, accessories, network families, tags, title blocks, view templates and insulation. It never " +
                              "overwrites anything; one Ctrl+Z undoes it. Use it first in projects started from another template.");
            RibbonIcons.Apply(prepare);

            // 1 · Del CAD a Revit: las dos formas de modelar desde un CAD, juntas. CAD-REV desde la planta (DWG/DXF), un botón
            //     por instalación; ISO-REV desde el isométrico, por coordenadas o con un clic.
            var cadPanel = application.CreateRibbonPanel(TabName, L("Del CAD a Revit", "CAD to Revit"));
            var cad = Menu(cadPanel, "TraceBIM_CadRev", CadRevRibbon.Name,
                L("Del plano CAD (DWG/DXF) a Revit: un botón por instalación (tuberías, conductos, bandejas y luminarias). " +
                  "Las redes colgadas siguen el techo; al final, informe de lo modelado, lo no modelado y por qué.",
                  "From the CAD plan (DWG/DXF) to Revit: one button per service (pipes, ducts, cable trays and lighting). " +
                  "Suspended networks follow the ceiling; at the end, a report of what was modelled, what was not and why."));
            var cadRevCommands = new[] { typeof(Commands.CadRev.CadRevPipesCommand), typeof(Commands.CadRev.CadRevDuctsCommand),
                typeof(Commands.CadRev.CadRevTraysCommand), typeof(Commands.CadRev.CadRevLightingCommand) };
            foreach (var b in CadRevRibbon.Buttons(asm, cadRevCommands, Availability))
                RibbonIcons.Apply(cad.AddPushButton(b));
            var iso = Menu(cadPanel, "TraceBIM_IsoRev", CadRevRibbon.IsoRevName,
                L("Del isométrico CAD (DWG/DXF) a Revit: tuberías, conductos (también ventilación), climatización o electricidad en 3D con las medidas, pendientes, alturas y circuitos de sus textos. " +
                  "Con rejilla de coordenadas se coloca solo en su sitio; si no, con un clic en la bajante, montante o cuadro. Se repite en varios niveles.",
                  "From the CAD isometric (DWG/DXF) to Revit: pipes, ducts (also ventilation), HVAC or electrical in 3D with the sizes, slopes, heights and circuits of its texts. " +
                  "With a coordinate grid it places itself; otherwise one click on the stack, riser or panel. Repeats over several levels."));
            foreach (var b in CadRevRibbon.IsoRevButtons(asm, new[] { typeof(Commands.CadRev.IsoRevPipesCommand), typeof(Commands.CadRev.IsoRevDuctsCommand),
                                                                 typeof(Commands.CadRev.IsoRevClimateCommand), typeof(Commands.CadRev.IsoRevElectricCommand) },
                         Availability))
                RibbonIcons.Apply(iso.AddPushButton(b));
            RibbonIcons.Apply(iso.AddPushButton(CadRevRibbon.IsoRevMappingButton(asm, typeof(Commands.CadRev.IsoRevMappingCommand), Availability)));

            // 2 · Anotación: etiquetas sin solapes (escrito desde cero el 14-12-2026, docs/ESPEC_ETIQUETADO_2026-12-14.md).
            var notePanel = application.CreateRibbonPanel(TabName, L("Anotación", "Annotate"));
            var tag = (PushButton)notePanel.AddItem(new PushButtonData("TraceBIM_Tagging", L("Etiquetado", "Tagging"), asm,
                typeof(Commands.Etiquetado.EtiquetadoCommand).FullName!) { AvailabilityClassName = Availability });
            tag.ToolTip = L("Etiqueta en la vista activa tuberías, conductos, bandejas, tubos y familias de instalaciones (lo seleccionado o todo lo " +
                          "visible) con la etiqueta elegida para cada categoría. Ninguna etiqueta pisa otra, textos, cotas ni lo modelado; si no cabe " +
                          "junto a su elemento se aparta con directriz, y lo que no cabe se informa. Un solo Ctrl+Z lo deshace.",
                          "Tags pipes, ducts, cable trays, conduits and MEP families in the active view (the selection or everything visible) with the " +
                          "tag chosen per category. No tag overlaps another, text, dimensions or the model; if it does not fit next to its element it " +
                          "moves away with a leader, and what does not fit is reported. One Ctrl+Z undoes it.");
            RibbonIcons.Apply(tag);

            // 3 · Documentación: exportar láminas y vistas (escrito desde cero el 14-12-2026, docs/ESPEC_EXPORTAR_2026-12-14.md).
            var docPanel = application.CreateRibbonPanel(TabName, L("Documentación", "Documents"));
            var export = (PushButton)docPanel.AddItem(new PushButtonData("TraceBIM_Exportar", L("Exportar", "Export"), asm,
                typeof(Commands.Exportar.ExportarCommand).FullName!) { AvailabilityClassName = Availability });
            export.ToolTip = L("Exporta láminas, conjuntos de láminas y vistas a PDF (uno por lámina o combinado), DWG, DXF o DGN, " +
                             "con el número de proyecto delante del nombre, a una carpeta que se recuerda por proyecto. No cambia el modelo.",
                             "Exports sheets, sheet sets and views to PDF (one per sheet or combined), DWG, DXF or DGN, with the project number " +
                             "before the name, to a folder remembered per project. It does not change the model.");
            RibbonIcons.Apply(export);

            return Result.Succeeded;
        }
        catch (Exception ex)
        {
            Autodesk.Revit.UI.TaskDialog.Show(TabName, $"No se pudo crear la pestaña «{TabName}» en la cinta.\n\n" +
                "Cómo corregirlo: cierre Revit, vuelva a ejecutar Instalar_TraceBIM.exe y abra Revit de nuevo.\n\nDetalle: " + ex.Message);
            return Result.Failed;
        }
    }

    public Result OnShutdown(UIControlledApplication application) => Result.Succeeded;

    /// <summary>Los botones solo se activan con un proyecto abierto (no en el editor de familias).</summary>
    private static string Availability => typeof(Commands.CadRev.CadRevAvailability).FullName!;

    /// <summary>Desplegable con su icono (el de <paramref name="icon"/> si se da; si no, el de su id).</summary>
    private static PulldownButton Menu(RibbonPanel panel, string id, string label, string tip, string? icon = null)
    {
        var menu = (PulldownButton)panel.AddItem(new PulldownButtonData(id, label));
        menu.ToolTip = tip;
        RibbonIcons.Apply(menu, icon);
        return menu;
    }
}
