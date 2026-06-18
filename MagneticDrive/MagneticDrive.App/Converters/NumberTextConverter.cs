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
            return Binding.DoNothing;

        var destinationType = Nullable.GetUnderlyingType(targetType) ?? targetType;
        if (IsFloatingPointType(destinationType) && IsIncompleteDecimalText(text, culture))
            return Binding.DoNothing;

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

        return Binding.DoNothing;
    }

    private static bool IsFloatingPointType(Type type)
    {
        return type == typeof(double) || type == typeof(float) || type == typeof(decimal);
    }

    private static bool IsIncompleteDecimalText(string text, CultureInfo culture)
    {
        var trimmed = text.Trim();
        var decimalSeparator = culture.NumberFormat.NumberDecimalSeparator;

        return trimmed == decimalSeparator ||
               trimmed == "-" + decimalSeparator ||
               trimmed.EndsWith(decimalSeparator, StringComparison.Ordinal);
    }
}
