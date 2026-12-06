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
        Stage.Focus();
        e.Handled = true;
    }

    private void Stage_MouseMove(object sender, MouseEventArgs e)
    {
        if (_dragStart is null || e.LeftButton != MouseButtonState.Pressed) return;
        var pos = e.GetPosition(Stage);
        // Delta positivo = arrastrar hacia la derecha/abajo → la imagen se mueve con el cursor.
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

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var step = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)
            ? ImageCropViewModel.NudgeStep * 4
            : ImageCropViewModel.NudgeStep;

        switch (e.Key)
        {
            case Key.Left:
                _vm.Nudge(-step, 0);
                e.Handled = true;
                break;
            case Key.Right:
                _vm.Nudge(step, 0);
                e.Handled = true;
                break;
            case Key.Up:
                _vm.Nudge(0, -step);
                e.Handled = true;
                break;
            case Key.Down:
                _vm.Nudge(0, step);
                e.Handled = true;
                break;
        }
    }
}
