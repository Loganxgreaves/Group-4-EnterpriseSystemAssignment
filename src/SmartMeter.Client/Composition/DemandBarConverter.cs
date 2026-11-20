using System.Globalization;
using Avalonia.Data.Converters;

namespace SmartMeter.Client.Composition;

/// <summary>
/// Converts instantaneous watts into the progress-bar percentage shown by each meter panel.
/// </summary>
public sealed class DemandBarConverter : IValueConverter
{
    private const int MaximumPowerWatts = 900;

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not int powerWatts)
        {
            return 0d;
        }

        return Math.Clamp(powerWatts, 0, MaximumPowerWatts) * 100d / MaximumPowerWatts;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException("The demand bar is a one-way display.");
}
