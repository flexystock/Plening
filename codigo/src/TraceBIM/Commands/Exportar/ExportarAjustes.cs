using System.Text.Json;

namespace TraceBIM.Addin.Commands.Exportar;

/// <summary>
/// Lo que Exportar recuerda entre usos, por proyecto: la carpeta de destino, los formatos marcados y la configuración DWG.
/// Se guarda en %APPDATA%\CadMepRevit\exportar.json; si no se puede leer o escribir, se usan los valores por defecto.
/// </summary>
internal sealed class ExportarAjustes
{
    public string Carpeta { get; set; } = "";
    public List<string> Formatos { get; set; } = new() { nameof(ExportFormat.PdfPorLamina) };
    public string ConfiguracionDwg { get; set; } = "";
    public string ConfiguracionDgn { get; set; } = "";

    private static string Archivo => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CadMepRevit", "exportar.json");

    public static ExportarAjustes Leer(string proyecto)
    {
        try
        {
            if (File.Exists(Archivo))
            {
                var todos = JsonSerializer.Deserialize<Dictionary<string, ExportarAjustes>>(File.ReadAllText(Archivo));
                if (todos != null && todos.TryGetValue(proyecto, out var a) && a != null) return a;
            }
        }
        catch (Exception) { /* archivo dañado o de otra versión: se empieza con los valores por defecto */ }
        return new ExportarAjustes();
    }

    public void Guardar(string proyecto)
    {
        try
        {
            var todos = File.Exists(Archivo)
                ? JsonSerializer.Deserialize<Dictionary<string, ExportarAjustes>>(File.ReadAllText(Archivo)) ?? new()
                : new Dictionary<string, ExportarAjustes>();
            todos[proyecto] = this;
            Directory.CreateDirectory(Path.GetDirectoryName(Archivo)!);
            File.WriteAllText(Archivo, JsonSerializer.Serialize(todos, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception) { /* solo es una comodidad: si no se puede guardar, la próxima vez se vuelve a elegir */ }
    }
}

/// <summary>Formatos de Exportar.</summary>
internal enum ExportFormat { PdfPorLamina, PdfCombinado, Dwg, Dxf, Dgn }
