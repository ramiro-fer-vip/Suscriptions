using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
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
        var scaled = new TransformedBitmap(cropped, new ScaleTransform(
            (double)outputSize / side, (double)outputSize / side));
        scaled.Freeze();
        return scaled;
    }

    /// <summary>
    /// Compone el viewport (imagen posicionada/escalada + fondo transparente) y lo reescala
    /// a <paramref name="outputSize"/>. Así el zoom &lt; 100 % reduce el tamaño aparente del sujeto.
    /// </summary>
    public static BitmapSource RenderViewport(
        BitmapSource source,
        double imageLeft,
        double imageTop,
        double displayWidth,
        double displayHeight,
        double viewport,
        int outputSize = 256)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, viewport, viewport));
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, viewport, viewport)));
            dc.DrawImage(source, new Rect(imageLeft, imageTop, displayWidth, displayHeight));
            dc.Pop();
        }

        var dpi = 96.0;
        var pixel = Math.Max(1, (int)Math.Round(viewport));
        var rtb = new RenderTargetBitmap(pixel, pixel, dpi, dpi, PixelFormats.Pbgra32);
        rtb.Render(visual);
        rtb.Freeze();

        if (pixel == outputSize) return rtb;

        var scaled = new TransformedBitmap(rtb, new ScaleTransform(
            (double)outputSize / pixel, (double)outputSize / pixel));
        scaled.Freeze();
        return scaled;
    }
}
