using System.Linq;
using System.Windows;
using System.Windows.Input;
using Suscripciones.App.ViewModels;

namespace Suscripciones.App.Views;

public partial class SubscriptionEditorWindow : Window
{
    private readonly SubscriptionEditorViewModel _viewModel;

    public SubscriptionEditorWindow(SubscriptionEditorViewModel viewModel)
    {
        _viewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
        viewModel.CloseRequested += ok => DialogResult = ok;
        Closed += (_, _) => viewModel.OnWindowClosed();
    }
}

public partial class CardEditorWindow : Window
{
    private readonly CardEditorViewModel _viewModel;

    public CardEditorWindow(CardEditorViewModel viewModel)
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
