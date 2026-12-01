using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace Suscripciones.App;

/// <summary>
/// Convierte bool / null / texto / número en Visibility. Con ConverterParameter="invert" invierte el resultado.
/// </summary>
public sealed class VisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var visible = value switch
        {
            bool b => b,
            null => false,
            string s => s.Length > 0,
            int i => i != 0,
            _ => true
        };
        if (parameter is string p && p.Equals("invert", StringComparison.OrdinalIgnoreCase)) visible = !visible;
        return visible ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Convierte un código de idioma (es, en, it, de, fr) en el pincel de su bandera (Themes/Flags.xaml).</summary>
public sealed class FlagBrushConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string code ? Application.Current.TryFindResource("Flag_" + code) : null;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}