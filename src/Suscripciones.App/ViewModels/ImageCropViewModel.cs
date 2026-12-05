using System;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using Suscripciones.App.Services;
using Suscripciones.Core.Localization;

namespace Suscripciones.App.ViewModels;

/// <summary>Editor de región y zoom para la imagen de la suscripción.</summary>
public sealed class ImageCropViewModel : ObservableObject
{
    public const double ViewportSize = 360;
    public const int OutputSize = 256;

    private readonly BitmapSource _source;
    private double _zoom = 1;
    private double _panX;
    private double _panY;
    private double _imageLeft;
    private double _imageTop;
    private double _imageScale;
    private double _gestureBasePanX;
    private double _gestureBasePanY;

    public ImageCropViewModel(BitmapSource source)
    {
        _source = source;
        ImageWidth = source.PixelWidth;
        ImageHeight = source.PixelHeight;
        ApplyTransform();

        ConfirmCommand = new RelayCommand(() => CloseRequested?.Invoke(true));
        CancelCommand = new RelayCommand(() => CloseRequested?.Invoke(false));
        ResetCommand = new RelayCommand(Reset);
    }

    public event Action<bool>? CloseRequested;

    public BitmapSource Source => _source;
    public int ImageWidth { get; }
    public int ImageHeight { get; }

    /// <summary>1 = máxima área visible (cover); mayor = más acercamiento.</summary>
    public double Zoom
    {
        get => _zoom;
        set => SetZoomKeepingPoint(ViewportSize / 2, ViewportSize / 2, Math.Clamp(value, 1, 8));
    }

    public string ZoomPercentText => Loc.T("Crop_ZoomValue", (int)Math.Round(Zoom * 100));

    public double ImageLeft { get => _imageLeft; private set => Set(ref _imageLeft, value); }
    public double ImageTop { get => _imageTop; private set => Set(ref _imageTop, value); }
    public double ImageDisplayWidth => ImageWidth * _imageScale;
    public double ImageDisplayHeight => ImageHeight * _imageScale;

    public string RegionHint
    {
        get
        {
            var (x, y, w, _) = CurrentSourceRect();
            return Loc.T("Crop_RegionHint", w, w, x, y);
        }
    }

    public ICommand ConfirmCommand { get; }
    public ICommand CancelCommand { get; }
    public ICommand ResetCommand { get; }

    public void BeginPanGesture()
    {
        _gestureBasePanX = _panX;
        _gestureBasePanY = _panY;
    }

    public void SetPanFromGesture(double deltaX, double deltaY)
    {
        _panX = _gestureBasePanX + deltaX;
        _panY = _gestureBasePanY + deltaY;
        ApplyTransform();
    }

    public void ZoomAt(double viewportX, double viewportY, double factor)
    {
        SetZoomKeepingPoint(viewportX, viewportY, Math.Clamp(_zoom * factor, 1, 8));
    }

    private void SetZoomKeepingPoint(double viewportX, double viewportY, double newZoom)
    {
        if (Math.Abs(newZoom - _zoom) < 0.0001) return;
        var imgX = (viewportX - _imageLeft) / _imageScale;
        var imgY = (viewportY - _imageTop) / _imageScale;
        _zoom = newZoom;
        Raise(nameof(Zoom));
        Raise(nameof(ZoomPercentText));
        _imageScale = ImageCropMath.Scale(ImageWidth, ImageHeight, ViewportSize, _zoom);
        _panX = viewportX - ViewportSize / 2 + ImageWidth * _imageScale / 2 - imgX * _imageScale;
        _panY = viewportY - ViewportSize / 2 + ImageHeight * _imageScale / 2 - imgY * _imageScale;
        ApplyTransform();
    }

    private void Reset()
    {
        _zoom = 1;
        _panX = 0;
        _panY = 0;
        Raise(nameof(Zoom));
        Raise(nameof(ZoomPercentText));
        ApplyTransform();
    }

    private void ApplyTransform()
    {
        _imageScale = ImageCropMath.Scale(ImageWidth, ImageHeight, ViewportSize, _zoom);
        (_panX, _panY) = ImageCropMath.ClampPan(ImageWidth, ImageHeight, ViewportSize, _imageScale, _panX, _panY);
        var (left, top) = ImageCropMath.ImageOrigin(ImageWidth, ImageHeight, ViewportSize, _imageScale, _panX, _panY);
        ImageLeft = left;
        ImageTop = top;
        Raise(nameof(ImageDisplayWidth));
        Raise(nameof(ImageDisplayHeight));
        Raise(nameof(RegionHint));
    }

    public (int X, int Y, int Width, int Height) CurrentSourceRect() =>
        ImageCropMath.SourceRect(ImageWidth, ImageHeight, ViewportSize, _imageScale, _panX, _panY);

    public BitmapSource RenderResult()
    {
        var (x, y, side, _) = CurrentSourceRect();
        return ImagePng.CropToSquare(_source, x, y, side, OutputSize);
    }
}
