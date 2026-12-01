using System;
using System.IO;
using System.Windows.Media.Imaging;

namespace Suscripciones.App.Services;

public static class ImageLoader
{
    /// <summary>Carga una imagen sin bloquear el archivo y con tamaño reducido (se muestra en una cajita).</summary>
    public static BitmapSource? Load(string? path, int decodeWidth = 160)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            bmp.DecodePixelWidth = decodeWidth;
            bmp.UriSource = new Uri(path);
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch (Exception ex) when (ex is NotSupportedException or IOException or InvalidOperationException or UriFormatException)
        {
            return null;
        }
    }
}
