namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class RuleBuilderConditionalPresenceTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task RequiredIf_WhenOtherMatchesAValue_ReportsRequiredIf(string? value)
    {
        Field<string> request = new() { Value = value, Other = "scheduled" };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.RequiredIf(request => request.Other, "draft", "scheduled")
        );

        Assert.Equal("validation.required.if(other, draft, scheduled)", error);
    }

    [Fact]
    public async Task RequiredIf_WhenOtherMatchesAndValueIsFilled_Passes()
    {
        Field<string> request = new() { Value = "a", Other = "scheduled" };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.RequiredIf(request => request.Other, "scheduled")
        );

        Assert.Null(error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("draft")]
    [InlineData("Scheduled")]
    public async Task RequiredIf_WhenOtherMatchesNoValue_Passes(string? other)
    {
        Field<string> request = new() { Other = other };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.RequiredIf(request => request.Other, "scheduled")
        );

        Assert.Null(error);
    }

    [Theory]
    [InlineData(1, "validation.required.if(other, 1)")]
    [InlineData(1L, null)]
    [InlineData(1.0, null)]
    public async Task RequiredIf_WhenOtherIsANumber_MatchesOnlyTheSameType(object other, string? expected)
    {
        Field<string> request = new() { Other = other };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.RequiredIf(request => request.Other, 1)
        );

        Assert.Equal(expected, error);
    }

    [Theory]
    [InlineData(null, "validation.required.if(count, 1, null)")]
    [InlineData(1, "validation.required.if(count, 1, null)")]
    [InlineData(2, null)]
    public async Task RequiredIf_WhenTheValuesIncludeNull_MatchesANullField(int? count, string? expected)
    {
        ConditionalPresenceRequest request = new() { Count = count };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.RequiredIf(request => request.Count, 1, null)
        );

        Assert.Equal(expected, error);
    }

    [Theory]
    [InlineData("RequiredIf", null, null, "validation.required.if(other, null)")]
    [InlineData("RequiredIf", "on", null, null)]
    [InlineData("RequiredUnless", "on", null, "validation.required.unless(other, null)")]
    [InlineData("RequiredUnless", null, null, null)]
    [InlineData("PresentIf", null, null, "validation.present.if(other, null)")]
    [InlineData("PresentIf", "on", null, null)]
    [InlineData("PresentUnless", "on", null, "validation.present.unless(other, null)")]
    [InlineData("PresentUnless", null, null, null)]
    [InlineData("MissingIf", null, "x", "validation.missing.if(other, null)")]
    [InlineData("MissingIf", "on", "x", null)]
    [InlineData("MissingUnless", "on", "x", "validation.missing.unless(other, null)")]
    [InlineData("MissingUnless", null, "x", null)]
    [InlineData("ProhibitedIf", null, "x", "validation.prohibited.if(other, null)")]
    [InlineData("ProhibitedIf", "on", "x", null)]
    [InlineData("ProhibitedUnless", "on", "x", "validation.prohibited.unless(other, null)")]
    [InlineData("ProhibitedUnless", null, "x", null)]
    public async Task IfAndUnlessRules_WhenTheOnlyValueIsNull_MatchANullField(string method, string? other, string? value, string? expected)
    {
        Field<string> request = new() { Value = value, Other = other };

        // A lone null binds as the params array itself, not as one null value.
        Action<RuleBuilder<Field<string>, string?>> rules = method switch
        {
            "RequiredIf" => rule => rule.RequiredIf(request => request.Other, null),
            "RequiredUnless" => rule => rule.RequiredUnless(request => request.Other, null),
            "PresentIf" => rule => rule.PresentIf(request => request.Other, null),
            "PresentUnless" => rule => rule.PresentUnless(request => request.Other, null),
            "MissingIf" => rule => rule.MissingIf(request => request.Other, null),
            "MissingUnless" => rule => rule.MissingUnless(request => request.Other, null),
            "ProhibitedIf" => rule => rule.ProhibitedIf(request => request.Other, null),
            "ProhibitedUnless" => rule => rule.ProhibitedUnless(request => request.Other, null),
            _ => throw new ArgumentOutOfRangeException(nameof(method), method, null)
        };

        string? error = await RuleHarness.ErrorAsync(request, request => request.Value, rules);

        Assert.Equal(expected, error);
    }

    [Theory]
    [InlineData(null, null, "requiredIf=validation.required.if(mode, null)", "presentIf=validation.present.if(mode, null)")]
    [InlineData(null, "x", "missingIf=validation.missing.if(mode, null)", "prohibitedIf=validation.prohibited.if(mode, null)")]
    [InlineData("on", null, "requiredUnless=validation.required.unless(mode, null)", "presentUnless=validation.present.unless(mode, null)")]
    [InlineData(
        "on",
        "x",
        "missingUnless=validation.missing.unless(mode, null)",
        "prohibitedUnless=validation.prohibited.unless(mode, null)"
    )]
    public async Task IfAndUnlessAttributes_WhenTheOnlyValueIsNull_MatchANullField(string? mode, string? target, params string[] expected)
    {
        ConditionalPresenceNullValueRequest request = new() { Mode = mode, Target = target };

        IReadOnlyDictionary<string, string?> errors = await RuleHarness.ErrorsAsync(request);

        Assert.Equal(expected.Order(), errors.Select(error => $"{error.Key}={error.Value}").Order());
    }

    [Fact]
    public async Task IfAndUnlessRules_WhenTheOnlyValueIsNullAndTheOtherIsAnInt_TreatItAsNeverMatching()
    {
        ConditionalPresenceNonNullableRequest request = new() { Count = 0 };

        string? requiredIf = await RuleHarness.ErrorAsync(
            request,
            request => request.Target,
            rule => rule.RequiredIf(request => request.Count, null)
        );
        string? requiredUnless = await RuleHarness.ErrorAsync(
            request,
            request => request.Target,
            rule => rule.RequiredUnless(request => request.Count, null)
        );

        Assert.Null(requiredIf);
        Assert.Equal("validation.required.unless(count, null)", requiredUnless);
    }

    [Fact]
    public async Task IfAndUnlessRules_WhenTheOnlyValueIsNullAndTheOtherIsABool_TreatItAsNeverMatching()
    {
        ConditionalPresenceNonNullableRequest request = new() { Enabled = false };

        string? requiredIf = await RuleHarness.ErrorAsync(
            request,
            request => request.Target,
            rule => rule.RequiredIf(request => request.Enabled, null)
        );
        string? requiredUnless = await RuleHarness.ErrorAsync(
            request,
            request => request.Target,
            rule => rule.RequiredUnless(request => request.Enabled, null)
        );

        Assert.Null(requiredIf);
        Assert.Equal("validation.required.unless(enabled, null)", requiredUnless);
    }

    [Fact]
    public async Task IfAndUnlessAttributes_WhenTheOnlyValueIsNullAndTheOtherIsNotNullable_TreatItAsNeverMatching()
    {
        ConditionalPresenceNonNullableRequest request = new() { Count = 0, Enabled = false };

        IReadOnlyDictionary<string, string?> errors = await RuleHarness.ErrorsAsync(request);

        Assert.Equal(
            [
                "requiredUnlessCount=validation.required.unless(count, null)",
                "requiredUnlessEnabled=validation.required.unless(enabled, null)"
            ],
            errors.Select(error => $"{error.Key}={error.Value}").Order()
        );
    }

    [Fact]
    public async Task RequiredIf_WhenTheFieldHasAJsonName_ReportsTheJsonName()
    {
        ConditionalPresenceRequest request = new() { Mode = "on" };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.RequiredIf(request => request.Mode, "on")
        );

        Assert.Equal("validation.required.if(plan_mode, on)", error);
    }

    [Fact]
    public async Task RequiredIf_WhenNoValuesAreGiven_Throws()
    {
        var exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => RuleHarness.ErrorAsync(new Field<string>(), request => request.Value, rule => rule.RequiredIf(request => request.Other))
        );

        Assert.Equal("values", exception.ParamName);
    }

    [Fact]
    public async Task ProhibitedIf_WhenAValidatorGivesNoValues_ThrowsOnFirstValidation()
    {
        var exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => RuleHarness.ErrorsAsync(new ConditionalPresenceRequest(), typeof(ConditionalPresenceEmptyValuesValidator))
        );

        Assert.Equal("values", exception.ParamName);
    }

    [Fact]
    public async Task RequiredIf_WhenTheFieldIsNotADirectProperty_Throws()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => RuleHarness.ErrorAsync(
                new Field<string>(),
                request => request.Value,
                rule => rule.RequiredIf(request => request.Value!.Length, 3)
            )
        );
    }

    [Fact]
    public async Task RequiredIf_WhenChainedAfterAFailingRule_ReportsOnlyThePresenceFailure()
    {
        Field<string> request = new() { Value = "ab", Other = "on" };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.Min(3).MissingIf(request => request.Other, "on")
        );

        Assert.Equal("validation.missing.if(other, on)", error);
    }

    [Theory]
    [InlineData(null, "validation.required.unless(other, draft)")]
    [InlineData("scheduled", "validation.required.unless(other, draft)")]
    [InlineData("draft", null)]
    public async Task RequiredUnless_WhenValueIsNull_ReportsUnlessOtherMatches(string? other, string? expected)
    {
        Field<string> request = new() { Other = other };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.RequiredUnless(request => request.Other, "draft")
        );

        Assert.Equal(expected, error);
    }

    [Fact]
    public async Task RequiredUnless_WhenOtherDoesNotMatchAndValueIsBlank_ReportsRequiredUnless()
    {
        Field<string> request = new() { Value = "   ", Other = "scheduled" };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.RequiredUnless(request => request.Other, "draft")
        );

        Assert.Equal("validation.required.unless(other, draft)", error);
    }

    [Fact]
    public async Task RequiredUnless_WhenValueIsFilled_Passes()
    {
        Field<string> request = new() { Value = "a" };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.RequiredUnless(request => request.Other, "draft")
        );

        Assert.Null(error);
    }

    [Fact]
    public async Task RequiredUnless_WhenNoValuesAreGiven_Throws()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => RuleHarness.ErrorAsync(
                new Field<string>(),
                request => request.Value,
                rule => rule.RequiredUnless(request => request.Other)
            )
        );
    }

    [Theory]
    [InlineData(true)]
    [InlineData("yes")]
    [InlineData("ON")]
    [InlineData("1")]
    [InlineData("True")]
    [InlineData(1)]
    [InlineData(1L)]
    [InlineData(1.0)]
    public async Task RequiredIfAccepted_WhenOtherIsAccepted_ReportsRequiredIfAccepted(object other)
    {
        Field<string> request = new() { Other = other };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.RequiredIfAccepted(request => request.Other)
        );

        Assert.Equal("validation.required.if-accepted(other)", error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    [InlineData("no")]
    [InlineData("maybe")]
    [InlineData(2)]
    [InlineData(0)]
    public async Task RequiredIfAccepted_WhenOtherIsNotAccepted_Passes(object? other)
    {
        Field<string> request = new() { Other = other };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.RequiredIfAccepted(request => request.Other)
        );

        Assert.Null(error);
    }

    [Fact]
    public async Task RequiredIfAccepted_WhenOtherIsAcceptedAndValueIsBlank_ReportsRequiredIfAccepted()
    {
        Field<string> request = new() { Value = "   ", Other = true };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.RequiredIfAccepted(request => request.Other)
        );

        Assert.Equal("validation.required.if-accepted(other)", error);
    }

    [Fact]
    public async Task RequiredIfAccepted_WhenOtherIsAcceptedAndValueIsFilled_Passes()
    {
        Field<string> request = new() { Value = "a", Other = true };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.RequiredIfAccepted(request => request.Other)
        );

        Assert.Null(error);
    }

    [Theory]
    [InlineData(false)]
    [InlineData("no")]
    [InlineData("OFF")]
    [InlineData("0")]
    [InlineData("False")]
    [InlineData(0)]
    [InlineData(0.0)]
    public async Task RequiredIfDeclined_WhenOtherIsDeclined_ReportsRequiredIfDeclined(object other)
    {
        Field<string> request = new() { Value = "\t", Other = other };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.RequiredIfDeclined(request => request.Other)
        );

        Assert.Equal("validation.required.if-declined(other)", error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(true)]
    [InlineData("yes")]
    [InlineData("")]
    [InlineData(1)]
    public async Task RequiredIfDeclined_WhenOtherIsNotDeclined_Passes(object? other)
    {
        Field<string> request = new() { Other = other };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.RequiredIfDeclined(request => request.Other)
        );

        Assert.Null(error);
    }

    [Theory]
    [InlineData("a", null, "validation.required.with(first, second)")]
    [InlineData(null, "b", "validation.required.with(first, second)")]
    [InlineData("a", "b", "validation.required.with(first, second)")]
    [InlineData(null, null, null)]
    [InlineData("", null, null)]
    [InlineData("   ", "\t", null)]
    public async Task RequiredWith_WhenValueIsNull_ReportsWhenAnyFieldIsFilled(string? first, string? second, string? expected)
    {
        ConditionalPresenceRequest request = new() { First = first, Second = second };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.RequiredWith(request => request.First, request => request.Second)
        );

        Assert.Equal(expected, error);
    }

    [Theory]
    [MemberData(nameof(PresenceValues.Empty), MemberType = typeof(PresenceValues))]
    public async Task RequiredWith_WhenTheFieldIsAnEmptyCollectionOrFile_TreatsItAsAbsent(object first)
    {
        ConditionalPresenceRequest request = new() { First = first };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.RequiredWith(request => request.First)
        );

        Assert.Null(error);
    }

    [Theory]
    [MemberData(nameof(PresenceValues.Filled), MemberType = typeof(PresenceValues))]
    public async Task RequiredWith_WhenTheFieldIsAFilledCollectionOrFile_RequiresTheValue(object first)
    {
        ConditionalPresenceRequest request = new() { First = first };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.RequiredWith(request => request.First)
        );

        Assert.Equal("validation.required.with(first)", error);
    }

    [Theory]
    [MemberData(nameof(PresenceValues.Empty), MemberType = typeof(PresenceValues))]
    public async Task RequiredWithout_WhenTheFieldIsAnEmptyCollectionOrFile_RequiresTheValue(object first)
    {
        ConditionalPresenceRequest request = new() { First = first };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.RequiredWithout(request => request.First)
        );

        Assert.Equal("validation.required.without(first)", error);
    }

    [Theory]
    [InlineData("RequiredWith", "a", null, "validation.required.with(first, second)")]
    [InlineData("RequiredWithAll", "a", "b", "validation.required.with-all(first, second)")]
    [InlineData("RequiredWithout", "a", null, "validation.required.without(first, second)")]
    [InlineData("RequiredWithoutAll", null, null, "validation.required.without-all(first, second)")]
    public async Task RequiredWithRules_WhenTriggeredAndValueIsBlank_ReportTheirKey(
        string method,
        string? first,
        string? second,
        string expected
    )
    {
        ConditionalPresenceRequest request = new() { Value = "   ", First = first, Second = second };

        Action<RuleBuilder<ConditionalPresenceRequest, string?>> rules = method switch
        {
            "RequiredWith" => rule => rule.RequiredWith(request => request.First, request => request.Second),
            "RequiredWithAll" => rule => rule.RequiredWithAll(request => request.First, request => request.Second),
            "RequiredWithout" => rule => rule.RequiredWithout(request => request.First, request => request.Second),
            "RequiredWithoutAll" => rule => rule.RequiredWithoutAll(request => request.First, request => request.Second),
            _ => throw new ArgumentOutOfRangeException(nameof(method), method, null)
        };

        string? error = await RuleHarness.ErrorAsync(request, request => request.Value, rules);

        Assert.Equal(expected, error);
    }

    [Fact]
    public async Task RequiredWith_WhenAFieldIsFilledAndValueIsFilled_Passes()
    {
        ConditionalPresenceRequest request = new() { Value = "v", First = "a" };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.RequiredWith(request => request.First)
        );

        Assert.Null(error);
    }

    [Fact]
    public async Task RequiredWith_WhenAFieldIsNotADirectProperty_Throws()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => RuleHarness.ErrorAsync(
                new ConditionalPresenceRequest(),
                request => request.Value,
                rule => rule.RequiredWith(request => request.Value!.Length)
            )
        );
    }

    [Theory]
    [InlineData("a", "b", "validation.required.with-all(first, second)")]
    [InlineData("a", null, null)]
    [InlineData("a", "", null)]
    [InlineData("a", "   ", null)]
    [InlineData(null, null, null)]
    public async Task RequiredWithAll_WhenValueIsNull_ReportsWhenEveryFieldIsFilled(string? first, string? second, string? expected)
    {
        ConditionalPresenceRequest request = new() { First = first, Second = second };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.RequiredWithAll(request => request.First, request => request.Second)
        );

        Assert.Equal(expected, error);
    }

    [Fact]
    public async Task RequiredWithAll_WhenNoFieldsAreListed_Passes()
    {
        string? error = await RuleHarness.ErrorAsync(
            new ConditionalPresenceRequest(),
            request => request.Value,
            rule => rule.RequiredWithAll()
        );

        Assert.Null(error);
    }

    [Theory]
    [InlineData(null, "b", "validation.required.without(first, second)")]
    [InlineData("", "b", "validation.required.without(first, second)")]
    [InlineData("   ", "b", "validation.required.without(first, second)")]
    [InlineData(null, null, "validation.required.without(first, second)")]
    [InlineData("a", "b", null)]
    public async Task RequiredWithout_WhenValueIsNull_ReportsWhenAnyFieldIsAbsent(string? first, string? second, string? expected)
    {
        ConditionalPresenceRequest request = new() { First = first, Second = second };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.RequiredWithout(request => request.First, request => request.Second)
        );

        Assert.Equal(expected, error);
    }

    [Fact]
    public async Task RequiredWithout_WhenNoFieldsAreListed_Passes()
    {
        string? error = await RuleHarness.ErrorAsync(
            new ConditionalPresenceRequest(),
            request => request.Value,
            rule => rule.RequiredWithout()
        );

        Assert.Null(error);
    }

    [Theory]
    [InlineData(null, null, "validation.required.without-all(first, second)")]
    [InlineData("", "", "validation.required.without-all(first, second)")]
    [InlineData("   ", "\t", "validation.required.without-all(first, second)")]
    [InlineData("a", null, null)]
    [InlineData(null, "b", null)]
    public async Task RequiredWithoutAll_WhenValueIsNull_ReportsWhenEveryFieldIsAbsent(string? first, string? second, string? expected)
    {
        ConditionalPresenceRequest request = new() { First = first, Second = second };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.RequiredWithoutAll(request => request.First, request => request.Second)
        );

        Assert.Equal(expected, error);
    }

    [Fact]
    public async Task RequiredWithoutAll_WhenNoFieldsAreListed_Passes()
    {
        string? error = await RuleHarness.ErrorAsync(
            new ConditionalPresenceRequest(),
            request => request.Value,
            rule => rule.RequiredWithoutAll()
        );

        Assert.Null(error);
    }

    [Theory]
    [InlineData("manual", null, "validation.present.if(other, manual)")]
    [InlineData("manual", "", null)]
    [InlineData("manual", "   ", null)]
    [InlineData("automatic", null, null)]
    public async Task PresentIf_WhenOtherVaries_RequiresANonNullValueOnlyOnAMatch(string other, string? value, string? expected)
    {
        Field<string> request = new() { Value = value, Other = other };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.PresentIf(request => request.Other, "manual")
        );

        Assert.Equal(expected, error);
    }

    [Fact]
    public async Task PresentIf_WhenNoValuesAreGiven_Throws()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => RuleHarness.ErrorAsync(new Field<string>(), request => request.Value, rule => rule.PresentIf(request => request.Other))
        );
    }

    [Theory]
    [InlineData(null, null, "validation.present.unless(other, automatic)")]
    [InlineData("manual", null, "validation.present.unless(other, automatic)")]
    [InlineData("manual", "", null)]
    [InlineData("automatic", null, null)]
    public async Task PresentUnless_WhenOtherVaries_RequiresANonNullValueUnlessItMatches(string? other, string? value, string? expected)
    {
        Field<string> request = new() { Value = value, Other = other };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.PresentUnless(request => request.Other, "automatic")
        );

        Assert.Equal(expected, error);
    }

    [Theory]
    [InlineData("", null, null, "validation.present.with(first, second)")]
    [InlineData(null, "b", null, "validation.present.with(first, second)")]
    [InlineData("", null, "", null)]
    [InlineData("   ", null, null, "validation.present.with(first, second)")]
    [InlineData("   ", null, "   ", null)]
    [InlineData(null, null, null, null)]
    public async Task PresentWith_WhenAnyFieldIsNotNull_RequiresANonNullValue(
        string? first,
        string? second,
        string? value,
        string? expected
    )
    {
        ConditionalPresenceRequest request = new() { Value = value, First = first, Second = second };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.PresentWith(request => request.First, request => request.Second)
        );

        Assert.Equal(expected, error);
    }

    [Theory]
    [InlineData("", "", null, "validation.present.with-all(first, second)")]
    [InlineData("", "", "", null)]
    [InlineData("a", null, null, null)]
    public async Task PresentWithAll_WhenEveryFieldIsNotNull_RequiresANonNullValue(
        string? first,
        string? second,
        string? value,
        string? expected
    )
    {
        ConditionalPresenceRequest request = new() { Value = value, First = first, Second = second };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.PresentWithAll(request => request.First, request => request.Second)
        );

        Assert.Equal(expected, error);
    }

    [Fact]
    public async Task PresentWithAll_WhenNoFieldsAreListed_Passes()
    {
        string? error = await RuleHarness.ErrorAsync(
            new ConditionalPresenceRequest(),
            request => request.Value,
            rule => rule.PresentWithAll()
        );

        Assert.Null(error);
    }

    [Theory]
    [InlineData("guest", "", "validation.missing.if(other, guest)")]
    [InlineData("guest", "a", "validation.missing.if(other, guest)")]
    [InlineData("guest", "   ", "validation.missing.if(other, guest)")]
    [InlineData("guest", null, null)]
    [InlineData("business", "a", null)]
    public async Task MissingIf_WhenOtherVaries_RequiresNullOnlyOnAMatch(string other, string? value, string? expected)
    {
        Field<string> request = new() { Value = value, Other = other };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.MissingIf(request => request.Other, "guest")
        );

        Assert.Equal(expected, error);
    }

    [Fact]
    public async Task MissingIf_WhenNoValuesAreGiven_Throws()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => RuleHarness.ErrorAsync(new Field<string>(), request => request.Value, rule => rule.MissingIf(request => request.Other))
        );
    }

    [Theory]
    [InlineData(null, "", "validation.missing.unless(other, business)")]
    [InlineData("guest", "a", "validation.missing.unless(other, business)")]
    [InlineData("guest", null, null)]
    [InlineData("business", "a", null)]
    public async Task MissingUnless_WhenOtherVaries_RequiresNullUnlessItMatches(string? other, string? value, string? expected)
    {
        Field<string> request = new() { Value = value, Other = other };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.MissingUnless(request => request.Other, "business")
        );

        Assert.Equal(expected, error);
    }

    [Theory]
    [InlineData("", null, "", "validation.missing.with(first, second)")]
    [InlineData(null, "b", "a", "validation.missing.with(first, second)")]
    [InlineData("   ", null, "   ", "validation.missing.with(first, second)")]
    [InlineData("", null, null, null)]
    [InlineData(null, null, "a", null)]
    public async Task MissingWith_WhenAnyFieldIsNotNull_RequiresNull(string? first, string? second, string? value, string? expected)
    {
        ConditionalPresenceRequest request = new() { Value = value, First = first, Second = second };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.MissingWith(request => request.First, request => request.Second)
        );

        Assert.Equal(expected, error);
    }

    [Theory]
    [InlineData("a", "", "x", "validation.missing.with-all(first, second)")]
    [InlineData("a", "", null, null)]
    [InlineData("a", null, "x", null)]
    public async Task MissingWithAll_WhenEveryFieldIsNotNull_RequiresNull(string? first, string? second, string? value, string? expected)
    {
        ConditionalPresenceRequest request = new() { Value = value, First = first, Second = second };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.MissingWithAll(request => request.First, request => request.Second)
        );

        Assert.Equal(expected, error);
    }

    [Fact]
    public async Task MissingWithAll_WhenNoFieldsAreListed_Passes()
    {
        ConditionalPresenceRequest request = new() { Value = "x" };

        string? error = await RuleHarness.ErrorAsync(request, request => request.Value, rule => rule.MissingWithAll());

        Assert.Null(error);
    }

    [Theory]
    [InlineData("guest", "a", "validation.prohibited.if(other, guest)")]
    [InlineData("guest", "", null)]
    [InlineData("guest", "   ", null)]
    [InlineData("guest", null, null)]
    [InlineData("business", "a", null)]
    public async Task ProhibitedIf_WhenOtherVaries_RejectsAFilledValueOnlyOnAMatch(string other, string? value, string? expected)
    {
        Field<string> request = new() { Value = value, Other = other };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.ProhibitedIf(request => request.Other, "guest")
        );

        Assert.Equal(expected, error);
    }

    [Theory]
    [InlineData(null, "a", "validation.prohibited.unless(other, business)")]
    [InlineData("guest", "a", "validation.prohibited.unless(other, business)")]
    [InlineData("guest", "", null)]
    [InlineData("guest", "\t", null)]
    [InlineData("business", "a", null)]
    public async Task ProhibitedUnless_WhenOtherVaries_RejectsAFilledValueUnlessItMatches(string? other, string? value, string? expected)
    {
        Field<string> request = new() { Value = value, Other = other };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.ProhibitedUnless(request => request.Other, "business")
        );

        Assert.Equal(expected, error);
    }

    [Fact]
    public async Task ProhibitedUnless_WhenNoValuesAreGiven_Throws()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => RuleHarness.ErrorAsync(
                new Field<string>(),
                request => request.Value,
                rule => rule.ProhibitedUnless(request => request.Other)
            )
        );
    }

    [Theory]
    [InlineData(true, "a", "validation.prohibited.if-accepted(other)")]
    [InlineData("on", "a", "validation.prohibited.if-accepted(other)")]
    [InlineData(true, "", null)]
    [InlineData(true, "   ", null)]
    [InlineData(true, null, null)]
    [InlineData(false, "a", null)]
    public async Task ProhibitedIfAccepted_WhenOtherVaries_RejectsAFilledValueOnlyWhenAccepted(
        object other,
        string? value,
        string? expected
    )
    {
        Field<string> request = new() { Value = value, Other = other };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.ProhibitedIfAccepted(request => request.Other)
        );

        Assert.Equal(expected, error);
    }

    [Theory]
    [InlineData(false, "a", "validation.prohibited.if-declined(other)")]
    [InlineData("off", "a", "validation.prohibited.if-declined(other)")]
    [InlineData(false, "", null)]
    [InlineData(false, "\t", null)]
    [InlineData(true, "a", null)]
    public async Task ProhibitedIfDeclined_WhenOtherVaries_RejectsAFilledValueOnlyWhenDeclined(
        object other,
        string? value,
        string? expected
    )
    {
        Field<string> request = new() { Value = value, Other = other };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.ProhibitedIfDeclined(request => request.Other)
        );

        Assert.Equal(expected, error);
    }

    [Fact]
    public async Task ProhibitedIfAccepted_WhenTheFieldIsNotADirectProperty_Throws()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => RuleHarness.ErrorAsync(
                new Field<string>(),
                request => request.Value,
                rule => rule.ProhibitedIfAccepted(request => request.Value!.Length)
            )
        );
    }

    [Theory]
    [InlineData("v", "a", null, "validation.prohibits(first, second)")]
    [InlineData("v", null, "b", "validation.prohibits(first, second)")]
    [InlineData("v", "", null, null)]
    [InlineData("v", "   ", "\t", null)]
    [InlineData("", "a", "b", null)]
    [InlineData("   ", "a", "b", null)]
    [InlineData(null, "a", "b", null)]
    public async Task Prohibits_WhenValueIsFilled_RejectsAnyFilledField(string? value, string? first, string? second, string? expected)
    {
        ConditionalPresenceRequest request = new() { Value = value, First = first, Second = second };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.Prohibits(request => request.First, request => request.Second)
        );

        Assert.Equal(expected, error);
    }

    [Fact]
    public async Task Attributes_WhenConditionsHoldAndTargetIsNull_ReportRequiredAndPresentRules()
    {
        ConditionalPresenceAttributeRequest request = new() { Mode = "on", Flag = true, First = "a", Second = "b" };

        IReadOnlyDictionary<string, string?> errors = await RuleHarness.ErrorsAsync(request);

        Assert.Equal(
            new Dictionary<string, string?>
            {
                ["requiredIf"] = "validation.required.if(mode, on)",
                ["requiredIfAccepted"] = "validation.required.if-accepted(flag)",
                ["requiredWith"] = "validation.required.with(first, second)",
                ["requiredWithAll"] = "validation.required.with-all(first, second)",
                ["presentIf"] = "validation.present.if(mode, on)",
                ["presentWith"] = "validation.present.with(first, second)",
                ["presentWithAll"] = "validation.present.with-all(first, second)"
            },
            errors
        );
    }

    [Fact]
    public async Task Attributes_WhenConditionsFailAndTargetIsNull_ReportUnlessDeclinedAndWithoutRules()
    {
        ConditionalPresenceAttributeRequest request = new() { Mode = "off", Flag = false };

        IReadOnlyDictionary<string, string?> errors = await RuleHarness.ErrorsAsync(request);

        Assert.Equal(
            new Dictionary<string, string?>
            {
                ["requiredUnless"] = "validation.required.unless(mode, on)",
                ["requiredIfDeclined"] = "validation.required.if-declined(flag)",
                ["requiredWithout"] = "validation.required.without(first, second)",
                ["requiredWithoutAll"] = "validation.required.without-all(first, second)",
                ["presentUnless"] = "validation.present.unless(mode, on)"
            },
            errors
        );
    }

    [Fact]
    public async Task Attributes_WhenConditionsHoldAndTargetIsFilled_ReportMissingAndProhibitedRules()
    {
        ConditionalPresenceAttributeRequest request = new() { Mode = "on", Flag = true, First = "a", Second = "b", Target = "x" };

        IReadOnlyDictionary<string, string?> errors = await RuleHarness.ErrorsAsync(request);

        Assert.Equal(
            new Dictionary<string, string?>
            {
                ["missingIf"] = "validation.missing.if(mode, on)",
                ["missingWith"] = "validation.missing.with(first, second)",
                ["missingWithAll"] = "validation.missing.with-all(first, second)",
                ["prohibitedIf"] = "validation.prohibited.if(mode, on)",
                ["prohibitedIfAccepted"] = "validation.prohibited.if-accepted(flag)",
                ["prohibits"] = "validation.prohibits(first, second)"
            },
            errors
        );
    }

    [Fact]
    public async Task Attributes_WhenConditionsFailAndTargetIsFilled_ReportUnlessAndDeclinedRules()
    {
        ConditionalPresenceAttributeRequest request = new() { Mode = "off", Flag = false, Target = "x" };

        IReadOnlyDictionary<string, string?> errors = await RuleHarness.ErrorsAsync(request);

        Assert.Equal(
            new Dictionary<string, string?>
            {
                ["missingUnless"] = "validation.missing.unless(mode, on)",
                ["prohibitedUnless"] = "validation.prohibited.unless(mode, on)",
                ["prohibitedIfDeclined"] = "validation.prohibited.if-declined(flag)"
            },
            errors
        );
    }

    [Fact]
    public async Task Attributes_WhenConditionsHoldAndTargetIsBlank_ReportRequiredAndMissingRules()
    {
        ConditionalPresenceAttributeRequest request = new() { Mode = "on", Flag = true, First = "a", Second = "b", Target = "   " };

        IReadOnlyDictionary<string, string?> errors = await RuleHarness.ErrorsAsync(request);

        Assert.Equal(
            new Dictionary<string, string?>
            {
                ["requiredIf"] = "validation.required.if(mode, on)",
                ["requiredIfAccepted"] = "validation.required.if-accepted(flag)",
                ["requiredWith"] = "validation.required.with(first, second)",
                ["requiredWithAll"] = "validation.required.with-all(first, second)",
                ["missingIf"] = "validation.missing.if(mode, on)",
                ["missingWith"] = "validation.missing.with(first, second)",
                ["missingWithAll"] = "validation.missing.with-all(first, second)"
            },
            errors
        );
    }

    [Fact]
    public async Task Attributes_WhenConditionsFailAndTargetIsBlank_ReportUnlessDeclinedWithoutAndMissingRules()
    {
        ConditionalPresenceAttributeRequest request = new() { Mode = "off", Flag = false, Target = "\t" };

        IReadOnlyDictionary<string, string?> errors = await RuleHarness.ErrorsAsync(request);

        Assert.Equal(
            new Dictionary<string, string?>
            {
                ["requiredUnless"] = "validation.required.unless(mode, on)",
                ["requiredIfDeclined"] = "validation.required.if-declined(flag)",
                ["requiredWithout"] = "validation.required.without(first, second)",
                ["requiredWithoutAll"] = "validation.required.without-all(first, second)",
                ["missingUnless"] = "validation.missing.unless(mode, on)"
            },
            errors
        );
    }

    [Fact]
    public async Task Attributes_WhenTheWatchedFieldsAreBlank_TreatThemAsAbsentForRequiredAndPresentForPresent()
    {
        ConditionalPresenceAttributeRequest request = new() { Mode = "on", Flag = true, First = "   ", Second = "\t" };

        IReadOnlyDictionary<string, string?> errors = await RuleHarness.ErrorsAsync(request);

        Assert.Equal(
            new Dictionary<string, string?>
            {
                ["requiredIf"] = "validation.required.if(mode, on)",
                ["requiredIfAccepted"] = "validation.required.if-accepted(flag)",
                ["requiredWithout"] = "validation.required.without(first, second)",
                ["requiredWithoutAll"] = "validation.required.without-all(first, second)",
                ["presentIf"] = "validation.present.if(mode, on)",
                ["presentWith"] = "validation.present.with(first, second)",
                ["presentWithAll"] = "validation.present.with-all(first, second)"
            },
            errors
        );
    }

    [Fact]
    public async Task ProhibitsAttribute_WhenTheWatchedFieldsAreBlank_Passes()
    {
        ConditionalPresenceAttributeRequest request = new() { First = "   ", Second = "\t", Target = "x" };

        IReadOnlyDictionary<string, string?> errors = await RuleHarness.ErrorsAsync(request);

        Assert.False(errors.ContainsKey("prohibits"));
    }

    [Fact]
    public async Task Attributes_WhenTheFieldIsNamedByDeclaredOrJsonNameInAnyCase_ResolveIt()
    {
        ConditionalPresenceMatchingRequest request = new() { Mode = "on" };

        IReadOnlyDictionary<string, string?> errors = await RuleHarness.ErrorsAsync(request);

        Assert.Equal("validation.required.if(plan_mode, on)", errors["byDeclaredName"]);
        Assert.Equal("validation.required.if(plan_mode, on)", errors["byJsonName"]);
    }

    [Fact]
    public async Task Attributes_WhenTheValueHasAnotherTypeThanTheField_DoNotConvertIt()
    {
        ConditionalPresenceMatchingRequest request = new() { Count = 1 };

        IReadOnlyDictionary<string, string?> errors = await RuleHarness.ErrorsAsync(request);

        Assert.Equal("validation.required.if(count, 1)", errors["byLong"]);
        Assert.False(errors.ContainsKey("byInt"));
    }

    [Fact]
    public async Task RequiredIfAttribute_WhenTheFieldMatchesNoProperty_ThrowsOnFirstValidation()
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => RuleHarness.ErrorsAsync(new ConditionalPresenceUnknownFieldRequest())
        );

        Assert.Contains("'Unknown'", exception.Message);
    }

    [Fact]
    public async Task ProhibitedIfAcceptedAttribute_WhenTheFieldMatchesNoProperty_ThrowsOnFirstValidation()
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => RuleHarness.ErrorsAsync(new ConditionalPresenceUnknownStateFieldRequest())
        );

        Assert.Contains("'Unknown'", exception.Message);
    }

    [Fact]
    public async Task RequiredWithAttribute_WhenAFieldMatchesNoProperty_ThrowsOnFirstValidation()
    {
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => RuleHarness.ErrorsAsync(new ConditionalPresenceUnknownFieldsRequest())
        );

        Assert.Contains("'Unknown'", exception.Message);
    }

    [Fact]
    public async Task RequiredIfAttribute_WhenNoValuesAreGiven_ThrowsOnFirstValidation()
    {
        var exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => RuleHarness.ErrorsAsync(new ConditionalPresenceEmptyValuesRequest())
        );

        Assert.Equal("values", exception.ParamName);
    }
}
