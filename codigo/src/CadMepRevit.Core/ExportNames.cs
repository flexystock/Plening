using System.Text;

namespace CadMepRevit.Core;

/// <summary>
/// Nombres de archivo del botón Exportar (ver docs/ESPEC_EXPORTAR_2026-12-14.md): «{proyecto}_{número} - {nombre}» para
/// láminas, «{proyecto}_{vista}» para vistas y «{proyecto}_{conjunto}» para el PDF combinado. Sin caracteres que Windows no
/// admite, sin espacios dobles, sin punto ni espacio al final y con 150 caracteres como mucho.
/// </summary>
public static class ExportNames
{
    /// <summary>Longitud máxima del nombre (sin extensión), para no pasar del límite de rutas de Windows.</summary>
    public const int MaxLength = 150;

    private const string Invalid = "\\/:*?\"<>|";

    /// <summary>Nombre válido en Windows a partir de un texto cualquiera.</summary>
    public static string Clean(string text)
    {
        var sb = new StringBuilder();
        foreach (char c in text ?? "")
        {
            char d = c < 32 || Invalid.IndexOf(c) >= 0 ? '-' : c;
            if (d == ' ' && sb.Length > 0 && sb[sb.Length - 1] == ' ') continue;
            sb.Append(d);
        }
        string s = sb.ToString().Trim();
        if (s.Length > MaxLength) s = s.Substring(0, MaxLength);
        return s.TrimEnd(' ', '.');
    }

    private static string WithPrefix(string projectNumber, string rest)
    {
        string prefix = Clean(projectNumber);
        return Clean(prefix.Length > 0 ? prefix + "_" + rest : rest);
    }

    /// <summary>Lámina: «{proyecto}_{número} - {nombre}» (sin número, solo el nombre).</summary>
    public static string ForSheet(string projectNumber, string sheetNumber, string sheetName)
    {
        string number = (sheetNumber ?? "").Trim(), name = (sheetName ?? "").Trim();
        return WithPrefix(projectNumber, number.Length > 0 && name.Length > 0 ? $"{number} - {name}" : number + name);
    }

    /// <summary>Vista suelta: «{proyecto}_{nombre de la vista}».</summary>
    public static string ForView(string projectNumber, string viewName) => WithPrefix(projectNumber, (viewName ?? "").Trim());

    /// <summary>PDF combinado: «{proyecto}_{conjunto}» con un solo conjunto; si no, «{proyecto}_Láminas {fecha}».</summary>
    public static string ForCombined(string projectNumber, string? setName, DateTime date) =>
        WithPrefix(projectNumber, string.IsNullOrWhiteSpace(setName) ? $"Láminas {date:yyyy-MM-dd}" : setName!.Trim());

    /// <summary>Nombres sin repetir dentro de un mismo formato: el segundo igual lleva « (2)», el tercero « (3)»…</summary>
    public sealed class Unique
    {
        private readonly HashSet<string> _used = new(StringComparer.OrdinalIgnoreCase);

        public string Take(string name)
        {
            string candidate = name;
            for (int n = 2; !_used.Add(candidate); n++) candidate = $"{name} ({n})";
            return candidate;
        }
    }
}
