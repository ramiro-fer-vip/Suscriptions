using System;
using System.ComponentModel;
using System.Windows.Data;
using System.Windows.Markup;
using Suscripciones.Core.Localization;

namespace Suscripciones.App.Localization;

/// <summary>
/// Origen de datos enlazable que expone los textos del idioma activo y avisa a la interfaz cuando cambia,
/// de modo que todos los textos de XAML se actualizan al instante sin reiniciar.
/// </summary>
public sealed class LocalizationSource : INotifyPropertyChanged
{
    public static LocalizationSource Instance { get; } = new();

    private LocalizationSource() => Loc.LanguageChanged += () => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));

    public event PropertyChangedEventHandler? PropertyChanged;

    public string this[string key] => Loc.T(key);
}

/// <summary>Uso en XAML: <c>Text="{loc:T Nav_Subscriptions}"</c>.</summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class TExtension : MarkupExtension
{
    public TExtension() { }
    public TExtension(string key) => Key = key;

    [ConstructorArgument("key")]
    public string Key { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var binding = new Binding($"[{Key}]")
        {
            Source = LocalizationSource.Instance,
            Mode = BindingMode.OneWay
        };
        return binding.ProvideValue(serviceProvider);
    }
}
