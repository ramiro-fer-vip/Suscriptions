using System.Linq;
using System.Windows;
using System.Windows.Input;
using Suscripciones.App.ViewModels;

namespace Suscripciones.App.Views;

public partial class CertificateEditorWindow : Window
{
    private readonly CertificateEditorViewModel _viewModel;

    public CertificateEditorWindow(CertificateEditorViewModel viewModel)
    {
        _viewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
        viewModel.CloseRequested += ok => DialogResult = ok;
        Closed += (_, _) => _viewModel.OnWindowClosed();
    }

    private void Digits_PreviewTextInput(object sender, TextCompositionEventArgs e) =>
        e.Handled = !e.Text.All(char.IsAsciiDigit);
}
