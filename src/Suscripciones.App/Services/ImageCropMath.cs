using System;

namespace Suscripciones.App.Services;

/// <summary>
/// Cálculo de la región de imagen visible en un viewport cuadrado con zoom y desplazamiento.
/// Zoom 1 = la imagen cubre el viewport (cover); mayor zoom = más acercamiento (menos contexto).
/// Bajar el zoom “añade” píxeles alrededor de la región (p. ej. 120→160 con +20 por lado).
/// </summary>
public static class ImageCropMath
{
    /// <summary>Escala mínima para que el lado corto de la imagen llene el viewport.</summary>
    public static double MinCoverScale(double imageWidth, double imageHeight, double viewport) =>
        Math.Max(viewport / Math.Max(1, imageWidth), viewport / Math.Max(1, imageHeight));

    /// <summary>Escala efectiva: <paramref name="zoom"/> ≥ 1 multiplica la escala cover.</summary>
    public static double Scale(double imageWidth, double imageHeight, double viewport, double zoom) =>
        MinCoverScale(imageWidth, imageHeight, viewport) * Math.Clamp(zoom, 1, 20);

    /// <summary>
    /// Origen (esquina superior izquierda) de la imagen en coordenadas del viewport
    /// a partir del desplazamiento del centro de la imagen respecto al centro del viewport.
    /// </summary>
    public static (double Left, double Top) ImageOrigin(
        double imageWidth, double imageHeight, double viewport, double scale, double panX, double panY)
    {
        var left = viewport / 2 + panX - imageWidth * scale / 2;
        var top = viewport / 2 + panY - imageHeight * scale / 2;
        return (left, top);
    }

    /// <summary>
    /// Limita el pan para que el viewport no muestre fuera de la imagen.
    /// </summary>
    public static (double PanX, double PanY) ClampPan(
        double imageWidth, double imageHeight, double viewport, double scale, double panX, double panY)
    {
        var (left, top) = ImageOrigin(imageWidth, imageHeight, viewport, scale, panX, panY);
        // Queremos: left <= 0 y left + imageW*scale >= viewport  (y lo mismo en Y)
        var minLeft = viewport - imageWidth * scale; // <= 0 cuando scale es cover o mayor
        var minTop = viewport - imageHeight * scale;

        var clampedLeft = Math.Clamp(left, Math.Min(minLeft, 0), 0);
        var clampedTop = Math.Clamp(top, Math.Min(minTop, 0), 0);

        // Convertir origen clamped de nuevo a pan
        var panXc = clampedLeft - viewport / 2 + imageWidth * scale / 2;
        var panYc = clampedTop - viewport / 2 + imageHeight * scale / 2;
        return (panXc, panYc);
    }

    /// <summary>
    /// Rectángulo entero en píxeles de la imagen cubierto por el viewport.
    /// </summary>
    public static (int X, int Y, int Width, int Height) SourceRect(
        int imageWidth, int imageHeight, double viewport, double scale, double panX, double panY)
    {
        var (left, top) = ImageOrigin(imageWidth, imageHeight, viewport, scale, panX, panY);
        var x0 = (0 - left) / scale;
        var y0 = (0 - top) / scale;
        var size = viewport / scale;

        var x = (int)Math.Floor(x0);
        var y = (int)Math.Floor(y0);
        var w = (int)Math.Ceiling(size);
        var h = (int)Math.Ceiling(size);

        if (x < 0) { w += x; x = 0; }
        if (y < 0) { h += y; y = 0; }
        if (x + w > imageWidth) w = imageWidth - x;
        if (y + h > imageHeight) h = imageHeight - y;

        w = Math.Max(1, w);
        h = Math.Max(1, h);
        // Preferir cuadrado para el recorte final
        var side = Math.Min(w, h);
        if (x + side > imageWidth) x = Math.Max(0, imageWidth - side);
        if (y + side > imageHeight) y = Math.Max(0, imageHeight - side);
        return (x, y, side, side);
    }

    /// <summary>
    /// Zoom relativo tal que el lado del recorte crece en <paramref name="padding"/> píxeles por lado
    /// respecto a un recorte de <paramref name="baseSide"/> (p. ej. 120 + 20*2 = 160).
    /// </summary>
    public static double ZoomForPadding(double baseSide, double padding) =>
        baseSide / Math.Max(1, baseSide + 2 * padding);
}
