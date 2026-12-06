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
    public void Scale_ClampsZoomTo50_250Percent()
    {
        const double viewport = 360;
        const int image = 400;
        var cover = ImageCropMath.MinCoverScale(image, image, viewport);
        Assert.Equal(cover * 0.5, ImageCropMath.Scale(image, image, viewport, 0.5));
        Assert.Equal(cover * 2.5, ImageCropMath.Scale(image, image, viewport, 2.5));
        Assert.Equal(cover * 0.5, ImageCropMath.Scale(image, image, viewport, 0.1)); // clamp min
        Assert.Equal(cover * 2.5, ImageCropMath.Scale(image, image, viewport, 9)); // clamp max
    }

    [Fact]
    public void ZoomOut_ExpandsSourceRegion_LikeAddingPadding()
    {
        const double viewport = 360;
        const int image = 400;
        var scaleIn = ImageCropMath.Scale(image, image, viewport, zoom: 2.5);
        var scaleOut = ImageCropMath.Scale(image, image, viewport, zoom: 0.5);
        var (_, _, wIn, _) = ImageCropMath.SourceRect(image, image, viewport, scaleIn, 0, 0);
        var (_, _, wOut, _) = ImageCropMath.SourceRect(image, image, viewport, scaleOut, 0, 0);
        Assert.True(wOut > wIn);
    }

    [Fact]
    public void SourceRect_StaysInsideImage()
    {
        var (x, y, w, h) = ImageCropMath.SourceRect(800, 600, 360, scale: 1.2, panX: 10, panY: -5);
        Assert.True(x >= 0 && y >= 0);
        Assert.True(w >= 1 && h >= 1);
        Assert.True(x + w <= 800);
        Assert.True(y + h <= 600);
    }

    [Fact]
    public void ClampPan_WhenImageLarger_KeepsViewportInsideImage()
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

    [Fact]
    public void ClampPan_WhenZoomedOut_AllowsMovingImageInsideFrame()
    {
        const double viewport = 100;
        // Imagen 40×40 a scale 1 → cabe con holgura; se puede desplazar.
        var (panX, _) = ImageCropMath.ClampPan(40, 40, viewport, scale: 1, panX: 40, panY: 0);
        var (left, _) = ImageCropMath.ImageOrigin(40, 40, viewport, 1, panX, 0);
        Assert.InRange(left, 0, viewport - 40);

        // Intentar sacar la imagen del marco por la derecha → se queda al borde.
        var (panFar, _) = ImageCropMath.ClampPan(40, 40, viewport, scale: 1, panX: 500, panY: 0);
        var (leftFar, _) = ImageCropMath.ImageOrigin(40, 40, viewport, 1, panFar, 0);
        Assert.Equal(viewport - 40, leftFar, 3);
    }

    [Fact]
    public void PanRoom_WhenZoomedIn_AllowsAllFourDirectionsFromCenter()
    {
        const double viewport = 100;
        const double scale = 2; // 200×200 visibles → desborda en X e Y
        var (l, r, u, d) = ImageCropMath.PanRoom(200, 200, viewport, scale, panX: 0, panY: 0);
        Assert.True(l > 10);
        Assert.True(r > 10);
        Assert.True(u > 10);
        Assert.True(d > 10);
    }

    [Fact]
    public void NudgePan_MovesRegionIndependentlyOnEachAxis()
    {
        const double viewport = 100;
        const double scale = 2;
        var (panX, panY) = ImageCropMath.NudgePan(200, 200, viewport, scale, 0, 0, deltaX: -30, deltaY: 20);
        var (left0, top0) = ImageCropMath.ImageOrigin(200, 200, viewport, scale, 0, 0);
        var (left1, top1) = ImageCropMath.ImageOrigin(200, 200, viewport, scale, panX, panY);
        Assert.True(left1 < left0); // imagen hacia la izquierda
        Assert.True(top1 > top0);  // imagen hacia abajo
    }

    [Fact]
    public void ZoomForPadding_ReducesZoomBelowOne()
    {
        // 120 + 20 por lado → 160; zoom relativo 120/160 = 0.75
        Assert.Equal(0.75, ImageCropMath.ZoomForPadding(120, 20));
    }
}
