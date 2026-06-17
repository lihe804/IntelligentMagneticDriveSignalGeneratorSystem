using System.Globalization;
using System.Windows.Data;
using MagneticDrive.Models;

namespace MagneticDrive.Converters;

public sealed class RotationDirectionTextConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is RotationDirection.Reverse ? "反向" : "正向";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is string text && text.Contains("反向", StringComparison.Ordinal)
            ? RotationDirection.Reverse
            : RotationDirection.Forward;
    }
}
