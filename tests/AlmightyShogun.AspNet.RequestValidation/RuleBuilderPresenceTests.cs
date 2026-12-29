namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class RuleBuilderPresenceTests
{
    [Theory]
    [InlineData("a")]
    [InlineData(" a ")]
    public async Task Required_WhenTextHasANonWhitespaceCharacter_Passes(string value)
    {
        string? error = await RuleHarness.ErrorAsync(
            new Field<string> { Value = value },
            request => request.Value,
            rule => rule.Required()
        );

        Assert.Null(error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t")]
    public async Task Required_WhenTextIsNullEmptyOrBlank_ReportsRequired(string? value)
    {
        string? error = await RuleHarness.ErrorAsync(
            new Field<string> { Value = value },
            request => request.Value,
            rule => rule.Required()
        );

        Assert.Equal("validation.required", error);
    }

    [Theory]
    [MemberData(nameof(PresenceValues.Empty), MemberType = typeof(PresenceValues))]
    public async Task Required_WhenCollectionOrFileIsEmpty_ReportsRequired(object value)
    {
        string? error = await RuleHarness.ErrorAsync(
            new Field<object> { Value = value },
            request => request.Value,
            rule => rule.Required()
        );

        Assert.Equal("validation.required", error);
    }

    [Theory]
    [MemberData(nameof(PresenceValues.Filled), MemberType = typeof(PresenceValues))]
    public async Task Required_WhenCollectionOrFileHasContent_Passes(object value)
    {
        string? error = await RuleHarness.ErrorAsync(
            new Field<object> { Value = value },
            request => request.Value,
            rule => rule.Required()
        );

        Assert.Null(error);
    }

    [Fact]
    public async Task Required_WhenTypedCollectionIsEmpty_ReportsRequired()
    {
        Field<List<string>> request = new() { Value = [] };

        string? error = await RuleHarness.ErrorAsync(request, request => request.Value, rule => rule.Required());

        Assert.Equal("validation.required", error);
    }

    [Fact]
    public async Task Required_WhenTypedSetIsEmpty_ReportsRequired()
    {
        Field<HashSet<string>> request = new() { Value = [] };

        string? error = await RuleHarness.ErrorAsync(request, request => request.Value, rule => rule.Required());

        Assert.Equal("validation.required", error);
    }

    [Fact]
    public async Task Required_WhenValueTypeHoldsItsDefault_Passes()
    {
        string? error = await RuleHarness.ErrorAsync(new Field<int> { Value = 0 }, request => request.Value, rule => rule.Required());

        Assert.Null(error);
    }

    [Fact]
    public async Task Required_WhenNullableValueTypeIsNull_ReportsRequired()
    {
        string? error = await RuleHarness.ErrorAsync(new Field<int?>(), request => request.Value, rule => rule.Required());

        Assert.Equal("validation.required", error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("a")]
    [InlineData(" a ")]
    public async Task Filled_WhenValueIsNullOrNotBlank_Passes(string? value)
    {
        string? error = await RuleHarness.ErrorAsync(new Field<string> { Value = value }, request => request.Value, rule => rule.Filled());

        Assert.Null(error);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t")]
    public async Task Filled_WhenTextIsEmptyOrBlank_ReportsFilled(string value)
    {
        string? error = await RuleHarness.ErrorAsync(new Field<string> { Value = value }, request => request.Value, rule => rule.Filled());

        Assert.Equal("validation.filled", error);
    }

    [Theory]
    [MemberData(nameof(PresenceValues.Empty), MemberType = typeof(PresenceValues))]
    public async Task Filled_WhenCollectionOrFileIsEmpty_ReportsFilled(object value)
    {
        string? error = await RuleHarness.ErrorAsync(new Field<object> { Value = value }, request => request.Value, rule => rule.Filled());

        Assert.Equal("validation.filled", error);
    }

    [Theory]
    [MemberData(nameof(PresenceValues.Filled), MemberType = typeof(PresenceValues))]
    public async Task Filled_WhenCollectionOrFileHasContent_Passes(object value)
    {
        string? error = await RuleHarness.ErrorAsync(new Field<object> { Value = value }, request => request.Value, rule => rule.Filled());

        Assert.Null(error);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("a")]
    public async Task Present_WhenTextIsNotNull_Passes(string value)
    {
        string? error = await RuleHarness.ErrorAsync(new Field<string> { Value = value }, request => request.Value, rule => rule.Present());

        Assert.Null(error);
    }

    [Theory]
    [MemberData(nameof(PresenceValues.Empty), MemberType = typeof(PresenceValues))]
    public async Task Present_WhenCollectionOrFileIsEmpty_Passes(object value)
    {
        string? error = await RuleHarness.ErrorAsync(new Field<object> { Value = value }, request => request.Value, rule => rule.Present());

        Assert.Null(error);
    }

    [Fact]
    public async Task Present_WhenValueIsNull_ReportsPresent()
    {
        string? error = await RuleHarness.ErrorAsync(new Field<string>(), request => request.Value, rule => rule.Present());

        Assert.Equal("validation.present", error);
    }

    [Fact]
    public async Task Missing_WhenValueIsNull_Passes()
    {
        string? error = await RuleHarness.ErrorAsync(new Field<string>(), request => request.Value, rule => rule.Missing());

        Assert.Null(error);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("a")]
    public async Task Missing_WhenTextIsNotNull_ReportsMissing(string value)
    {
        string? error = await RuleHarness.ErrorAsync(new Field<string> { Value = value }, request => request.Value, rule => rule.Missing());

        Assert.Equal("validation.missing", error);
    }

    [Theory]
    [MemberData(nameof(PresenceValues.Empty), MemberType = typeof(PresenceValues))]
    public async Task Missing_WhenCollectionOrFileIsEmpty_ReportsMissing(object value)
    {
        string? error = await RuleHarness.ErrorAsync(new Field<object> { Value = value }, request => request.Value, rule => rule.Missing());

        Assert.Equal("validation.missing", error);
    }

    [Fact]
    public async Task Missing_WhenPropertyIsANonNullableValueType_ReportsMissing()
    {
        string? error = await RuleHarness.ErrorAsync(new Field<int>(), request => request.Value, rule => rule.Missing());

        Assert.Equal("validation.missing", error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t")]
    public async Task Prohibited_WhenTextIsNullEmptyOrBlank_Passes(string? value)
    {
        string? error = await RuleHarness.ErrorAsync(
            new Field<string> { Value = value },
            request => request.Value,
            rule => rule.Prohibited()
        );

        Assert.Null(error);
    }

    [Theory]
    [MemberData(nameof(PresenceValues.Empty), MemberType = typeof(PresenceValues))]
    public async Task Prohibited_WhenCollectionOrFileIsEmpty_Passes(object value)
    {
        string? error = await RuleHarness.ErrorAsync(
            new Field<object> { Value = value },
            request => request.Value,
            rule => rule.Prohibited()
        );

        Assert.Null(error);
    }

    [Theory]
    [InlineData("a")]
    [InlineData(" a ")]
    public async Task Prohibited_WhenTextIsNotBlank_ReportsProhibited(string value)
    {
        string? error = await RuleHarness.ErrorAsync(
            new Field<string> { Value = value },
            request => request.Value,
            rule => rule.Prohibited()
        );

        Assert.Equal("validation.prohibited", error);
    }

    [Theory]
    [MemberData(nameof(PresenceValues.Filled), MemberType = typeof(PresenceValues))]
    public async Task Prohibited_WhenCollectionOrFileHasContent_ReportsProhibited(object value)
    {
        string? error = await RuleHarness.ErrorAsync(
            new Field<object> { Value = value },
            request => request.Value,
            rule => rule.Prohibited()
        );

        Assert.Equal("validation.prohibited", error);
    }

    [Fact]
    public async Task Prohibited_WhenChainedAfterAFailingRule_ReportsOnlyThePresenceFailure()
    {
        string? error = await RuleHarness.ErrorAsync(
            new Field<string> { Value = "ab" },
            request => request.Value,
            rule => rule.Min(3).Prohibited()
        );

        Assert.Equal("validation.prohibited", error);
    }

    [Fact]
    public async Task Missing_WhenChainedAfterAFailingRule_ReportsOnlyThePresenceFailure()
    {
        string? error = await RuleHarness.ErrorAsync(
            new Field<string> { Value = "ab" },
            request => request.Value,
            rule => rule.Min(3).Missing()
        );

        Assert.Equal("validation.missing", error);
    }

    [Fact]
    public async Task Prohibited_WhenAnAttributeRuleOnTheFieldFails_RunsTheValidatorPresenceRuleFirst()
    {
        PresencePriorityRequest request = new() { Value = "ab", Other = "ab" };

        IReadOnlyDictionary<string, string?> errors = await RuleHarness.ErrorsAsync(request, typeof(PresencePriorityValidator));

        Assert.Equal("validation.prohibited", errors["value"]);
        Assert.Equal("validation.prohibited", errors["other"]);
    }

    [Fact]
    public async Task Attributes_WhenEveryValueIsNull_ReportRequiredAndPresent()
    {
        IReadOnlyDictionary<string, string?> errors = await RuleHarness.ErrorsAsync(new PresenceAttributeRequest());

        Assert.Equal(
            new Dictionary<string, string?> { ["required"] = "validation.required", ["present"] = "validation.present" },
            errors
        );
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Attributes_WhenEveryValueIsEmptyOrBlank_ReportRequiredFilledAndMissing(string value)
    {
        IReadOnlyDictionary<string, string?> errors = await RuleHarness.ErrorsAsync(new PresenceAttributeRequest { Value = value });

        Assert.Equal(
            new Dictionary<string, string?>
            {
                ["required"] = "validation.required",
                ["filled"] = "validation.filled",
                ["missing"] = "validation.missing"
            },
            errors
        );
    }

    [Fact]
    public async Task Attributes_WhenEveryValueIsFilled_ReportMissingAndProhibited()
    {
        IReadOnlyDictionary<string, string?> errors = await RuleHarness.ErrorsAsync(new PresenceAttributeRequest { Value = "a" });

        Assert.Equal(
            new Dictionary<string, string?> { ["missing"] = "validation.missing", ["prohibited"] = "validation.prohibited" },
            errors
        );
    }
}
