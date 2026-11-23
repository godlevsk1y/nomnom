using System.IO;
using System.Windows.Media.Imaging;

namespace Desktop.Views.Dishes;

internal static class DishPhotoPreview
{
    public static BitmapImage Load(Stream stream, int decodeWidth)
    {
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.DecodePixelWidth = decodeWidth;
        bitmap.StreamSource = stream;
        bitmap.EndInit();
        return bitmap;
    }
}
