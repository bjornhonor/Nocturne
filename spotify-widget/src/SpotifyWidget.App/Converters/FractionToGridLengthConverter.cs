using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace SpotifyWidget.App.Converters;

/// <summary>Converts a 0-1 fraction into a proportional Star <see cref="GridLength"/>, for a two-column progress-bar Grid.</summary>
public sealed class FractionToGridLengthConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        double fraction = value is double d ? Math.Clamp(d, 0, 1) : 0;
        return new GridLength(fraction, GridUnitType.Star);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
