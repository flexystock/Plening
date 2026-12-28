using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using CadMepRevit.Revit;
using CadMepRevit.Ui;
using WF = System.Windows.Forms;

namespace CadMepRevit.Commands;

/// <summary>
/// Elección del CAD para los botones que leen un plano (ISO-REV, Mapeado): si el proyecto tiene CAD vinculados o importados,
/// se ofrecen primero (con su nivel o vista y si se ven en la vista activa) y «Otro archivo…»; si no hay ninguno, o se pide
/// otro, o el elegido no está en disco, el cuadro de abrir archivo.
/// </summary>
internal static class CadChoice
{
    /// <summary>Ruta del plano elegido, o null si se cancela. <paramref name="askFile"/> abre el cuadro de archivo.</summary>
    public static string? Pick(Document doc, UIDocument uidoc, string title, Func<string?> askFile)
    {
        List<CadPlacement.ProjectCad> cads;
        try { cads = CadPlacement.ProjectCads(doc, uidoc.ActiveView, uidoc.Selection.GetElementIds()); }
        catch { cads = new List<CadPlacement.ProjectCad>(); }
        if (cads.Count > 0)
        {
            using var form = new CadPickerForm(title, cads);
            if (form.ShowDialog(new RevitWindow(uidoc.Application.MainWindowHandle)) != WF.DialogResult.OK) return null;
            if (form.Selected is { FileExists: true } chosen) return chosen.Path;
        }
        return askFile();
    }

    /// <summary>
    /// Nivel: el de la vista activa, diciéndolo y ofreciendo otro. null si se cancela.
    /// </summary>
    public static Level? PickLevel(Document doc, Level current, string title)
    {
        var levels = new FilteredElementCollector(doc).OfClass(typeof(Level)).Cast<Level>().OrderBy(l => l.ProjectElevation).ToList();
        if (levels.Count <= 1) return current;
        var td = new TaskDialog(title)
        {
            MainIcon = TaskDialogIcon.TaskDialogIconInformation,
            MainInstruction = $"Nivel «{current.Name}» (el de la vista activa).",
            MainContent = "Las alturas salen de los isométricos (cotas y rótulos «h=»). ¿Lo modela en este nivel o elige otro?",
            CommonButtons = TaskDialogCommonButtons.Cancel
        };
        td.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, $"Seguir en «{current.Name}»");
        td.AddCommandLink(TaskDialogCommandLinkId.CommandLink2, "Elegir otro nivel");
        td.DefaultButton = TaskDialogResult.CommandLink1;
        var answer = td.Show();
        if (answer == TaskDialogResult.CommandLink1) return current;
        if (answer != TaskDialogResult.CommandLink2) return null;
        using var choice = new ChoiceForm(title, "Nivel donde se modela:", levels.Select(l => l.Name).ToList());
        if (choice.ShowDialog() != WF.DialogResult.OK || choice.SelectedIndex < 0) return null;
        return levels[choice.SelectedIndex];
    }
}
