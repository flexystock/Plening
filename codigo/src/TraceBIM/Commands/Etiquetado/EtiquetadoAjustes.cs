using System.Text.Json;
using Autodesk.Revit.DB;

namespace TraceBIM.Addin.Commands.Etiquetado;

/// <summary>Una categoría que se puede etiquetar, la categoría de sus etiquetas y si es un tramo (tubería, conducto…).</summary>
internal sealed record CategoriaEtiqueta(string Nombre, BuiltInCategory Elemento, BuiltInCategory Etiqueta, bool Tramo);

internal static class Categorias
{
    public static readonly CategoriaEtiqueta[] Todas =
    {
        new("Tuberías", BuiltInCategory.OST_PipeCurves, BuiltInCategory.OST_PipeTags, true),
        new("Conductos", BuiltInCategory.OST_DuctCurves, BuiltInCategory.OST_DuctTags, true),
        new("Bandejas", BuiltInCategory.OST_CableTray, BuiltInCategory.OST_CableTrayTags, true),
        new("Tubos eléctricos", BuiltInCategory.OST_Conduit, BuiltInCategory.OST_ConduitTags, true),
        new("Accesorios de tubería", BuiltInCategory.OST_PipeAccessory, BuiltInCategory.OST_PipeAccessoryTags, false),
        new("Accesorios de conducto", BuiltInCategory.OST_DuctAccessory, BuiltInCategory.OST_DuctAccessoryTags, false),
        new("Terminales de aire", BuiltInCategory.OST_DuctTerminal, BuiltInCategory.OST_DuctTerminalTags, false),
        new("Aparatos sanitarios", BuiltInCategory.OST_PlumbingFixtures, BuiltInCategory.OST_PlumbingFixtureTags, false),
        new("Rociadores", BuiltInCategory.OST_Sprinklers, BuiltInCategory.OST_SprinklerTags, false),
        new("Luminarias", BuiltInCategory.OST_LightingFixtures, BuiltInCategory.OST_LightingFixtureTags, false),
        new("Dispositivos de iluminación", BuiltInCategory.OST_LightingDevices, BuiltInCategory.OST_LightingDeviceTags, false),
        new("Aparatos eléctricos", BuiltInCategory.OST_ElectricalFixtures, BuiltInCategory.OST_ElectricalFixtureTags, false),
        new("Equipos eléctricos", BuiltInCategory.OST_ElectricalEquipment, BuiltInCategory.OST_ElectricalEquipmentTags, false),
        new("Equipos mecánicos", BuiltInCategory.OST_MechanicalEquipment, BuiltInCategory.OST_MechanicalEquipmentTags, false),
        new("Comunicaciones", BuiltInCategory.OST_CommunicationDevices, BuiltInCategory.OST_CommunicationDeviceTags, false),
        new("Incendios", BuiltInCategory.OST_FireAlarmDevices, BuiltInCategory.OST_FireAlarmDeviceTags, false),
    };
}

/// <summary>
/// Lo que Etiquetado recuerda entre usos, por proyecto: categorías marcadas, etiqueta de cada una, longitud mínima y
/// distancia máxima. En %APPDATA%\CadMepRevit\etiquetado.json; si no se puede leer o escribir, valores por defecto.
/// </summary>
internal sealed class EtiquetadoAjustes
{
    public List<string> Marcadas { get; set; } = new() { "Tuberías", "Conductos", "Bandejas", "Tubos eléctricos" };
    public Dictionary<string, string> Etiquetas { get; set; } = new();
    /// <summary>Tramos más cortos (largo real, cm) no se etiquetan.</summary>
    public double LongitudMinimaCm { get; set; } = 15;
    /// <summary>Separación máxima de la etiqueta a su elemento, en mm del plano impreso.</summary>
    public double DistanciaMaximaMm { get; set; } = 20;

    private static string Archivo => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CadMepRevit", "etiquetado.json");

    public static EtiquetadoAjustes Leer(string proyecto)
    {
        try
        {
            if (File.Exists(Archivo))
            {
                var todos = JsonSerializer.Deserialize<Dictionary<string, EtiquetadoAjustes>>(File.ReadAllText(Archivo));
                if (todos != null && todos.TryGetValue(proyecto, out var a) && a != null) return a;
            }
        }
        catch (Exception) { /* archivo dañado o de otra versión: se empieza con los valores por defecto */ }
        return new EtiquetadoAjustes();
    }

    public void Guardar(string proyecto)
    {
        try
        {
            var todos = File.Exists(Archivo)
                ? JsonSerializer.Deserialize<Dictionary<string, EtiquetadoAjustes>>(File.ReadAllText(Archivo)) ?? new()
                : new Dictionary<string, EtiquetadoAjustes>();
            todos[proyecto] = this;
            Directory.CreateDirectory(Path.GetDirectoryName(Archivo)!);
            File.WriteAllText(Archivo, JsonSerializer.Serialize(todos, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception) { /* solo es una comodidad: si no se puede guardar, la próxima vez se vuelve a elegir */ }
    }
}
