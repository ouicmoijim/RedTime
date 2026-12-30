using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace RedTime.App.Controls;

/// <summary>Cache un texte vide, ou ce qui n'existe pas, et la place qu'il prendrait.</summary>
public sealed class AnyToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is null or "" ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
