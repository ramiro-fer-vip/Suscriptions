using System.Windows;
using System.Windows.Input;
using Suscripciones.App.ViewModels;

namespace Suscripciones.App.Views;

public partial class ImageCropWindow : Window
{
    private readonly ImageCropViewModel _vm;
    private Point? _dragStart;

    public ImageCropWindow(ImageCropViewModel viewModel)
    {
        _vm = viewModel;
        DataContext = viewModel;
        InitializeComponent();
        viewModel.CloseRequested += ok => DialogResult = ok;
    }

    private void Stage_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragStart = e.GetPosition(Stage);
        _vm.BeginPanGesture();
        Stage.CaptureMouse();
        e.Handled = true;
    }

    private void Stage_MouseMove(object sender, MouseEventArgs e)
    {
        if (_dragStart is null || e.LeftButton != MouseButtonState.Pressed) return;
        var pos = e.GetPosition(Stage);
        _vm.SetPanFromGesture(pos.X - _dragStart.Value.X, pos.Y - _dragStart.Value.Y);
        e.Handled = true;
    }

    private void Stage_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_dragStart is null) return;
        _dragStart = null;
        Stage.ReleaseMouseCapture();
        e.Handled = true;
    }

    private void Stage_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        var pos = e.GetPosition(Stage);
        _vm.ZoomAt(pos.X, pos.Y, e.Delta > 0 ? 1.1 : 1 / 1.1);
        e.Handled = true;
    }
}
