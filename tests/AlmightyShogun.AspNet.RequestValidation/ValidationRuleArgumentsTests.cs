using System.Globalization;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ValidationRuleArgumentsTests
{
    [Fact]
    public void RequireAny_WhenValuesExist_ReturnsThem()
    {
        string[] values = ["a"];

        Assert.Same(values, ValidationRuleArguments.RequireAny(values, "values"));
    }

    [Fact]
    public void RequireAny_WhenValuesAreEmpty_ThrowsArgumentOutOfRangeException()
    {
        ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(
            () => ValidationRuleArguments.RequireAny(Array.Empty<string>(), "values")
        );

        Assert.Equal("values", exception.ParamName);
    }

    [Fact]
    public void ConvertValues_WhenValueHasThePropertyType_KeepsIt()
    {
        Assert.Equal(["admin", null], ValidationRuleArguments.ConvertValues<string>(["admin", null], "values"));
    }

    [Fact]
    public void ConvertValues_WhenStringTargetsANumber_ParsesItWithTheInvariantCulture()
    {
        Assert.Equal([2, -3], ValidationRuleArguments.ConvertValues<int>(["2", "-3"], "values"));
        Assert.Equal([1.5m], ValidationRuleArguments.ConvertValues<decimal>(["1.5"], "values"));
        Assert.Equal([1.5], ValidationRuleArguments.ConvertValues<double>(["1.5"], "values"));
    }

    [Fact]
    public void ConvertValues_WhenNumberConvertsWithoutLoss_ConvertsIt()
    {
        Assert.Equal([5L], ValidationRuleArguments.ConvertValues<long>([5], "values"));
        Assert.Equal([5m], ValidationRuleArguments.ConvertValues<decimal>([5], "values"));
        Assert.Equal([5], ValidationRuleArguments.ConvertValues<int>([5.0], "values"));
        Assert.Equal([(byte)255], ValidationRuleArguments.ConvertValues<byte>([255L], "values"));
    }

    [Theory]
    [InlineData(1.5)]
    [InlineData(5000000000L)]
    [InlineData(-1)]
    public void ConvertValues_WhenNumberDoesNotFitThePropertyType_ThrowsArgumentException(object value)
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(() => ValidationRuleArguments.ConvertValues<uint>(
            [value],
            "values"
        ));

        Assert.Equal("values", exception.ParamName);
    }

    [Fact]
    public void ConvertValues_WhenConversionRoundsTheNumber_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => ValidationRuleArguments.ConvertValues<int>([1.5], "values"));
        Assert.Throws<ArgumentException>(() => ValidationRuleArguments.ConvertValues<float>([16777217], "values"));
        Assert.Throws<ArgumentException>(() => ValidationRuleArguments.ConvertValues<byte>([256], "values"));
    }

    [Fact]
    public void ConvertValues_WhenFloatingPointTargetsADecimal_KeepsTheShortestLiteral()
    {
        Assert.Equal([0.1m, 0.25m], ValidationRuleArguments.ConvertValues<decimal>([0.1, 0.25], "values"));
        Assert.Equal([0.1m], ValidationRuleArguments.ConvertValues<decimal>([0.1f], "values"));
        Assert.Equal([0.30000000000000004m], ValidationRuleArguments.ConvertValues<decimal>([0.1 + 0.2], "values"));
    }

    [Theory]
    [InlineData(1e-30)]
    [InlineData(1.2345678901234567e-20)]
    [InlineData(1e30)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void ConvertValues_WhenDoubleCannotBeADecimalWithoutLoss_ThrowsArgumentException(double value)
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(
            () => ValidationRuleArguments.ConvertValues<decimal>([value], "values")
        );

        Assert.Equal("values", exception.ParamName);
    }

    [Fact]
    public void ConvertValues_WhenFloatCannotBeADecimalWithoutLoss_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => ValidationRuleArguments.ConvertValues<decimal>([1e-30f], "values"));
    }

    [Fact]
    public void ConvertValues_WhenDoubleTargetsAFloat_KeepsTheShortestLiteral()
    {
        Assert.Equal([0.1f, 2.5f, -3.75f], ValidationRuleArguments.ConvertValues<float>([0.1, 2.5, -3.75], "values"));
    }

    [Theory]
    [InlineData(0.1f)]
    [InlineData(float.MaxValue)]
    [InlineData(float.MinValue)]
    [InlineData(float.Epsilon)]
    public void ConvertValues_WhenDoubleHoldsAnExactFloat_ConvertsIt(float value)
    {
        Assert.Equal([value], ValidationRuleArguments.ConvertValues<float>([(double)value], "values"));
    }

    [Theory]
    [InlineData(0.123456789)]
    [InlineData(1e300)]
    public void ConvertValues_WhenDoubleCannotBeAFloatWithoutLoss_ThrowsArgumentException(double value)
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(
            () => ValidationRuleArguments.ConvertValues<float>([value], "values")
        );

        Assert.Equal("values", exception.ParamName);
    }

    [Theory]
    [InlineData(0.1, "0.1")]
    [InlineData(0.0, "0")]
    [InlineData(-2.5, "-2.5")]
    public void ToDecimal_WhenValueFitsADecimal_KeepsItsLiteral(double value, string expected)
    {
        Assert.Equal(decimal.Parse(expected, CultureInfo.InvariantCulture), ValidationRuleArguments.ToDecimal(value));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(1e30)]
    [InlineData(1e-30)]
    [InlineData(-1e-30)]
    public void ToDecimal_WhenValueCannotBeADecimal_ThrowsOverflowException(double value)
    {
        Assert.Throws<OverflowException>(() => ValidationRuleArguments.ToDecimal(value));
    }

    [Fact]
    public void ConvertValues_WhenStringIsNotANumber_ThrowsArgumentExceptionWithTheParseError()
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(() => ValidationRuleArguments.ConvertValues<int>(["abc"], "values"));

        Assert.Equal("values", exception.ParamName);
        Assert.IsType<FormatException>(exception.InnerException);
    }

    [Fact]
    public void ConvertValues_WhenPropertyIsNullable_ConvertsToTheUnderlyingType()
    {
        Assert.Equal([5, null], ValidationRuleArguments.ConvertValues<int?>(["5", null], "values"));
    }

    [Fact]
    public void ConvertValues_WhenNullTargetsAReferenceType_KeepsNull()
    {
        Assert.Null(Assert.Single(ValidationRuleArguments.ConvertValues<Uri>([null], "values")));
    }

    [Fact]
    public void ConvertValues_WhenNullTargetsAValueType_ThrowsArgumentException()
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(() => ValidationRuleArguments.ConvertValues<int>([null], "values"));

        Assert.Equal("values", exception.ParamName);
    }

    [Fact]
    public void ConvertValues_WhenPropertyIsEnum_ReadsNamesAndIntegralNumbers()
    {
        ComparisonColor?[] colors = ValidationRuleArguments.ConvertValues<ComparisonColor?>(["Green", 2, (byte)0, 1L], "values");

        Assert.Equal([ComparisonColor.Green, ComparisonColor.Blue, ComparisonColor.Red, ComparisonColor.Green], colors);
    }

    [Fact]
    public void ConvertValues_WhenEnumValueCannotBeRead_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => ValidationRuleArguments.ConvertValues<ComparisonColor>(["Purple"], "values"));
        Assert.Throws<ArgumentException>(() => ValidationRuleArguments.ConvertValues<ComparisonColor>([1.0], "values"));
        Assert.Throws<ArgumentException>(() => ValidationRuleArguments.ConvertValues<ComparisonColor>([DayOfWeek.Monday], "values"));
    }

    [Theory]
    [InlineData("2026-07-20T10:00:00")]
    [InlineData("2026-07-20T10:00:00Z")]
    [InlineData("2026-07-20T12:00:00+02:00")]
    public void ConvertValues_WhenStringTargetsADateTime_ReadsItAsUtc(string value)
    {
        DateTime date = Assert.Single(ValidationRuleArguments.ConvertValues<DateTime>([value], "values"));

        Assert.Equal(DateTimeKind.Utc, date.Kind);
        Assert.Equal(new DateTime(2026, 7, 20, 10, 0, 0, DateTimeKind.Utc), date);
    }

    [Theory]
    [InlineData("2026-07-20T10:00:00")]
    [InlineData("2026-07-20T12:00:00+02:00")]
    public void ConvertValues_WhenStringTargetsADateTimeOffset_ReadsItAsUtc(string value)
    {
        DateTimeOffset date = Assert.Single(ValidationRuleArguments.ConvertValues<DateTimeOffset>([value], "values"));

        Assert.Equal(TimeSpan.Zero, date.Offset);
        Assert.Equal(new DateTimeOffset(2026, 7, 20, 10, 0, 0, TimeSpan.Zero), date);
    }

    [Theory]
    [InlineData("2026-01-01 ")]
    [InlineData(" 2026-01-01")]
    [InlineData("2026-01-01\n")]
    [InlineData("\t2026-01-01")]
    public void ConvertValues_WhenDateTimeStringHasSurroundingWhitespace_ThrowsArgumentException(string value)
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(
            () => ValidationRuleArguments.ConvertValues<DateTime>([value], "values")
        );

        Assert.Equal("values", exception.ParamName);
        Assert.IsType<FormatException>(exception.InnerException);
    }

    [Theory]
    [InlineData("2026-01-01 ")]
    [InlineData(" 2026-01-01")]
    [InlineData("2026-01-01\n")]
    [InlineData("\t2026-01-01")]
    public void ConvertValues_WhenDateTimeOffsetStringHasSurroundingWhitespace_ThrowsArgumentException(string value)
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(
            () => ValidationRuleArguments.ConvertValues<DateTimeOffset>([value], "values")
        );

        Assert.Equal("values", exception.ParamName);
        Assert.IsType<FormatException>(exception.InnerException);
    }

    [Fact]
    public void ConvertValues_WhenStringTargetsAnObjectType_UsesItsInvariantConverter()
    {
        Assert.Equal(
            [Guid.Parse("8a4e2b8c-1d0f-4c47-9f3e-6c2a5b7d9e01")],
            ValidationRuleArguments.ConvertValues<Guid>(["8a4e2b8c-1d0f-4c47-9f3e-6c2a5b7d9e01"], "values")
        );
        Assert.Equal([new DateOnly(2026, 7, 20)], ValidationRuleArguments.ConvertValues<DateOnly>(["2026-07-20"], "values"));
        Assert.Equal([new TimeOnly(10, 30)], ValidationRuleArguments.ConvertValues<TimeOnly>(["10:30"], "values"));
        Assert.Equal([TimeSpan.FromMinutes(90)], ValidationRuleArguments.ConvertValues<TimeSpan>(["01:30:00"], "values"));
        Assert.Equal(new Uri("https://example.com/"), Assert.Single(ValidationRuleArguments.ConvertValues<Uri>(
            ["https://example.com/"],
            "values"
        )));
    }

    [Fact]
    public void ConvertValues_WhenStringCannotBeReadAsTheObjectType_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => ValidationRuleArguments.ConvertValues<Guid>(["not a guid"], "values"));
        Assert.Throws<ArgumentException>(() => ValidationRuleArguments.ConvertValues<DateTime>(["not a date"], "values"));
    }

    [Fact]
    public void ConvertValues_WhenValueHasNoConversion_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => ValidationRuleArguments.ConvertValues<Guid>([5], "values"));
    }
}
