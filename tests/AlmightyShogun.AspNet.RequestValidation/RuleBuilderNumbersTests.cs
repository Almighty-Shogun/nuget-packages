using Microsoft.AspNetCore.Http;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class RuleBuilderNumbersTests
{
    public static TheoryData<object> NumericTypes => new()
    {
        (byte)2,
        (sbyte)2,
        (short)2,
        (ushort)2,
        2,
        2u,
        2L,
        2UL,
        2f,
        2d,
        2m
    };

    public static TheoryData<object, string?> DecimalValues => new()
    {
        { 1.50m, null },
        { 0.00m, null },
        { 1.5m, "validation.decimal(2)" },
        { 1.500m, "validation.decimal(2)" },
        { 1.25, null },
        { 1.5, "validation.decimal(2)" },
        { 2, "validation.decimal(2)" }
    };

    [Theory]
    [InlineData(5)]
    [InlineData(5L)]
    [InlineData(2.5)]
    [InlineData(2.5f)]
    [InlineData("12.5")]
    [InlineData("-3")]
    public async Task Numeric_WhenTheValueIsANumber_Passes(object value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.Numeric()));
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("1.2.3")]
    [InlineData("1e5")]
    [InlineData(true)]
    [InlineData('5')]
    public async Task Numeric_WhenTheValueIsNoNumber_FailsWithTheNumericKey(object value)
    {
        Assert.Equal("validation.numeric", await ErrorAsync(value, rule => rule.Numeric()));
    }

    [Fact]
    public async Task Numeric_WhenTheValueIsADecimal_Passes()
    {
        Assert.Null(await ErrorAsync(12.5m, rule => rule.Numeric()));
    }

    [Theory]
    [InlineData(5)]
    [InlineData((byte)5)]
    [InlineData(5L)]
    [InlineData(5UL)]
    [InlineData("42")]
    [InlineData("-7")]
    public async Task Integer_WhenTheValueIsAnInteger_Passes(object value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.Integer()));
    }

    [Theory]
    [InlineData(5.0)]
    [InlineData(5.0f)]
    [InlineData("5.0")]
    [InlineData("1e3")]
    [InlineData("abc")]
    [InlineData(true)]
    public async Task Integer_WhenTheValueIsNoInteger_FailsWithTheIntegerKey(object value)
    {
        Assert.Equal("validation.integer", await ErrorAsync(value, rule => rule.Integer()));
    }

    [Fact]
    public async Task Integer_WhenADecimalHoldsAWholeNumber_FailsWithTheIntegerKey()
    {
        Assert.Equal("validation.integer", await ErrorAsync(5m, rule => rule.Integer()));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(3.5)]
    public async Task Min_WhenTheNumberIsAtLeastTheMinimum_Passes(object value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.Min(3)));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(2.99)]
    [InlineData(-3)]
    public async Task Min_WhenTheNumberIsBelowTheMinimum_FailsWithTheNumericKey(object value)
    {
        Assert.Equal("validation.min.numeric(3)", await ErrorAsync(value, rule => rule.Min(3)));
    }

    [Theory]
    [MemberData(nameof(NumericTypes))]
    public async Task Min_WhenTheNumberHasAnyNumericType_ComparesItsValue(object value)
    {
        Assert.Equal("validation.min.numeric(3)", await ErrorAsync(value, rule => rule.Min(3)));
        Assert.Null(await ErrorAsync(value, rule => rule.Min(2)));
    }

    [Fact]
    public async Task Min_WhenTheMinimumHasAFraction_ReportsItInvariantly()
    {
        Assert.Equal("validation.min.numeric(2.5)", await ErrorAsync(2.4m, rule => rule.Min(2.5m)));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(-10)]
    public async Task Max_WhenTheNumberIsAtMostTheMaximum_Passes(object value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.Max(3)));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(3.01)]
    public async Task Max_WhenTheNumberIsAboveTheMaximum_FailsWithTheNumericKey(object value)
    {
        Assert.Equal("validation.max.numeric(3)", await ErrorAsync(value, rule => rule.Max(3)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]
    public async Task Between_WhenTheNumberIsInTheInclusiveRange_Passes(object value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.Between(1, 5)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(0.99)]
    [InlineData(6)]
    public async Task Between_WhenTheNumberIsOutsideTheRange_FailsWithBothBounds(object value)
    {
        Assert.Equal("validation.between.numeric(1, 5)", await ErrorAsync(value, rule => rule.Between(1, 5)));
    }

    [Fact]
    public async Task Size_WhenTheNumberEqualsTheSize_Passes()
    {
        Assert.Null(await ErrorAsync(3, rule => rule.Size(3)));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3.5)]
    [InlineData(4)]
    public async Task Size_WhenTheNumberDiffersFromTheSize_FailsWithTheNumericKey(object value)
    {
        Assert.Equal("validation.size.numeric(3)", await ErrorAsync(value, rule => rule.Size(3)));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(3.01)]
    public async Task GreaterThan_WhenTheNumberExceedsTheBound_Passes(object value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.GreaterThan(3)));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(2)]
    public async Task GreaterThan_WhenTheNumberDoesNotExceedTheBound_FailsWithTheNumericKey(object value)
    {
        Assert.Equal("validation.greater-than.numeric(3)", await ErrorAsync(value, rule => rule.GreaterThan(3)));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    public async Task GreaterThanOrEqual_WhenTheNumberIsAtLeastTheBound_Passes(object value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.GreaterThanOrEqual(3)));
    }

    [Fact]
    public async Task GreaterThanOrEqual_WhenTheNumberIsBelowTheBound_FailsWithTheNumericKey()
    {
        Assert.Equal("validation.greater-than-or-equal.numeric(3)", await ErrorAsync(2.99, rule => rule.GreaterThanOrEqual(3)));
    }

    [Fact]
    public async Task LessThan_WhenTheNumberIsBelowTheBound_Passes()
    {
        Assert.Null(await ErrorAsync(2.99, rule => rule.LessThan(3)));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    public async Task LessThan_WhenTheNumberIsAtLeastTheBound_FailsWithTheNumericKey(object value)
    {
        Assert.Equal("validation.less-than.numeric(3)", await ErrorAsync(value, rule => rule.LessThan(3)));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(2)]
    public async Task LessThanOrEqual_WhenTheNumberIsAtMostTheBound_Passes(object value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.LessThanOrEqual(3)));
    }

    [Fact]
    public async Task LessThanOrEqual_WhenTheNumberExceedsTheBound_FailsWithTheNumericKey()
    {
        Assert.Equal("validation.less-than-or-equal.numeric(3)", await ErrorAsync(3.01, rule => rule.LessThanOrEqual(3)));
    }

    [Theory]
    [InlineData("Min", "abc", null)]
    [InlineData("Min", "5", "validation.min.string(3)")]
    [InlineData("Max", "999", null)]
    [InlineData("Max", "abcd", "validation.max.string(3)")]
    [InlineData("Between", "abcde", null)]
    [InlineData("Between", "ab", "validation.between.string(3, 5)")]
    [InlineData("Size", "123", null)]
    [InlineData("Size", "3", "validation.size.string(3)")]
    [InlineData("GreaterThan", "abcd", null)]
    [InlineData("GreaterThan", "abc", "validation.greater-than.string(3)")]
    [InlineData("GreaterThanOrEqual", "abc", null)]
    [InlineData("GreaterThanOrEqual", "ab", "validation.greater-than-or-equal.string(3)")]
    [InlineData("LessThan", "ab", null)]
    [InlineData("LessThan", "abc", "validation.less-than.string(3)")]
    [InlineData("LessThanOrEqual", "abc", null)]
    [InlineData("LessThanOrEqual", "abcd", "validation.less-than-or-equal.string(3)")]
    public async Task SizeRules_WhenTheValueIsAString_MeasureItsLength(string ruleName, string value, string? expected)
    {
        Assert.Equal(expected, await ErrorAsync(value, SizeRuleNamed(ruleName)));
    }

    [Theory]
    [InlineData("Min", 3, null)]
    [InlineData("Min", 2, "validation.min.array(3)")]
    [InlineData("Max", 3, null)]
    [InlineData("Max", 4, "validation.max.array(3)")]
    [InlineData("Between", 5, null)]
    [InlineData("Between", 6, "validation.between.array(3, 5)")]
    [InlineData("Size", 3, null)]
    [InlineData("Size", 2, "validation.size.array(3)")]
    [InlineData("GreaterThan", 4, null)]
    [InlineData("GreaterThan", 3, "validation.greater-than.array(3)")]
    [InlineData("GreaterThanOrEqual", 3, null)]
    [InlineData("GreaterThanOrEqual", 2, "validation.greater-than-or-equal.array(3)")]
    [InlineData("LessThan", 2, null)]
    [InlineData("LessThan", 3, "validation.less-than.array(3)")]
    [InlineData("LessThanOrEqual", 3, null)]
    [InlineData("LessThanOrEqual", 4, "validation.less-than-or-equal.array(3)")]
    public async Task SizeRules_WhenTheValueIsACollection_MeasureItsCount(string ruleName, int count, string? expected)
    {
        Assert.Equal(expected, await ErrorAsync(Enumerable.Range(10, count).ToList(), SizeRuleNamed(ruleName)));
    }

    [Theory]
    [InlineData("Min", 3072, null)]
    [InlineData("Min", 3071, "validation.min.file(3)")]
    [InlineData("Max", 3072, null)]
    [InlineData("Max", 3073, "validation.max.file(3)")]
    [InlineData("Between", 5120, null)]
    [InlineData("Between", 5121, "validation.between.file(3, 5)")]
    [InlineData("Size", 3072, null)]
    [InlineData("Size", 3000, "validation.size.file(3)")]
    [InlineData("GreaterThan", 3073, null)]
    [InlineData("GreaterThan", 3072, "validation.greater-than.file(3)")]
    [InlineData("GreaterThanOrEqual", 3072, null)]
    [InlineData("GreaterThanOrEqual", 3071, "validation.greater-than-or-equal.file(3)")]
    [InlineData("LessThan", 3071, null)]
    [InlineData("LessThan", 3072, "validation.less-than.file(3)")]
    [InlineData("LessThanOrEqual", 3072, null)]
    [InlineData("LessThanOrEqual", 3073, "validation.less-than-or-equal.file(3)")]
    public async Task SizeRules_WhenTheValueIsAFile_MeasureItsKilobytes(string ruleName, long bytes, string? expected)
    {
        Assert.Equal(expected, await ErrorAsync(Upload(bytes), SizeRuleNamed(ruleName)));
    }

    [Theory]
    [InlineData("Min")]
    [InlineData("Max")]
    [InlineData("Between")]
    [InlineData("Size")]
    [InlineData("GreaterThan")]
    [InlineData("GreaterThanOrEqual")]
    [InlineData("LessThan")]
    [InlineData("LessThanOrEqual")]
    public async Task SizeRules_WhenTheValueIsNullOrEmpty_Pass(string ruleName)
    {
        Assert.Null(await ErrorAsync(null, SizeRuleNamed(ruleName)));
        Assert.Null(await ErrorAsync("", SizeRuleNamed(ruleName)));
        Assert.Null(await ErrorAsync(new List<int>(), SizeRuleNamed(ruleName)));
        Assert.Null(await ErrorAsync(Upload(0), SizeRuleNamed(ruleName)));
    }

    [Theory]
    [InlineData("Min")]
    [InlineData("Max")]
    [InlineData("Between")]
    [InlineData("Size")]
    [InlineData("GreaterThan")]
    [InlineData("GreaterThanOrEqual")]
    [InlineData("LessThan")]
    [InlineData("LessThanOrEqual")]
    public async Task SizeRules_WhenTheValueHasNoSize_FailWithTheNumericKey(string ruleName)
    {
        Assert.Equal("validation.numeric", await ErrorAsync(true, SizeRuleNamed(ruleName)));
        Assert.Equal("validation.numeric", await ErrorAsync(DateTime.UnixEpoch, SizeRuleNamed(ruleName)));
        Assert.Equal("validation.numeric", await ErrorAsync(double.NaN, SizeRuleNamed(ruleName)));
    }

    [Theory]
    [InlineData(double.PositiveInfinity, null, "validation.max.numeric(3)")]
    [InlineData(double.NegativeInfinity, "validation.min.numeric(3)", null)]
    [InlineData(1e30, null, "validation.max.numeric(3)")]
    [InlineData(-1e30, "validation.min.numeric(3)", null)]
    public async Task SizeRules_WhenTheNumberIsBeyondTheDecimalRange_CompareItBeyondEveryBound(
        double value,
        string? expectedMin,
        string? expectedMax
    )
    {
        Assert.Equal(expectedMin, await ErrorAsync(value, rule => rule.Min(3)));
        Assert.Equal(expectedMax, await ErrorAsync(value, rule => rule.Max(3)));
    }

    [Theory]
    [InlineData("1.50")]
    [InlineData("0.00")]
    [InlineData("-3.14")]
    public async Task Decimal_WhenTheTextHasThePlaces_Passes(string value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.Decimal(2)));
    }

    [Theory]
    [InlineData("1.5")]
    [InlineData("1.500")]
    [InlineData("1")]
    [InlineData("abc")]
    public async Task Decimal_WhenTheTextHasOtherPlacesOrIsNoNumber_FailsWithThePlaces(string value)
    {
        Assert.Equal("validation.decimal(2)", await ErrorAsync(value, rule => rule.Decimal(2)));
    }

    [Theory]
    [MemberData(nameof(DecimalValues))]
    public async Task Decimal_WhenTheValueIsANumber_CountsItsScale(object value, string? expected)
    {
        Assert.Equal(expected, await ErrorAsync(value, rule => rule.Decimal(2)));
    }

    [Theory]
    [InlineData(5, null)]
    [InlineData("5", null)]
    [InlineData("5.0", "validation.decimal(0)")]
    public async Task Decimal_WhenNoPlacesAreRequired_PassesOnlyWholeNumbers(object value, string? expected)
    {
        Assert.Equal(expected, await ErrorAsync(value, rule => rule.Decimal(0)));
    }

    [Theory]
    [InlineData("0123")]
    [InlineData("1234")]
    [InlineData(1234)]
    [InlineData(1234L)]
    public async Task Digits_WhenTheValueHasExactlyTheDigits_Passes(object value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.Digits(4)));
    }

    [Theory]
    [InlineData("123")]
    [InlineData("12345")]
    [InlineData(123)]
    [InlineData("-123")]
    [InlineData(-123)]
    [InlineData("12.3")]
    [InlineData("1,234")]
    [InlineData("١٢٣٤")]
    [InlineData("abcd")]
    public async Task Digits_WhenTheValueIsNoRunOfThatManyAsciiDigits_FailsWithTheDigits(object value)
    {
        Assert.Equal("validation.digits(4)", await ErrorAsync(value, rule => rule.Digits(4)));
    }

    [Theory]
    [InlineData("12")]
    [InlineData("123")]
    [InlineData("0000")]
    public async Task DigitsBetween_WhenTheDigitCountIsInTheRange_Passes(string value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.DigitsBetween(2, 4)));
    }

    [Theory]
    [InlineData("1")]
    [InlineData("12345")]
    [InlineData("1a")]
    public async Task DigitsBetween_WhenTheDigitCountIsOutsideTheRange_FailsWithBothBounds(string value)
    {
        Assert.Equal("validation.digits.between(2, 4)", await ErrorAsync(value, rule => rule.DigitsBetween(2, 4)));
    }

    [Theory]
    [InlineData("123", null)]
    [InlineData("12345", null)]
    [InlineData("12", "validation.min.digits(3)")]
    [InlineData("1-2-3", "validation.min.digits(3)")]
    public async Task MinDigits_WhenValidated_RequiresAtLeastTheDigits(object value, string? expected)
    {
        Assert.Equal(expected, await ErrorAsync(value, rule => rule.MinDigits(3)));
    }

    [Theory]
    [InlineData("1", null)]
    [InlineData("123", null)]
    [InlineData("1234", "validation.max.digits(3)")]
    [InlineData("1.2", "validation.max.digits(3)")]
    public async Task MaxDigits_WhenValidated_AllowsAtMostTheDigits(object value, string? expected)
    {
        Assert.Equal(expected, await ErrorAsync(value, rule => rule.MaxDigits(3)));
    }

    [Theory]
    [InlineData(10)]
    [InlineData(0)]
    [InlineData(-15)]
    [InlineData(25.0)]
    [InlineData("25")]
    public async Task MultipleOf_WhenTheNumberIsAMultiple_Passes(object value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.MultipleOf(5)));
    }

    [Theory]
    [InlineData(7)]
    [InlineData(5.5)]
    [InlineData("abc")]
    [InlineData(true)]
    public async Task MultipleOf_WhenTheValueIsNoMultiple_FailsWithTheDivisor(object value)
    {
        Assert.Equal("validation.multiple-of(5)", await ErrorAsync(value, rule => rule.MultipleOf(5)));
    }

    [Fact]
    public async Task MultipleOf_WhenTheDivisorHasAFraction_ComparesExactly()
    {
        Assert.Null(await ErrorAsync(0.3m, rule => rule.MultipleOf(0.1m)));
        Assert.Null(await ErrorAsync("0.7", rule => rule.MultipleOf(0.1m)));
        Assert.Equal("validation.multiple-of(0.1)", await ErrorAsync(0.35m, rule => rule.MultipleOf(0.1m)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public async Task MultipleOf_WhenTheDivisorIsZero_FailsEveryValue(object value)
    {
        Assert.Equal("validation.multiple-of(0)", await ErrorAsync(value, rule => rule.MultipleOf(0)));
    }

    [Theory]
    [InlineData("Decimal", "1.50", "validation.decimal(2)")]
    [InlineData("Digits", "1234", "validation.digits(4)")]
    [InlineData("DigitsBetween", "123", "validation.digits.between(2, 4)")]
    [InlineData("MinDigits", "123", "validation.min.digits(3)")]
    [InlineData("MaxDigits", "123", "validation.max.digits(3)")]
    public async Task DigitTextRules_WhenAValidTextEndsWithANewline_FailWithTheirKey(string ruleName, string value, string expected)
    {
        Assert.Null(await ErrorAsync(value, NumberRuleNamed(ruleName)));
        Assert.Equal(expected, await ErrorAsync(value + "\n", NumberRuleNamed(ruleName)));
        Assert.Equal(expected, await ErrorAsync(value + "\r\n", NumberRuleNamed(ruleName)));
    }

    [Theory]
    [InlineData("Numeric", "validation.numeric")]
    [InlineData("Integer", "validation.integer")]
    [InlineData("Decimal", "validation.decimal(2)")]
    [InlineData("Digits", "validation.digits(4)")]
    [InlineData("DigitsBetween", "validation.digits.between(2, 4)")]
    [InlineData("MinDigits", "validation.min.digits(3)")]
    [InlineData("MaxDigits", "validation.max.digits(3)")]
    [InlineData("MultipleOf", "validation.multiple-of(5)")]
    public async Task NumberRules_WhenTheTextIsOnlyWhitespace_FailWithTheirKey(string ruleName, string expected)
    {
        Assert.Equal(expected, await ErrorAsync("   ", NumberRuleNamed(ruleName)));
    }

    [Theory]
    [InlineData("Numeric")]
    [InlineData("Integer")]
    [InlineData("Decimal")]
    [InlineData("Digits")]
    [InlineData("DigitsBetween")]
    [InlineData("MinDigits")]
    [InlineData("MaxDigits")]
    [InlineData("MultipleOf")]
    public async Task NumberRules_WhenTheValueIsNullOrEmpty_Pass(string ruleName)
    {
        Assert.Null(await ErrorAsync(null, NumberRuleNamed(ruleName)));
        Assert.Null(await ErrorAsync("", NumberRuleNamed(ruleName)));
        Assert.Null(await ErrorAsync(new List<int>(), NumberRuleNamed(ruleName)));
    }

    [Theory]
    [InlineData("12,5")]
    [InlineData(" 5")]
    [InlineData("5 ")]
    [InlineData("5\n")]
    [InlineData("5-")]
    public async Task NumberParsingRules_WhenTheTextIsNoPlainNumber_FailWithTheirKey(string value)
    {
        Assert.Equal("validation.numeric", await ErrorAsync(value, rule => rule.Numeric()));
        Assert.Equal("validation.integer", await ErrorAsync(value, rule => rule.Integer()));
        Assert.Equal("validation.multiple-of(5)", await ErrorAsync(value, rule => rule.MultipleOf(5)));
        Assert.Equal("validation.decimal(0)", await ErrorAsync(value, rule => rule.Decimal(0)));
    }

    [Fact]
    public async Task Decimal_WhenTheTextHasLeadingWhitespace_FailsWithThePlaces()
    {
        Assert.Equal("validation.decimal(1)", await ErrorAsync(" 1.5", rule => rule.Decimal(1)));
    }

    [Theory]
    [InlineData("-1.5")]
    [InlineData("+2")]
    public async Task NumberParsingRules_WhenTheTextHasASign_Pass(string value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.Numeric()));
        Assert.Null(await ErrorAsync(value, rule => rule.MultipleOf(0.5m)));
        Assert.Null(await ErrorAsync(value, rule => rule.Decimal(value.Contains('.') ? 1 : 0)));
    }

    [Theory]
    [InlineData("+2")]
    [InlineData("-7")]
    public async Task Integer_WhenTheTextHasASign_Passes(string value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.Integer()));
    }

    [Fact]
    public async Task TypeRules_WhenTheValueIsAnEmptySequence_Pass()
    {
        IEnumerable<int> lazy = new[] { 1 }.Where(number => number > 1);

        Assert.Null(await ErrorAsync(new HashSet<int>(), rule => rule.Numeric()));
        Assert.Null(await ErrorAsync(new HashSet<int>(), rule => rule.Integer()));
        Assert.Null(await ErrorAsync(lazy, rule => rule.Numeric()));
        Assert.Null(await ErrorAsync(lazy, rule => rule.Integer()));
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public async Task Numeric_WhenTheNumberIsNotFinite_FailsWithTheNumericKey(object value)
    {
        Assert.Equal("validation.numeric", await ErrorAsync(value, rule => rule.Numeric()));
    }

    [Fact]
    public async Task NumberRules_WhenADoubleHasAFraction_UseItsShortestValue()
    {
        Assert.Null(await ErrorAsync(1.15, rule => rule.Decimal(2)));
        Assert.Null(await ErrorAsync(0.1, rule => rule.Size(0.1m)));
        Assert.Null(await ErrorAsync(0.3, rule => rule.MultipleOf(0.1m)));
        Assert.Null(await ErrorAsync(0.3f, rule => rule.MultipleOf(0.1m)));
    }

    [Fact]
    public async Task Between_WhenTheMinimumExceedsTheMaximum_ThrowsArgumentOutOfRangeException()
    {
        ArgumentOutOfRangeException exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => ErrorAsync(3, rule => rule.Between(5, 1)));

        Assert.Equal("min", exception.ParamName);
    }

    [Theory]
    [InlineData("123", null)]
    [InlineData("1234", "validation.digits.between(3, 3)")]
    public async Task DigitsBetween_WhenTheBoundsAreEqual_RequiresExactlyThatCount(string value, string? expected)
    {
        Assert.Equal(expected, await ErrorAsync(value, rule => rule.DigitsBetween(3, 3)));
    }

    [Fact]
    public async Task DigitsBetween_WhenTheMinimumExceedsTheMaximum_ThrowsArgumentOutOfRangeException()
    {
        ArgumentOutOfRangeException exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => ErrorAsync("123", rule => rule.DigitsBetween(5, 1)));

        Assert.Equal("min", exception.ParamName);
    }

    [Fact]
    public async Task Min_WhenThePropertyIsATypedInteger_ComparesItsValue()
    {
        string? error = await RuleHarness.ErrorAsync(new Field<int> { Value = 2 }, request => request.Value, rule => rule.Min(3));

        Assert.Equal("validation.min.numeric(3)", error);
    }

    [Theory]
    [InlineData("12.5", null)]
    [InlineData("abc", "validation.numeric")]
    public async Task NumericAttribute_WhenValidated_ReportsLikeTheFluentRule(object value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new NumbersAttributeRequest { Numeric = value }, "numeric"));
    }

    [Theory]
    [InlineData(5L, null)]
    [InlineData(5.0, "validation.integer")]
    public async Task IntegerAttribute_WhenValidated_ReportsLikeTheFluentRule(object value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new NumbersAttributeRequest { Integer = value }, "integer"));
    }

    [Theory]
    [InlineData(3, null)]
    [InlineData(2, "validation.min.numeric(3)")]
    [InlineData("ab", "validation.min.string(3)")]
    public async Task MinAttribute_WhenValidated_ReportsLikeTheFluentRule(object value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new NumbersAttributeRequest { Min = value }, "min"));
    }

    [Theory]
    [InlineData(2.5, null)]
    [InlineData(2.4, "validation.min.numeric(2.5)")]
    public async Task MinAttribute_WhenTheMinimumHasAFraction_ReportsLikeTheFluentRule(object value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new NumbersAttributeRequest { MinFraction = value }, "minFraction"));
    }

    [Theory]
    [InlineData(3, null)]
    [InlineData(4, "validation.max.numeric(3)")]
    [InlineData("abcd", "validation.max.string(3)")]
    public async Task MaxAttribute_WhenValidated_ReportsLikeTheFluentRule(object value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new NumbersAttributeRequest { Max = value }, "max"));
    }

    [Theory]
    [InlineData(5, null)]
    [InlineData(6, "validation.between.numeric(1, 5)")]
    public async Task BetweenAttribute_WhenValidated_ReportsLikeTheFluentRule(object value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new NumbersAttributeRequest { Between = value }, "between"));
    }

    [Fact]
    public async Task BetweenAttribute_WhenTheValueIsACollection_ReportsLikeTheFluentRule()
    {
        NumbersAttributeRequest request = new() { Between = new List<int>(Enumerable.Range(0, 6)) };

        Assert.Equal("validation.between.array(1, 5)", await RuleHarness.FieldErrorAsync(request, "between"));
    }

    [Theory]
    [InlineData("abc", null)]
    [InlineData(4, "validation.size.numeric(3)")]
    public async Task SizeAttribute_WhenValidated_ReportsLikeTheFluentRule(object value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new NumbersAttributeRequest { Size = value }, "size"));
    }

    [Fact]
    public async Task SizeAttribute_WhenTheValueIsAFile_ReportsLikeTheFluentRule()
    {
        NumbersAttributeRequest request = new() { Size = Upload(3000) };

        Assert.Equal("validation.size.file(3)", await RuleHarness.FieldErrorAsync(request, "size"));
    }

    [Theory]
    [InlineData("1.50", null)]
    [InlineData("1.5", "validation.decimal(2)")]
    public async Task DecimalAttribute_WhenValidated_ReportsLikeTheFluentRule(object value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new NumbersAttributeRequest { Decimal = value }, "decimal"));
    }

    [Theory]
    [InlineData("0123", null)]
    [InlineData("123", "validation.digits(4)")]
    public async Task DigitsAttribute_WhenValidated_ReportsLikeTheFluentRule(object value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new NumbersAttributeRequest { Digits = value }, "digits"));
    }

    [Theory]
    [InlineData(1234, null)]
    [InlineData(12345, "validation.digits.between(2, 4)")]
    public async Task DigitsBetweenAttribute_WhenValidated_ReportsLikeTheFluentRule(object value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new NumbersAttributeRequest { DigitsBetween = value }, "digitsBetween"));
    }

    [Theory]
    [InlineData("123", null)]
    [InlineData("12", "validation.min.digits(3)")]
    public async Task MinDigitsAttribute_WhenValidated_ReportsLikeTheFluentRule(object value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new NumbersAttributeRequest { MinDigits = value }, "minDigits"));
    }

    [Theory]
    [InlineData("123", null)]
    [InlineData("1234", "validation.max.digits(3)")]
    public async Task MaxDigitsAttribute_WhenValidated_ReportsLikeTheFluentRule(object value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new NumbersAttributeRequest { MaxDigits = value }, "maxDigits"));
    }

    [Theory]
    [InlineData(1.5, null)]
    [InlineData("2.5", null)]
    [InlineData(0.75, "validation.multiple-of(0.5)")]
    public async Task MultipleOfAttribute_WhenValidated_ReportsLikeTheFluentRule(object value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new NumbersAttributeRequest { MultipleOf = value }, "multipleOf"));
    }

    [Theory]
    [InlineData(4, null)]
    [InlineData(3, "validation.greater-than.numeric(3)")]
    public async Task GreaterThanAttribute_WhenValidated_ReportsLikeTheFluentRule(object value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new NumbersAttributeRequest { GreaterThan = value }, "greaterThan"));
    }

    [Theory]
    [InlineData(3, null)]
    [InlineData("ab", "validation.greater-than-or-equal.string(3)")]
    public async Task GreaterThanOrEqualAttribute_WhenValidated_ReportsLikeTheFluentRule(object value, string? expected)
    {
        NumbersAttributeRequest request = new() { GreaterThanOrEqual = value };

        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(request, "greaterThanOrEqual"));
    }

    [Theory]
    [InlineData(2, null)]
    [InlineData(3, "validation.less-than.numeric(3)")]
    public async Task LessThanAttribute_WhenValidated_ReportsLikeTheFluentRule(object value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new NumbersAttributeRequest { LessThan = value }, "lessThan"));
    }

    [Theory]
    [InlineData(3, null)]
    [InlineData(3.01, "validation.less-than-or-equal.numeric(3)")]
    public async Task LessThanOrEqualAttribute_WhenValidated_ReportsLikeTheFluentRule(object value, string? expected)
    {
        NumbersAttributeRequest request = new() { LessThanOrEqual = value };

        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(request, "lessThanOrEqual"));
    }

    [Theory]
    [InlineData(0.3)]
    [InlineData(0.3f)]
    [InlineData("0.3")]
    public async Task MultipleOfAttribute_WhenTheDivisorIsATenth_KeepsTheLiteral(object value)
    {
        Assert.Null(await RuleHarness.FieldErrorAsync(new NumbersAttributeRequest { MultipleOfTenth = value }, "multipleOfTenth"));
    }

    [Fact]
    public async Task MultipleOfAttribute_WhenTheDivisorIsATenth_AcceptsADecimalAndReportsTheLiteral()
    {
        Assert.Null(await RuleHarness.FieldErrorAsync(new NumbersAttributeRequest { MultipleOfTenth = 0.3m }, "multipleOfTenth"));
        Assert.Equal(
            "validation.multiple-of(0.1)",
            await RuleHarness.FieldErrorAsync(new NumbersAttributeRequest { MultipleOfTenth = 0.35m }, "multipleOfTenth"));
    }

    [Fact]
    public async Task MinAttribute_WhenTheMinimumIsATenth_AcceptsTheSameDecimal()
    {
        Assert.Null(await RuleHarness.FieldErrorAsync(new NumbersAttributeRequest { MinTenth = 0.1m }, "minTenth"));
        Assert.Equal(
            "validation.min.numeric(0.1)",
            await RuleHarness.FieldErrorAsync(new NumbersAttributeRequest { MinTenth = 0.09m }, "minTenth")
        );
    }

    [Fact]
    public async Task BetweenAttribute_WhenTheBoundsAreTenths_AcceptsTheUpperDecimal()
    {
        Assert.Null(await RuleHarness.FieldErrorAsync(new NumbersAttributeRequest { BetweenTenths = 0.3m }, "betweenTenths"));
        Assert.Equal(
            "validation.between.numeric(0.1, 0.3)",
            await RuleHarness.FieldErrorAsync(new NumbersAttributeRequest { BetweenTenths = 0.31m }, "betweenTenths"));
    }

    [Fact]
    public async Task MinAttribute_WhenTheMinimumIsNaN_ThrowsOverflowExceptionOnTheFirstValidation()
    {
        await Assert.ThrowsAsync<OverflowException>(() => RuleHarness.ErrorsAsync(new NumbersNaNBoundRequest { Value = 1 }));
    }

    [Fact]
    public async Task BetweenAttribute_WhenTheMinimumExceedsTheMaximum_ThrowsOnTheFirstValidation()
    {
        ArgumentOutOfRangeException exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => RuleHarness.ErrorsAsync(new NumbersInvertedBetweenRequest { Value = 3 }));

        Assert.Equal("min", exception.ParamName);
    }

    [Fact]
    public async Task DigitsBetweenAttribute_WhenTheMinimumExceedsTheMaximum_ThrowsOnTheFirstValidation()
    {
        ArgumentOutOfRangeException exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => RuleHarness.ErrorsAsync(new NumbersInvertedDigitsBetweenRequest { Value = "123" }));

        Assert.Equal("min", exception.ParamName);
    }

    [Fact]
    public async Task NumberAttributes_WhenEveryValueIsNull_Pass()
    {
        Assert.Empty(await RuleHarness.ErrorsAsync(new NumbersAttributeRequest()));
    }

    private static Task<string?> ErrorAsync(object? value, Action<RuleBuilder<Field<object>, object?>> rules)
        => RuleHarness.ErrorAsync(new Field<object> { Value = value }, request => request.Value, rules);

    private static FormFile Upload(long bytes) => new(Stream.Null, 0, bytes, "file", "file.bin");

    private static Action<RuleBuilder<Field<object>, object?>> SizeRuleNamed(string ruleName) => ruleName switch
    {
        "Min" => rule => rule.Min(3),
        "Max" => rule => rule.Max(3),
        "Between" => rule => rule.Between(3, 5),
        "Size" => rule => rule.Size(3),
        "GreaterThan" => rule => rule.GreaterThan(3),
        "GreaterThanOrEqual" => rule => rule.GreaterThanOrEqual(3),
        "LessThan" => rule => rule.LessThan(3),
        "LessThanOrEqual" => rule => rule.LessThanOrEqual(3),
        _ => throw new ArgumentOutOfRangeException(nameof(ruleName), ruleName, "Unknown rule.")
    };

    private static Action<RuleBuilder<Field<object>, object?>> NumberRuleNamed(string ruleName) => ruleName switch
    {
        "Numeric" => rule => rule.Numeric(),
        "Integer" => rule => rule.Integer(),
        "Decimal" => rule => rule.Decimal(2),
        "Digits" => rule => rule.Digits(4),
        "DigitsBetween" => rule => rule.DigitsBetween(2, 4),
        "MinDigits" => rule => rule.MinDigits(3),
        "MaxDigits" => rule => rule.MaxDigits(3),
        "MultipleOf" => rule => rule.MultipleOf(5),
        _ => throw new ArgumentOutOfRangeException(nameof(ruleName), ruleName, "Unknown rule.")
    };
}
