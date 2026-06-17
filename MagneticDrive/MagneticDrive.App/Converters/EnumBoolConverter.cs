using System.Globalization;
using System.Windows.Data;

namespace MagneticDrive.Converters;

/// <summary>
/// 枚举值与布尔值的双向转换器，用于将 RadioButton 的 IsChecked 绑定到枚举属性。
/// 使用方式：每个 RadioButton 的 ConverterParameter 设置为对应的枚举值字符串，
/// 当枚举属性值与 Parameter 匹配时返回 true（选中），否则返回 false。
/// 反向转换时，当 RadioButton 被选中（value=true），将 Parameter 字符串解析回枚举值。
/// 这避免了为每个枚举选项创建单独的布尔属性。
/// </summary>
public class EnumBoolConverter : IValueConverter
{
    /// <summary>
    /// 正向转换：枚举值 → 布尔值。
    /// 比较当前枚举值的字符串表示与 ConverterParameter 是否相等。
    /// </summary>
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value == null || parameter == null) return false;
        // 使用 ToString 比较而非直接 Equals，兼容枚举值和字符串参数的跨类型比较
        return value.ToString() == parameter.ToString();
    }

    /// <summary>
    /// 反向转换：布尔值 → 枚举值。
    /// 仅当 value 为 true 时执行转换（RadioButton 被选中），
    /// 返回 DoNothing 表示不更新源（RadioButton 取消选中时不应清除枚举值）。
    /// </summary>
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is true && parameter is string enumStr)
            return Enum.Parse(targetType, enumStr);
        // DoNothing 告诉绑定引擎忽略此次更新，避免取消选中时覆盖有效值
        return Binding.DoNothing;
    }
}
