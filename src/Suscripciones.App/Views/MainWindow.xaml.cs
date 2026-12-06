using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Suscripciones.App.Services;
using Suscripciones.App.ViewModels;
using Suscripciones.Core.Localization;
using Suscripciones.Core.Models;

namespace Suscripciones.App.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow(MainViewModel viewModel)
    {
        _viewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
    }

    /// <summary>
    /// Aplica el tema conservando el scroll de Configuración (Fluent al recargar recursos lo resetea).
    /// </summary>
    public void ApplyThemePreservingSettingsScroll(AppSettings settings)
    {
        var offset = SettingsScroll.VerticalOffset;
        ThemeService.Apply(Application.Current, settings);
        RestoreSettingsScroll(offset);
    }

    private void RestoreSettingsScroll(double offset)
    {
        void Restore()
        {
            if (!IsLoaded) return;
            SettingsScroll.ScrollToVerticalOffset(offset);
        }

        // Tras ThemeMode Fluent puede relayoutar varias veces; restaurar en dos momentos.
        Dispatcher.BeginInvoke(Restore, DispatcherPriority.Loaded);
        Dispatcher.BeginInvoke(Restore, DispatcherPriority.ContextIdle);
    }

    /// <summary>Evita que al enfocar un swatch el ScrollViewer salte a otra posición.</summary>
    private void ThemeSwatch_RequestBringIntoView(object sender, RequestBringIntoViewEventArgs e) =>
        e.Handled = true;

    private void OpenLinks_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: SubscriptionItemViewModel item } || !item.HasLinks) return;
        if (item.Links.Count == 1)
        {
            _viewModel.OpenLinkCommand.Execute(item.Links[0]);
            return;
        }
        var menu = new ContextMenu { PlacementTarget = (UIElement)sender, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        foreach (var link in item.Links)
        {
            var copy = link;
            var mi = new MenuItem { Header = string.IsNullOrWhiteSpace(copy.Label) ? copy.Url : copy.Label };
            mi.Click += (_, _) => _viewModel.OpenLinkCommand.Execute(copy);
            menu.Items.Add(mi);
        }
        menu.IsOpen = true;
    }
    /// <summary>Menú con una bandera por idioma (más "Automático"), que se abre desde la barra superior.</summary>
    private void LanguageButton_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu
        {
            PlacementTarget = LanguageButton,
            Placement = System.Windows.Controls.Primitives.PlacementMode.Custom,
            // Alinea el borde derecho del menú con el del botón para que no se salga de la ventana.
            CustomPopupPlacementCallback = (popupSize, targetSize, _) => new[]
            {
                new System.Windows.Controls.Primitives.CustomPopupPlacement(
                    new Point(targetSize.Width - popupSize.Width, targetSize.Height + 2),
                    System.Windows.Controls.Primitives.PopupPrimaryAxis.None)
            }
        };
        foreach (var option in _viewModel.LanguageOptions)
        {
            var flag = new Border
            {
                Style = (Style)FindResource("FlagBox"),
                Background = (Brush?)new FlagBrushConverter().Convert(option.FlagCode, typeof(Brush), null!, System.Globalization.CultureInfo.InvariantCulture)
            };
            var panel = new StackPanel { Orientation = Orientation.Horizontal };
            panel.Children.Add(flag);
            panel.Children.Add(new TextBlock
            {
                Text = option.Name,
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                FontWeight = option.IsSelected ? FontWeights.SemiBold : FontWeights.Normal
            });
            var code = option.Code;
            var item = new MenuItem { Header = panel, IsChecked = option.IsSelected };
            item.Click += (_, _) => _viewModel.SelectLanguage(code);
            menu.Items.Add(item);
            if (option.IsAuto) menu.Items.Add(new Separator());
        }
        menu.IsOpen = true;
    }
    /// <summary>Muestra la ventana (desde la bandeja) y la trae al frente.</summary>
    public void ShowAndActivate()
    {
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        Topmost = true;   // truco habitual para forzar el primer plano
        Topmost = false;
        Focus();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        // Con "seguir en segundo plano" la ventana solo se oculta; la app sigue viva en la bandeja.
        if (!App.IsExiting && _viewModel.Data.Settings.CloseToTray)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        base.OnClosing(e);
    }
}
