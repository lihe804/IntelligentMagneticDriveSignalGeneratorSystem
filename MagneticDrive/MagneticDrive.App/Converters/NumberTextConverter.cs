using System.Globalization;
using System.Windows.Data;

namespace MagneticDrive.Converters;

public sealed class NumberTextConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value switch
        {
            double d => d.ToString("G", culture),
            float f => f.ToString("G", culture),
            decimal m => m.ToString("G", culture),
            _ => value?.ToString() ?? ""
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var text = value?.ToString();
        if (string.IsNullOrWhiteSpace(text))
            return ZeroValue(targetType);

        var destinationType = Nullable.GetUnderlyingType(targetType) ?? targetType;
        if (destinationType == typeof(double) &&
            double.TryParse(text, NumberStyles.Float, culture, out var doubleValue))
            return doubleValue;

        if (destinationType == typeof(float) &&
            float.TryParse(text, NumberStyles.Float, culture, out var floatValue))
            return floatValue;

        if (destinationType == typeof(decimal) &&
            decimal.TryParse(text, NumberStyles.Float, culture, out var decimalValue))
            return decimalValue;

        if (destinationType == typeof(int) &&
            int.TryParse(text, NumberStyles.Integer, culture, out var intValue))
            return intValue;

        return ZeroValue(targetType);
    }

    private static object ZeroValue(Type targetType)
    {
        var destinationType = Nullable.GetUnderlyingType(targetType) ?? targetType;
        if (destinationType == typeof(float))
            return 0f;
        if (destinationType == typeof(decimal))
            return 0m;
        if (destinationType == typeof(int))
            return 0;

        return 0d;
    }
}
