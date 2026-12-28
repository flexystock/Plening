using Autodesk.Revit.UI;
using System.Windows.Media.Imaging;

namespace TraceBIM.Addin;

internal static class RibbonIcons
{
    /// <summary>Iconos de 16 y 32 px del botón: «Icons/&lt;id&gt;-16.png» y «-32.png» (o los de <paramref name="icon"/>).</summary>
    internal static void Apply(RibbonButton button, string? icon = null)
    {
        button.Image = Create(icon ?? button.Name, 16);
        button.LargeImage = Create(icon ?? button.Name, 32);
    }

    internal static BitmapSource Create(string id, int size)
    {
        using var stream = typeof(RibbonIcons).Assembly.GetManifestResourceStream(
            $"TraceBIM.Icons.{id}-{size}.png")
            ?? throw new InvalidOperationException($"Falta el icono {id} ({size} px).");
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.StreamSource = stream;
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }
}
