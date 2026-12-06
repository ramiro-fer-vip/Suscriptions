using System;

namespace Suscripciones.App.Services;

/// <summary>
/// Cálculo de la región de imagen visible en un viewport cuadrado con zoom y desplazamiento.
/// Zoom 1 = la imagen cubre el viewport (cover). Menor = alejar; mayor = acercar (0.5–2.5).
/// </summary>
public static class ImageCropMath
{
    public const double MinZoom = 0.5;
    public const double MaxZoom = 2.5;

    /// <summary>Escala mínima para que el lado corto de la imagen llene el viewport.</summary>
    public static double MinCoverScale(double imageWidth, double imageHeight, double viewport) =>
        Math.Max(viewport / Math.Max(1, imageWidth), viewport / Math.Max(1, imageHeight));

    /// <summary>Escala efectiva: <paramref name="zoom"/> multiplica la escala cover.</summary>
    public static double Scale(double imageWidth, double imageHeight, double viewport, double zoom) =>
        MinCoverScale(imageWidth, imageHeight, viewport) * Math.Clamp(zoom, MinZoom, MaxZoom);

    /// <summary>
    /// Origen (esquina superior izquierda) de la imagen en coordenadas del viewport.
    /// </summary>
    public static (double Left, double Top) ImageOrigin(
        double imageWidth, double imageHeight, double viewport, double scale, double panX, double panY)
    {
        var left = viewport / 2 + panX - imageWidth * scale / 2;
        var top = viewport / 2 + panY - imageHeight * scale / 2;
        return (left, top);
    }

    /// <summary>
    /// Rango válido del origen (Left o Top) para un eje: permite mover la imagen
    /// arriba/abajo/izquierda/derecha hasta el límite del contenido.
    /// </summary>
    public static (double Min, double Max) OriginRange(double displaySize, double viewport)
    {
        if (displaySize <= viewport)
        {
            // La imagen cabe: se puede colocar en cualquier punto del marco.
            var max = viewport - displaySize;
            return (0, Math.Max(0, max));
        }
        // La imagen desborda: el marco siempre queda cubierto; el sobrante se elige con pan.
        return (viewport - displaySize, 0);
    }

    /// <summary>
    /// Limita el pan para elegir la región visible en X e Y de forma independiente.
    /// </summary>
    public static (double PanX, double PanY) ClampPan(
        double imageWidth, double imageHeight, double viewport, double scale, double panX, double panY)
    {
        var dispW = imageWidth * scale;
        var dispH = imageHeight * scale;
        var (left, top) = ImageOrigin(imageWidth, imageHeight, viewport, scale, panX, panY);

        var (minL, maxL) = OriginRange(dispW, viewport);
        var (minT, maxT) = OriginRange(dispH, viewport);
        var clampedLeft = Math.Clamp(left, minL, maxL);
        var clampedTop = Math.Clamp(top, minT, maxT);

        var panXc = clampedLeft - viewport / 2 + dispW / 2;
        var panYc = clampedTop - viewport / 2 + dispH / 2;
        return (panXc, panYc);
    }

    /// <summary>
    /// Desplaza el pan en píxeles del viewport (positivo = imagen hacia la derecha/abajo).
    /// </summary>
    public static (double PanX, double PanY) NudgePan(
        double imageWidth, double imageHeight, double viewport, double scale,
        double panX, double panY, double deltaX, double deltaY)
    {
        return ClampPan(imageWidth, imageHeight, viewport, scale, panX + deltaX, panY + deltaY);
    }

    /// <summary>Indica cuánto se puede seguir moviendo la imagen en cada dirección (px del viewport).</summary>
    public static (double Left, double Right, double Up, double Down) PanRoom(
        double imageWidth, double imageHeight, double viewport, double scale, double panX, double panY)
    {
        var dispW = imageWidth * scale;
        var dispH = imageHeight * scale;
        var (left, top) = ImageOrigin(imageWidth, imageHeight, viewport, scale, panX, panY);
        var (minL, maxL) = OriginRange(dispW, viewport);
        var (minT, maxT) = OriginRange(dispH, viewport);
        // Mover imagen a la izquierda ⇒ left baja; a la derecha ⇒ left sube.
        return (left - minL, maxL - left, top - minT, maxT - top);
    }

    /// <summary>
    /// Rectángulo entero en píxeles de la imagen cubierto por el viewport
    /// (intersección imagen ∩ marco).
    /// </summary>
    public static (int X, int Y, int Width, int Height) SourceRect(
        int imageWidth, int imageHeight, double viewport, double scale, double panX, double panY)
    {
        var (left, top) = ImageOrigin(imageWidth, imageHeight, viewport, scale, panX, panY);
        var x0 = (0 - left) / scale;
        var y0 = (0 - top) / scale;
        var x1 = (viewport - left) / scale;
        var y1 = (viewport - top) / scale;

        var x = (int)Math.Floor(Math.Max(0, x0));
        var y = (int)Math.Floor(Math.Max(0, y0));
        var xEnd = (int)Math.Ceiling(Math.Min(imageWidth, x1));
        var yEnd = (int)Math.Ceiling(Math.Min(imageHeight, y1));

        var w = Math.Max(1, xEnd - x);
        var h = Math.Max(1, yEnd - y);
        if (x + w > imageWidth) w = imageWidth - x;
        if (y + h > imageHeight) h = imageHeight - y;
        w = Math.Max(1, w);
        h = Math.Max(1, h);
        return (x, y, w, h);
    }

    /// <summary>
    /// Zoom relativo tal que el lado del recorte crece en <paramref name="padding"/> píxeles por lado
    /// respecto a un recorte de <paramref name="baseSide"/>.
    /// </summary>
    public static double ZoomForPadding(double baseSide, double padding) =>
        baseSide / Math.Max(1, baseSide + 2 * padding);
}
