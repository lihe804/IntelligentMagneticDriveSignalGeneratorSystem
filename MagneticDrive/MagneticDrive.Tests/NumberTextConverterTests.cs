using System.Globalization;
using System.Windows.Data;
using FluentAssertions;
using MagneticDrive.Converters;

namespace MagneticDrive.Tests;

public class NumberTextConverterTests
{
    private readonly NumberTextConverter _converter = new();
    private readonly CultureInfo _culture = CultureInfo.InvariantCulture;

    [Theory]
    [InlineData("1.")]
    [InlineData(".")]
    [InlineData("-.")]
    public void ConvertBack_KeepsIncompleteDecimalTextInTextBox(string text)
    {
        var result = _converter.ConvertBack(text, typeof(double), null!, _culture);

        result.Should().BeSameAs(Binding.DoNothing);
    }

    [Fact]
    public void ConvertBack_ParsesCompletedDecimal()
    {
        var result = _converter.ConvertBack("1.25", typeof(double), null!, _culture);

        result.Should().Be(1.25);
    }
}
