using System.Reflection;
using System.Globalization;

namespace AlmightyShogun.ConsoleCommands.Tests;

public sealed class CommandArgumentBinderTests
{
    public static TheoryData<Type, string, object> NonConstantValues => new()
    {
        { typeof(decimal), "1.5", 1.5m },
        { typeof(decimal?), "-2.25", -2.25m },
        { typeof(decimal), "1e3", 1000m },
        { typeof(DateTime), "2024-02-29T13:45:00", new DateTime(2024, 2, 29, 13, 45, 0) },
        { typeof(DateTimeOffset), "2024-02-29T13:45:00+01:00", new DateTimeOffset(2024, 2, 29, 13, 45, 0, TimeSpan.FromHours(1)) },
        { typeof(DateOnly), "2024-02-29", new DateOnly(2024, 2, 29) },
        { typeof(TimeSpan), "01:30:00", TimeSpan.FromMinutes(90) },
        { typeof(Guid), "4f1c2a8e-0b7d-4c55-9e3a-6d2f1b0c9a71", Guid.Parse("4f1c2a8e-0b7d-4c55-9e3a-6d2f1b0c9a71") },
        { typeof(Guid?), "4f1c2a8e-0b7d-4c55-9e3a-6d2f1b0c9a71", Guid.Parse("4f1c2a8e-0b7d-4c55-9e3a-6d2f1b0c9a71") },
        { typeof(Uri), "https://example.com/path", new Uri("https://example.com/path") },
        { typeof(Version), "1.2.3", new Version(1, 2, 3) }
    };

    [Theory]
    [InlineData(typeof(string), "text", "text")]
    [InlineData(typeof(object), "text", "text")]
    [InlineData(typeof(char), "x", 'x')]
    [InlineData(typeof(bool), "true", true)]
    [InlineData(typeof(bool), "FALSE", false)]
    [InlineData(typeof(bool?), "True", true)]
    [InlineData(typeof(sbyte), "-8", (sbyte)-8)]
    [InlineData(typeof(byte), "255", (byte)255)]
    [InlineData(typeof(short), "-300", (short)-300)]
    [InlineData(typeof(ushort), "65535", (ushort)65535)]
    [InlineData(typeof(int), "-42", -42)]
    [InlineData(typeof(int?), "7", 7)]
    [InlineData(typeof(uint), "42", 42u)]
    [InlineData(typeof(long), "-9000000000", -9000000000L)]
    [InlineData(typeof(ulong), "18446744073709551615", ulong.MaxValue)]
    [InlineData(typeof(float), "1.5", 1.5f)]
    [InlineData(typeof(double), "-2.25", -2.25)]
    [InlineData(typeof(double), "1e3", 1000.0)]
    public void TryBind_WhenTheArgumentFitsAConstantType_BindsTheConvertedValue(Type type, string argument, object expected)
    {
        AssertBinds(type, argument, expected);
    }

    [Theory]
    [MemberData(nameof(NonConstantValues))]
    public void TryBind_WhenTheArgumentFitsAParsedType_BindsTheConvertedValue(Type type, string argument, object expected)
    {
        AssertBinds(type, argument, expected);
    }

    [Fact]
    public void TryBind_WhenTheCurrentCultureUsesADecimalComma_StillParsesTheInvariantDecimalPoint()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("nl-NL");

            AssertBinds(typeof(double), "1.5", 1.5);
            AssertBinds(typeof(decimal), "1.5", 1.5m);
            AssertRefused(typeof(double), "1,5");
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Theory]
    [InlineData(typeof(sbyte), "1,5")]
    [InlineData(typeof(sbyte), "1,000")]
    [InlineData(typeof(byte), "1,5")]
    [InlineData(typeof(byte), "1,000")]
    [InlineData(typeof(short), "1,5")]
    [InlineData(typeof(short), "1,000")]
    [InlineData(typeof(ushort), "1,5")]
    [InlineData(typeof(ushort), "1,000")]
    [InlineData(typeof(int), "1,5")]
    [InlineData(typeof(int), "1,000")]
    [InlineData(typeof(uint), "1,5")]
    [InlineData(typeof(uint), "1,000")]
    [InlineData(typeof(long), "1,5")]
    [InlineData(typeof(long), "1,000")]
    [InlineData(typeof(ulong), "1,5")]
    [InlineData(typeof(ulong), "1,000")]
    [InlineData(typeof(float), "1,5")]
    [InlineData(typeof(float), "1,000")]
    [InlineData(typeof(double), "1,5")]
    [InlineData(typeof(double), "1,000")]
    [InlineData(typeof(decimal), "1,5")]
    [InlineData(typeof(decimal), "1,000")]
    [InlineData(typeof(int?), "1,000")]
    public void TryBind_WhenANumberHasAGroupSeparatorOrDecimalComma_RefusesIt(Type type, string argument)
    {
        AssertRefused(type, argument);
    }

    [Theory]
    [InlineData(typeof(int), "1.5")]
    [InlineData(typeof(long), "1e3")]
    [InlineData(typeof(int), "")]
    [InlineData(typeof(int), "ten")]
    [InlineData(typeof(double), "abc")]
    [InlineData(typeof(char), "ab")]
    [InlineData(typeof(bool), "yes")]
    [InlineData(typeof(bool), "1")]
    [InlineData(typeof(Guid), "not-a-guid")]
    [InlineData(typeof(DateTime), "yesterday")]
    [InlineData(typeof(TimeSpan), "soon")]
    public void TryBind_WhenTheArgumentIsNotAValueOfTheType_RefusesIt(Type type, string argument)
    {
        AssertRefused(type, argument);
    }

    [Theory]
    [InlineData(typeof(sbyte), "128")]
    [InlineData(typeof(byte), "256")]
    [InlineData(typeof(byte), "-1")]
    [InlineData(typeof(short), "32768")]
    [InlineData(typeof(ushort), "-1")]
    [InlineData(typeof(int), "2147483648")]
    [InlineData(typeof(uint), "-1")]
    [InlineData(typeof(long), "9223372036854775808")]
    [InlineData(typeof(ulong), "-1")]
    [InlineData(typeof(decimal), "1e29")]
    [InlineData(typeof(float), "1e39")]
    [InlineData(typeof(float), "-1e39")]
    [InlineData(typeof(float?), "3.5e38")]
    [InlineData(typeof(double), "1e309")]
    [InlineData(typeof(double), "-1e309")]
    [InlineData(typeof(double?), "2e308")]
    public void TryBind_WhenTheNumberOverflowsTheType_RefusesIt(Type type, string argument)
    {
        AssertRefused(type, argument);
    }

    [Theory]
    [InlineData(typeof(float), "Infinity", float.PositiveInfinity)]
    [InlineData(typeof(float), "-infinity", float.NegativeInfinity)]
    [InlineData(typeof(float), "NaN", float.NaN)]
    [InlineData(typeof(double), "Infinity", double.PositiveInfinity)]
    [InlineData(typeof(double), "-Infinity", double.NegativeInfinity)]
    [InlineData(typeof(double?), "nan", double.NaN)]
    public void TryBind_WhenTheArgumentIsAnExplicitInfinityOrNaN_BindsIt(Type type, string argument, object expected)
    {
        AssertBinds(type, argument, expected);
    }

    [Theory]
    [InlineData(typeof(Color), "Green", Color.Green)]
    [InlineData(typeof(Color), "gREEN", Color.Green)]
    [InlineData(typeof(Color), "1", Color.Red)]
    [InlineData(typeof(Color?), "red", Color.Red)]
    [InlineData(typeof(Access), "Write", Access.Write)]
    [InlineData(typeof(Access), "Read,Write", Access.Read | Access.Write)]
    [InlineData(typeof(Access), "write, read", Access.Read | Access.Write)]
    [InlineData(typeof(Access), "3", Access.Read | Access.Write)]
    [InlineData(typeof(Toggles), "0", Toggles.None)]
    [InlineData(typeof(Toggles), "None", Toggles.None)]
    [InlineData(typeof(Toggles), "Sound,Music", Toggles.Sound | Toggles.Music)]
    [InlineData(typeof(SignedFlags), "Low,High", SignedFlags.Low | SignedFlags.High)]
    public void TryBind_WhenTheArgumentNamesDefinedEnumValues_BindsThem(Type type, string argument, object expected)
    {
        AssertBinds(type, argument, expected);
    }

    [Theory]
    [InlineData(typeof(Color), "Blue")]
    [InlineData(typeof(Color), "0")]
    [InlineData(typeof(Color), "3")]
    [InlineData(typeof(Color), "-1")]
    [InlineData(typeof(Color), "Red,Green")]
    [InlineData(typeof(Access), "0")]
    [InlineData(typeof(Access), "4")]
    [InlineData(typeof(Access), "7")]
    [InlineData(typeof(Access), "Read,Execute")]
    [InlineData(typeof(Toggles), "4")]
    [InlineData(typeof(SignedFlags), "2")]
    [InlineData(typeof(Color?), "Blue")]
    public void TryBind_WhenTheEnumValueIsUndefinedOrHasUndefinedBits_RefusesIt(Type type, string argument)
    {
        AssertRefused(type, argument);
    }

    [Fact]
    public void TryBind_WhenOptionalArgumentsAreMissing_UsesTheDefaults()
    {
        bool bound = CommandArgumentBinder.TryBind(BinderSignatures.Of(nameof(BinderSignatures.Optional)), ["3"], out object?[] values, out _);

        Assert.True(bound);
        Assert.Equal(new object?[] { 3, 5, null }, values);
    }

    [Theory]
    [InlineData(new string[0], null)]
    [InlineData(new[] { "4" }, 4)]
    public void TryBind_WhenANullableParameterIsOptional_BindsTheArgumentOrNull(string[] arguments, int? expected)
    {
        bool bound = CommandArgumentBinder.TryBind(BinderSignatures.Of(nameof(BinderSignatures.NullableOptional)), arguments, out object?[] values, out _);

        Assert.True(bound);
        Assert.Equal(new object?[] { expected }, values);
    }

    [Theory]
    [InlineData(new[] { "a" }, new int[0])]
    [InlineData(new[] { "a", "1" }, new[] { 1 })]
    [InlineData(new[] { "a", "1", "-2", "3" }, new[] { 1, -2, 3 })]
    public void TryBind_WhenTheLastParameterIsParams_CollectsTheRemainingArguments(string[] arguments, int[] expected)
    {
        bool bound = CommandArgumentBinder.TryBind(BinderSignatures.Of(nameof(BinderSignatures.Tail)), arguments, out object?[] values, out _);

        Assert.True(bound);
        Assert.Equal("a", values[0]);
        Assert.Equal(expected, Assert.IsType<int[]>(values[1]));
    }

    [Fact]
    public void TryBind_WhenTheParamsElementTypeIsNullable_BindsAnArrayOfTheNullableType()
    {
        bool bound = CommandArgumentBinder.TryBind(BinderSignatures.Of(nameof(BinderSignatures.NullableTail)), ["1", "2"], out object?[] values, out _);

        Assert.True(bound);
        Assert.Equal(new int?[] { 1, 2 }, Assert.IsType<int?[]>(values[0]));
    }

    [Theory]
    [InlineData(new[] { "1" }, 2, new string[0])]
    [InlineData(new[] { "1", "3" }, 3, new string[0])]
    [InlineData(new[] { "1", "3", "x", "y" }, 3, new[] { "x", "y" })]
    public void TryBind_WhenAnOptionalParameterPrecedesParams_FillsTheOptionalOneFirst(string[] arguments, int fallback, string[] rest)
    {
        bool bound = CommandArgumentBinder.TryBind(BinderSignatures.Of(nameof(BinderSignatures.OptionalThenTail)), arguments, out object?[] values, out _);

        Assert.True(bound);
        Assert.Equal(1, values[0]);
        Assert.Equal(fallback, values[1]);
        Assert.Equal(rest, Assert.IsType<string[]>(values[2]));
    }

    [Fact]
    public void TryBind_WhenThereAreMoreArgumentsThanParameters_BindsOnlyTheDeclaredOnes()
    {
        bool bound = CommandArgumentBinder.TryBind(BinderSignatures.Of(nameof(BinderSignatures.Pair)), ["1", "a", "extra"], out object?[] values, out _);

        Assert.True(bound);
        Assert.Equal(new object?[] { 1, "a" }, values);
    }

    [Fact]
    public void TryBind_WhenAnArgumentCannotBeConverted_ReportsTheParameterAndItsType()
    {
        bool bound = CommandArgumentBinder.TryBind(
            BinderSignatures.Of(nameof(BinderSignatures.Pair)),
            ["x", "a"],
            out object?[] values,
            out ArgumentBindingFailure? failure
        );

        Assert.False(bound);
        Assert.Empty(values);
        Assert.Equal(new ArgumentBindingFailure("number", typeof(int)), failure);
    }

    [Fact]
    public void TryBind_WhenANullableArgumentCannotBeConverted_ReportsTheUnderlyingType()
    {
        bool bound = CommandArgumentBinder.TryBind(BinderSignatures.OneOf(typeof(int?)), ["x"], out _, out ArgumentBindingFailure? failure);

        Assert.False(bound);
        Assert.Equal(new ArgumentBindingFailure("value", typeof(int)), failure);
    }

    [Theory]
    [InlineData(nameof(BinderSignatures.Tail), new[] { "a", "1", "x" }, "rest")]
    [InlineData(nameof(BinderSignatures.NullableTail), new[] { "1", "x" }, "values")]
    public void TryBind_WhenAParamsElementCannotBeConverted_ReportsTheParamsParameterAndItsElementType(
        string methodName,
        string[] arguments,
        string parameterName
    )
    {
        bool bound = CommandArgumentBinder.TryBind(BinderSignatures.Of(methodName), arguments, out object?[] values, out ArgumentBindingFailure? failure);

        Assert.False(bound);
        Assert.Empty(values);
        Assert.Equal(new ArgumentBindingFailure(parameterName, typeof(int)), failure);
    }

    [Theory]
    [InlineData(nameof(BinderSignatures.Empty), 0, false, true)]
    [InlineData(nameof(BinderSignatures.Empty), 1, false, false)]
    [InlineData(nameof(BinderSignatures.Empty), 1, true, true)]
    [InlineData(nameof(BinderSignatures.Pair), 1, false, false)]
    [InlineData(nameof(BinderSignatures.Pair), 2, false, true)]
    [InlineData(nameof(BinderSignatures.Pair), 3, false, false)]
    [InlineData(nameof(BinderSignatures.Pair), 3, true, true)]
    [InlineData(nameof(BinderSignatures.Pair), 1, true, false)]
    [InlineData(nameof(BinderSignatures.Optional), 0, false, false)]
    [InlineData(nameof(BinderSignatures.Optional), 1, false, true)]
    [InlineData(nameof(BinderSignatures.Optional), 3, false, true)]
    [InlineData(nameof(BinderSignatures.Optional), 4, false, false)]
    [InlineData(nameof(BinderSignatures.Tail), 0, false, false)]
    [InlineData(nameof(BinderSignatures.Tail), 0, true, false)]
    [InlineData(nameof(BinderSignatures.Tail), 1, false, true)]
    [InlineData(nameof(BinderSignatures.Tail), 20, false, true)]
    [InlineData(nameof(BinderSignatures.NullableTail), 0, false, true)]
    [InlineData(nameof(BinderSignatures.OptionalThenTail), 0, false, false)]
    [InlineData(nameof(BinderSignatures.OptionalThenTail), 1, false, true)]
    public void IsArgumentCountValid_WhenGivenACount_AcceptsOnlyCountsTheParametersCanTake(
        string methodName,
        int argumentCount,
        bool ignoreExtraArguments,
        bool expected
    )
    {
        Assert.Equal(expected, CommandArgumentBinder.IsArgumentCountValid(BinderSignatures.Of(methodName), argumentCount, ignoreExtraArguments));
    }

    [Theory]
    [InlineData(nameof(BinderSignatures.Empty), 0)]
    [InlineData(nameof(BinderSignatures.Pair), 2)]
    [InlineData(nameof(BinderSignatures.Optional), 1)]
    [InlineData(nameof(BinderSignatures.Tail), 1)]
    [InlineData(nameof(BinderSignatures.NullableTail), 0)]
    [InlineData(nameof(BinderSignatures.OptionalThenTail), 1)]
    public void GetMinimumArgumentCount_WhenGivenParameters_CountsTheRequiredOnes(string methodName, int expected)
    {
        Assert.Equal(expected, CommandArgumentBinder.GetMinimumArgumentCount(BinderSignatures.Of(methodName)));
    }

    [Theory]
    [InlineData(nameof(BinderSignatures.Empty), false)]
    [InlineData(nameof(BinderSignatures.Pair), false)]
    [InlineData(nameof(BinderSignatures.Tail), true)]
    [InlineData(nameof(BinderSignatures.OptionalThenTail), true)]
    [InlineData(nameof(BinderSignatures.EnumerableTail), false)]
    public void HasVariadicTail_WhenGivenParameters_DetectsATrailingParamsArray(string methodName, bool expected)
    {
        Assert.Equal(expected, CommandArgumentBinder.HasVariadicTail(BinderSignatures.Of(methodName)));
    }

    [Theory]
    [InlineData(typeof(string))]
    [InlineData(typeof(object))]
    [InlineData(typeof(char))]
    [InlineData(typeof(bool))]
    [InlineData(typeof(int))]
    [InlineData(typeof(int?))]
    [InlineData(typeof(decimal))]
    [InlineData(typeof(DateTime))]
    [InlineData(typeof(DateTimeOffset))]
    [InlineData(typeof(TimeSpan))]
    [InlineData(typeof(Guid))]
    [InlineData(typeof(Uri))]
    [InlineData(typeof(Version))]
    [InlineData(typeof(Color))]
    [InlineData(typeof(Color?))]
    [InlineData(typeof(Access))]
    public void CanBind_WhenTheTypeIsConvertibleFromAString_ReturnsTrue(Type type)
    {
        Assert.True(CommandArgumentBinder.CanBind(BinderSignatures.OneOf(type)[0]));
    }

    [Theory]
    [InlineData(nameof(BinderSignatures.Tail), 1)]
    [InlineData(nameof(BinderSignatures.NullableTail), 0)]
    public void CanBind_WhenAParamsArrayHasAConvertibleElementType_ReturnsTrue(string methodName, int index)
    {
        Assert.True(CommandArgumentBinder.CanBind(BinderSignatures.Of(methodName)[index]));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void CanBind_WhenTheTypeCannotBeConvertedFromAString_ReturnsFalse(int index)
    {
        Assert.False(CommandArgumentBinder.CanBind(BinderSignatures.Of(nameof(BinderSignatures.Unbindable))[index]));
    }

    [Fact]
    public void CanBind_WhenTheParamsCollectionIsNotAnArray_ReturnsFalse()
    {
        Assert.False(CommandArgumentBinder.CanBind(BinderSignatures.Of(nameof(BinderSignatures.EnumerableTail))[0]));
    }

    private static void AssertBinds(Type type, string argument, object expected)
    {
        ParameterInfo[] parameters = BinderSignatures.OneOf(type);

        bool bound = CommandArgumentBinder.TryBind(parameters, [argument], out object?[] values, out ArgumentBindingFailure? failure);

        Assert.True(bound, $"'{argument}' did not bind to {type.Name}.");
        Assert.Null(failure);
        Assert.Equal(expected, Assert.Single(values));
        Assert.IsType(expected.GetType(), values[0]);
        Assert.True(CommandArgumentBinder.CanBind(parameters[0]), $"CanBind refuses {type.Name}, which TryBind converts.");
    }

    private static void AssertRefused(Type type, string argument)
    {
        bool bound = CommandArgumentBinder.TryBind(BinderSignatures.OneOf(type), [argument], out object?[] values, out ArgumentBindingFailure? failure);

        Assert.False(bound, $"'{argument}' bound to {type.Name} as '{(values.Length > 0 ? values[0] : null)}'.");
        Assert.NotNull(failure);
        Assert.Equal(Nullable.GetUnderlyingType(type) ?? type, failure.ExpectedType);
    }
}
