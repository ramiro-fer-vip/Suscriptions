using System.IO;
using System.Windows.Media.Imaging;

namespace Suscripciones.App.Services;

public static class ImagePng
{
    public static void Save(BitmapSource source, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var frame = BitmapFrame.Create(source);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(frame);
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    /// <summary>Carga la imagen a resolución completa (sin DecodePixelWidth) y congela el resultado.</summary>
    public static BitmapSource? LoadFull(string path)
    {
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            bmp.UriSource = new System.Uri(path);
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Recorta y reescala a un PNG cuadrado de <paramref name="outputSize"/> px.</summary>
    public static BitmapSource CropToSquare(BitmapSource source, int x, int y, int side, int outputSize = 256)
    {
        side = System.Math.Clamp(side, 1, System.Math.Min(source.PixelWidth - x, source.PixelHeight - y));
        x = System.Math.Clamp(x, 0, source.PixelWidth - side);
        y = System.Math.Clamp(y, 0, source.PixelHeight - side);

        var cropped = new CroppedBitmap(source, new System.Windows.Int32Rect(x, y, side, side));
        var scaled = new TransformedBitmap(cropped, new System.Windows.Media.ScaleTransform(
            (double)outputSize / side, (double)outputSize / side));
        scaled.Freeze();
        return scaled;
    }
}
