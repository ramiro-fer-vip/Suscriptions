using Suscripciones.App.Services;

namespace Suscripciones.Tests;

public class ImageCropMathTests
{
    [Fact]
    public void MinCoverScale_FillsTheShorterSide()
    {
        // Imagen 200×100 en viewport 100 → scale 1 (altura llena); ancho sobresale.
        Assert.Equal(1, ImageCropMath.MinCoverScale(200, 100, 100));
        // Imagen 100×200 → scale 1 por el ancho.
        Assert.Equal(1, ImageCropMath.MinCoverScale(100, 200, 100));
        // Imagen 50×50 en viewport 100 → scale 2.
        Assert.Equal(2, ImageCropMath.MinCoverScale(50, 50, 100));
    }

    [Fact]
    public void ZoomOut_ExpandsSourceRegion_LikeAddingPadding()
    {
        const double viewport = 360;
        const int image = 400;
        // Zoom alto → región pequeña; bajar zoom amplía la región (más bordes).
        var scaleIn = ImageCropMath.Scale(image, image, viewport, zoom: 3);
        var scaleOut = ImageCropMath.Scale(image, image, viewport, zoom: 3 * ImageCropMath.ZoomForPadding(120, 20));
        var (_, _, sideIn, _) = ImageCropMath.SourceRect(image, image, viewport, scaleIn, 0, 0);
        var (_, _, sideOut, _) = ImageCropMath.SourceRect(image, image, viewport, scaleOut, 0, 0);
        Assert.True(sideOut > sideIn);
        // ~120 → ~160 (proporción 160/120)
        Assert.InRange((double)sideOut / sideIn, 1.25, 1.45);
    }

    [Fact]
    public void SourceRect_IsSquare_AndInsideImage()
    {
        var (x, y, w, h) = ImageCropMath.SourceRect(800, 600, 360, scale: 1.2, panX: 10, panY: -5);
        Assert.Equal(w, h);
        Assert.True(x >= 0 && y >= 0);
        Assert.True(x + w <= 800);
        Assert.True(y + h <= 600);
    }

    [Fact]
    public void ClampPan_KeepsViewportInsideImage()
    {
        const double viewport = 100;
        const double scale = 1; // imagen 200×200 cover en 100 → sobra margen
        var (panX, panY) = ImageCropMath.ClampPan(200, 200, viewport, scale, panX: 500, panY: -500);
        var (left, top) = ImageCropMath.ImageOrigin(200, 200, viewport, scale, panX, panY);
        Assert.True(left <= 0.001);
        Assert.True(top <= 0.001);
        Assert.True(left + 200 * scale >= viewport - 0.001);
        Assert.True(top + 200 * scale >= viewport - 0.001);
    }
}
