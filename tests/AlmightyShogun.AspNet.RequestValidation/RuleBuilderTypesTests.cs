using System.Collections.ObjectModel;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class RuleBuilderTypesTests
{
    public static TheoryData<object> ListValues => new()
    {
        new[] { 1 },
        new List<int>(),
        new List<int> { 1 },
        new ReadOnlyCollection<int>([1]),
        new TypeReadOnlyList(1)
    };

    public static TheoryData<object> ArrayValues => new()
    {
        "",
        new[] { 1 },
        Array.Empty<int>(),
        new List<int> { 1 },
        new HashSet<int> { 1 },
        new Dictionary<string, int> { ["key"] = 1 }
    };

    public static TheoryData<object> ColorValues => new()
    {
        "",
        "Red",
        "Blue",
        "1",
        "4",
        2,
        2L,
        (byte)4,
        (short)1,
        (ushort)2,
        (sbyte)4,
        4U,
        1UL,
        TypeColor.Green,
        new List<int>()
    };

    public static TheoryData<object> NonListValues => new()
    {
        "text",
        5,
        new HashSet<int> { 1 },
        new Dictionary<string, int> { ["key"] = 1 },
        new Queue<int>([1]),
        new LinkedList<int>([1])
    };

    public static TheoryData<object> NonColorValues => new()
    {
        "red",
        "Purple",
        "3",
        "0",
        "Red, Green",
        3,
        0,
        -1,
        ulong.MaxValue,
        true,
        1.0,
        1.0f,
        1m,
        'a',
        TypeShape.Circle,
        (TypeColor)3,
        new List<int> { 1 }
    };

    public static TheoryData<object> NonStringValues => new()
    {
        0,
        false,
        'c',
        Array.Empty<int>(),
        new HashSet<int>(),
        new List<string> { "text" }
    };

    public static TheoryData<object> StringValues => new() { "", "text" };

    public static TheoryData<object> NonArrayValues => new() { "text", 5, true, new object() };

    public static TheoryData<object> BooleanValues => new() { "", true, false, "true", "FALSE", "True", new List<int>() };

    public static TheoryData<object> NonBooleanValues => new() { "1", "0", "yes", "on", 1, 0, new List<int> { 1 }, FileUpload.Empty() };

    [Theory]
    [InlineData("string")]
    [InlineData("array")]
    [InlineData("list")]
    [InlineData("boolean")]
    [InlineData("enum")]
    public async Task Rules_WhenTheValueIsNull_Pass(string ruleName)
    {
        Assert.Null(await ErrorAsync(null, TypeRule(ruleName)));
    }

    // An empty sequence that is no non-generic ICollection (a set, a lazy iterator) counts as empty, like an empty array.
    [Theory]
    [InlineData("list", "set")]
    [InlineData("list", "lazy")]
    [InlineData("enum", "set")]
    [InlineData("enum", "lazy")]
    [InlineData("boolean", "set")]
    [InlineData("boolean", "lazy")]
    public async Task Rules_WhenTheValueIsAnEmptySequence_PassAsEmpty(string ruleName, string sequenceKind)
    {
        Assert.Null(await ErrorAsync(EmptySequence(sequenceKind), TypeRule(ruleName)));
    }

    [Fact]
    public async Task List_WhenTheValueIsANonEmptyLazySequence_Fails()
    {
        Assert.Equal("validation.list", await ErrorAsync(Sequence(1, 2), rule => rule.List()));
    }

    [Fact]
    public async Task EnumOfT_WhenTheValueIsANonEmptySet_Fails()
    {
        Assert.Equal("validation.enum(value)", await ErrorAsync(new HashSet<int> { 1 }, rule => rule.Enum<TypeColor>()));
    }

    [Theory]
    [MemberData(nameof(StringValues))]
    public async Task String_WhenTheValueIsAStringOrNull_Passes(object? value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.String()));
    }

    [Theory]
    [MemberData(nameof(NonStringValues))]
    public async Task String_WhenTheValueIsNotAString_FailsEvenWhenEmpty(object value)
    {
        Assert.Equal("validation.string", await ErrorAsync(value, rule => rule.String()));
    }

    [Fact]
    public async Task String_WhenTheValueIsTheDefaultOfAValueType_Fails()
    {
        Field<int> request = new() { Value = 0 };

        Assert.Equal("validation.string", await RuleHarness.ErrorAsync(request, request => request.Value, rule => rule.String()));
    }

    [Theory]
    [MemberData(nameof(ArrayValues))]
    public async Task Array_WhenTheValueIsEmptyOrAnEnumerableOtherThanAString_Passes(object? value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.Array()));
    }

    [Theory]
    [MemberData(nameof(NonArrayValues))]
    public async Task Array_WhenTheValueIsNotAnEnumerableOrIsAString_Fails(object value)
    {
        Assert.Equal("validation.array", await ErrorAsync(value, rule => rule.Array()));
    }

    [Theory]
    [MemberData(nameof(ListValues))]
    public async Task List_WhenTheValueIsEmptyOrListLike_Passes(object? value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.List()));
    }

    [Theory]
    [MemberData(nameof(NonListValues))]
    public async Task List_WhenTheValueIsNotAnArrayOrList_Fails(object value)
    {
        Assert.Equal("validation.list", await ErrorAsync(value, rule => rule.List()));
    }

    [Theory]
    [MemberData(nameof(BooleanValues))]
    public async Task Boolean_WhenTheValueIsABooleanOrBooleanTextOrEmpty_Passes(object? value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.Boolean()));
    }

    [Theory]
    [InlineData(" true")]
    [InlineData("true ")]
    [InlineData("true\n")]
    [InlineData("\tfalse")]
    [InlineData("\r\nFALSE")]
    [InlineData("1 ")]
    public async Task Boolean_WhenTheTextHasSurroundingWhiteSpace_Fails(string value)
    {
        Assert.Equal("validation.boolean", await ErrorAsync(value, rule => rule.Boolean()));
    }

    [Theory]
    [MemberData(nameof(NonBooleanValues))]
    public async Task Boolean_WhenTheValueIsNotABoolean_Fails(object value)
    {
        Assert.Equal("validation.boolean", await ErrorAsync(value, rule => rule.Boolean()));
    }

    [Theory]
    [InlineData(TypeColor.Red)]
    [InlineData(TypeColor.Blue)]
    public async Task Enum_WhenTheEnumPropertyHoldsADefinedValue_Passes(TypeColor color)
    {
        Field<TypeColor> request = new() { Value = color };

        Assert.Null(await RuleHarness.ErrorAsync(request, request => request.Value, rule => rule.Enum()));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(8)]
    public async Task Enum_WhenTheEnumPropertyHoldsAnUndefinedValue_FailsWithTheFieldName(int color)
    {
        Field<TypeColor> request = new() { Value = (TypeColor)color };

        Assert.Equal("validation.enum(value)", await RuleHarness.ErrorAsync(request, request => request.Value, rule => rule.Enum()));
    }

    [Fact]
    public async Task Enum_WhenTheNullableEnumPropertyIsNull_Passes()
    {
        Field<TypeColor?> request = new() { Value = null };

        Assert.Null(await RuleHarness.ErrorAsync(request, request => request.Value, rule => rule.Enum()));
    }

    [Theory]
    [InlineData(TypeColor.Green, null)]
    [InlineData((TypeColor)3, "validation.enum(value)")]
    public async Task Enum_WhenThePropertyIsANullableEnum_ValidatesAgainstTheUnderlyingEnum(TypeColor color, string? expected)
    {
        Field<TypeColor?> request = new() { Value = color };

        Assert.Equal(expected, await RuleHarness.ErrorAsync(request, request => request.Value, rule => rule.Enum()));
    }

    [Theory]
    [MemberData(nameof(ColorValues))]
    public async Task EnumOfT_WhenTheValueNamesADefinedMember_Passes(object? value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.Enum<TypeColor>()));
    }

    [Theory]
    [MemberData(nameof(NonColorValues))]
    public async Task EnumOfT_WhenTheValueIsUndefinedOrNotConvertible_Fails(object value)
    {
        Assert.Equal("validation.enum(value)", await ErrorAsync(value, rule => rule.Enum<TypeColor>()));
    }

    [Theory]
    [InlineData(200, null)]
    [InlineData(1L, null)]
    [InlineData(300, "validation.enum(value)")]
    [InlineData(-1, "validation.enum(value)")]
    [InlineData(2, "validation.enum(value)")]
    public async Task EnumOfT_WhenTheEnumHasAByteUnderlyingType_RejectsValuesOutsideItsRange(object value, string? expected)
    {
        Assert.Equal(expected, await ErrorAsync(value, rule => rule.Enum<TypeLevel>()));
    }

    [Theory]
    [InlineData(4, null)]
    [InlineData(5, "validation.enum(value)")]
    public async Task EnumOfT_WhenThePropertyIsAnInteger_ValidatesTheNumber(int value, string? expected)
    {
        Field<int> request = new() { Value = value };

        Assert.Equal(expected, await RuleHarness.ErrorAsync(request, request => request.Value, rule => rule.Enum<TypeColor>()));
    }

    [Theory]
    [InlineData("Green", null)]
    [InlineData(2, null)]
    [InlineData("Purple", "validation.enum(value)")]
    [InlineData(3, "validation.enum(value)")]
    public async Task EnumType_WhenGivenAnEnumType_ValidatesAgainstIt(object value, string? expected)
    {
        Assert.Equal(expected, await ErrorAsync(value, rule => rule.Enum(typeof(TypeColor))));
    }

    [Theory]
    [InlineData(1, null)]
    [InlineData(3, "validation.enum(value)")]
    public async Task EnumType_WhenGivenANullableEnumType_ValidatesAgainstTheUnderlyingEnum(object value, string? expected)
    {
        Assert.Equal(expected, await ErrorAsync(value, rule => rule.Enum(typeof(TypeColor?))));
    }

    [Theory]
    [InlineData("Red")]
    [InlineData(1)]
    public async Task EnumType_WhenTheTypeIsNotAnEnum_FailsEveryNonEmptyValue(object value)
    {
        Assert.Equal("validation.enum(value)", await ErrorAsync(value, rule => rule.Enum(typeof(string))));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task EnumType_WhenTheTypeIsNotAnEnumAndTheValueIsEmpty_Passes(string? value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.Enum(typeof(string))));
    }

    [Fact]
    public async Task Enum_WhenThePropertyTypeIsNotAnEnum_FailsEveryNonEmptyValue()
    {
        Field<string> request = new() { Value = "Red" };

        Assert.Equal("validation.enum(value)", await RuleHarness.ErrorAsync(request, request => request.Value, rule => rule.Enum()));
    }

    [Fact]
    public async Task Attributes_WhenEveryValueHasTheRightType_ReportNoErrors()
    {
        TypeAttributeRequest request = new()
        {
            Text = "text",
            Flag = "false",
            Items = new HashSet<int> { 1 },
            Values = new List<int> { 1 },
            Color = TypeColor.Blue,
            ColorName = "Green",
            NotAnEnum = null,
            ColorValue = 4
        };

        Assert.Empty(await RuleHarness.ErrorsAsync(request));
    }

    [Fact]
    public async Task StringAttribute_WhenTheValueIsNotAString_FailsLikeTheFluentRule()
    {
        Assert.Equal("validation.string", await RuleHarness.FieldErrorAsync(new TypeAttributeRequest { Text = 5 }, "text"));
    }

    [Fact]
    public async Task BooleanAttribute_WhenTheValueIsNotABoolean_FailsLikeTheFluentRule()
    {
        Assert.Equal("validation.boolean", await RuleHarness.FieldErrorAsync(new TypeAttributeRequest { Flag = "yes" }, "flag"));
    }

    [Fact]
    public async Task ArrayAttribute_WhenTheValueIsAString_FailsLikeTheFluentRule()
    {
        Assert.Equal("validation.array", await RuleHarness.FieldErrorAsync(new TypeAttributeRequest { Items = "text" }, "items"));
    }

    [Fact]
    public async Task ListAttribute_WhenTheValueIsASet_FailsLikeTheFluentRule()
    {
        TypeAttributeRequest request = new() { Values = new HashSet<int> { 1 } };

        Assert.Equal("validation.list", await RuleHarness.FieldErrorAsync(request, "values"));
    }

    [Fact]
    public async Task EnumAttribute_WhenWithoutATypeOnAnEnumProperty_UsesThePropertyType()
    {
        TypeAttributeRequest request = new() { Color = (TypeColor)3 };

        Assert.Equal("validation.enum(color)", await RuleHarness.FieldErrorAsync(request, "color"));
    }

    [Fact]
    public async Task EnumAttribute_WhenWithoutATypeOnANonEnumProperty_FailsEveryNonEmptyValue()
    {
        TypeAttributeRequest request = new() { NotAnEnum = "Red" };

        Assert.Equal("validation.enum(notAnEnum)", await RuleHarness.FieldErrorAsync(request, "notAnEnum"));
    }

    [Theory]
    [InlineData(1, null)]
    [InlineData("Blue", null)]
    [InlineData(3, "validation.enum(colorValue)")]
    public async Task EnumAttribute_WhenGivenAType_ValidatesAgainstIt(object value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new TypeAttributeRequest { ColorValue = value }, "colorValue"));
    }

    [Theory]
    [InlineData("Red", null)]
    [InlineData("red", "validation.enum(colorName)")]
    public async Task EnumAttributeOfT_WhenTheValueIsText_MatchesMemberNamesCaseSensitively(string value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new TypeAttributeRequest { ColorName = value }, "colorName"));
    }

    private static Action<RuleBuilder<Field<object>, object?>> TypeRule(string ruleName) => ruleName switch
    {
        "string" => rule => rule.String(),
        "array" => rule => rule.Array(),
        "list" => rule => rule.List(),
        "boolean" => rule => rule.Boolean(),
        _ => rule => rule.Enum<TypeColor>()
    };

    private static object EmptySequence(string sequenceKind) => sequenceKind is "set" ? new HashSet<int>() : Sequence();

    private static IEnumerable<int> Sequence(params int[] items)
    {
        foreach (int item in items)
        {
            yield return item;
        }
    }

    private static Task<string?> ErrorAsync(object? value, Action<RuleBuilder<Field<object>, object?>> rules)
        => RuleHarness.ErrorAsync(new Field<object> { Value = value }, request => request.Value, rules);
}
