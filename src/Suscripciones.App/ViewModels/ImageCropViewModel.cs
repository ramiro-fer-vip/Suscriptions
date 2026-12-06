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
    public const double MinZoom = ImageCropMath.MinZoom;
    public const double MaxZoom = ImageCropMath.MaxZoom;
    public const double NudgeStep = 12;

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
        NudgeLeftCommand = new RelayCommand(() => Nudge(-NudgeStep, 0), () => CanNudgeLeft);
        NudgeRightCommand = new RelayCommand(() => Nudge(NudgeStep, 0), () => CanNudgeRight);
        NudgeUpCommand = new RelayCommand(() => Nudge(0, -NudgeStep), () => CanNudgeUp);
        NudgeDownCommand = new RelayCommand(() => Nudge(0, NudgeStep), () => CanNudgeDown);
    }

    public event Action<bool>? CloseRequested;

    public BitmapSource Source => _source;
    public int ImageWidth { get; }
    public int ImageHeight { get; }

    /// <summary>1 = cover; 0.5–1 = alejar; 1–2.5 = acercar.</summary>
    public double Zoom
    {
        get => _zoom;
        set => SetZoomKeepingPoint(ViewportSize / 2, ViewportSize / 2, Math.Clamp(value, MinZoom, MaxZoom));
    }

    public string ZoomPercentText => Loc.T("Crop_ZoomValue", (int)Math.Round(Zoom * 100));

    public double ImageLeft { get => _imageLeft; private set => Set(ref _imageLeft, value); }
    public double ImageTop { get => _imageTop; private set => Set(ref _imageTop, value); }
    public double ImageDisplayWidth => ImageWidth * _imageScale;
    public double ImageDisplayHeight => ImageHeight * _imageScale;

    public bool CanNudgeLeft { get; private set; }
    public bool CanNudgeRight { get; private set; }
    public bool CanNudgeUp { get; private set; }
    public bool CanNudgeDown { get; private set; }

    public string RegionHint
    {
        get
        {
            var (x, y, w, h) = CurrentSourceRect();
            return Loc.T("Crop_RegionHint", w, h, x, y);
        }
    }

    public ICommand ConfirmCommand { get; }
    public ICommand CancelCommand { get; }
    public ICommand ResetCommand { get; }
    public ICommand NudgeLeftCommand { get; }
    public ICommand NudgeRightCommand { get; }
    public ICommand NudgeUpCommand { get; }
    public ICommand NudgeDownCommand { get; }

    public void BeginPanGesture()
    {
        _gestureBasePanX = _panX;
        _gestureBasePanY = _panY;
    }

    /// <summary>Arrastre: positivo mueve la imagen hacia la derecha / abajo.</summary>
    public void SetPanFromGesture(double deltaX, double deltaY)
    {
        _panX = _gestureBasePanX + deltaX;
        _panY = _gestureBasePanY + deltaY;
        ApplyTransform();
    }

    public void Nudge(double deltaX, double deltaY)
    {
        (_panX, _panY) = ImageCropMath.NudgePan(
            ImageWidth, ImageHeight, ViewportSize, _imageScale, _panX, _panY, deltaX, deltaY);
        ApplyTransform();
    }

    public void ZoomAt(double viewportX, double viewportY, double factor)
    {
        SetZoomKeepingPoint(viewportX, viewportY, Math.Clamp(_zoom * factor, MinZoom, MaxZoom));
    }

    private void SetZoomKeepingPoint(double viewportX, double viewportY, double newZoom)
    {
        if (Math.Abs(newZoom - _zoom) < 0.0001) return;
        var imgX = _imageScale > 0 ? (viewportX - _imageLeft) / _imageScale : ImageWidth / 2.0;
        var imgY = _imageScale > 0 ? (viewportY - _imageTop) / _imageScale : ImageHeight / 2.0;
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
        UpdateNudgeFlags();
    }

    private void UpdateNudgeFlags()
    {
        var (left, right, up, down) = ImageCropMath.PanRoom(
            ImageWidth, ImageHeight, ViewportSize, _imageScale, _panX, _panY);
        const double eps = 0.5;
        CanNudgeLeft = left > eps;
        CanNudgeRight = right > eps;
        CanNudgeUp = up > eps;
        CanNudgeDown = down > eps;
        Raise(nameof(CanNudgeLeft));
        Raise(nameof(CanNudgeRight));
        Raise(nameof(CanNudgeUp));
        Raise(nameof(CanNudgeDown));
        CommandManager.InvalidateRequerySuggested();
    }

    public (int X, int Y, int Width, int Height) CurrentSourceRect() =>
        ImageCropMath.SourceRect(ImageWidth, ImageHeight, ViewportSize, _imageScale, _panX, _panY);

    /// <summary>Composición WYSIWYG del marco.</summary>
    public BitmapSource RenderResult() =>
        ImagePng.RenderViewport(
            _source, ImageLeft, ImageTop, ImageDisplayWidth, ImageDisplayHeight, ViewportSize, OutputSize);
}
