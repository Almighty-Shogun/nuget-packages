namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class RuleBuilderTests
{
    [Theory]
    [InlineData("user@example.com")]
    [InlineData("user")]
    public async Task AnyOf_WhenOneSetPasses_Passes(string value)
    {
        string? error = await RuleHarness.ErrorAsync(
            new Field<string> { Value = value },
            request => request.Value,
            rule => rule.AnyOf(rules => rules.Email(), rules => rules.AlphaNumeric().Min(3))
        );

        Assert.Null(error);
    }

    [Fact]
    public async Task AnyOf_WhenEverySetFails_ReportsOnlyAnyOf()
    {
        string? error = await RuleHarness.ErrorAsync(
            new Field<string> { Value = "u!" },
            request => request.Value,
            rule => rule.AnyOf(rules => rules.Email(), rules => rules.AlphaNumeric().Min(3))
        );

        Assert.Equal("validation.any-of", error);
    }

    [Theory]
    [InlineData("abcd", null)]
    [InlineData("ab", "validation.any-of")]
    [InlineData("abcdefg", "validation.any-of")]
    public async Task AnyOf_WhenASetHasSeveralRules_PassesOnlyWhenEveryRulePasses(string value, string? expected)
    {
        string? error = await RuleHarness.ErrorAsync(
            new Field<string> { Value = value },
            request => request.Value,
            rule => rule.AnyOf(rules => rules.Min(3).Max(5))
        );

        Assert.Equal(expected, error);
    }

    [Fact]
    public async Task AnyOf_WhenNoSetsAreGiven_Passes()
    {
        string? error = await RuleHarness.ErrorAsync(new Field<string> { Value = "a" }, request => request.Value, rule => rule.AnyOf());

        Assert.Null(error);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("abc", null)]
    [InlineData("", "validation.any-of")]
    [InlineData("ab", "validation.any-of")]
    public async Task AnyOf_WhenASetHoldsAPresenceRule_AppliesItInsideTheSet(string? value, string? expected)
    {
        string? error = await RuleHarness.ErrorAsync(
            new Field<string> { Value = value },
            request => request.Value,
            rule => rule.AnyOf(rules => rules.Required().Min(3), rules => rules.Missing())
        );

        Assert.Equal(expected, error);
    }

    [Fact]
    public async Task AnyOf_WhenValueIsNullAndNoSetHoldsAPresenceRule_Passes()
    {
        string? error = await RuleHarness.ErrorAsync(
            new Field<string>(),
            request => request.Value,
            rule => rule.AnyOf(rules => rules.Min(3))
        );

        Assert.Null(error);
    }

    [Theory]
    [InlineData(null, "validation.required")]
    [InlineData("", "validation.required")]
    [InlineData("ab", "validation.any-of")]
    public async Task AnyOf_WhenChainedBeforeAPresenceRule_RunsThePresenceRuleFirst(string? value, string expected)
    {
        string? error = await RuleHarness.ErrorAsync(
            new Field<string> { Value = value },
            request => request.Value,
            rule => rule.AnyOf(rules => rules.Min(5)).Required()
        );

        Assert.Equal(expected, error);
    }

    [Theory]
    [InlineData("on", "validation.any-of")]
    [InlineData("off", null)]
    public async Task AnyOf_WhenASetHoldsAConditionalRule_ReadsTheRequest(string other, string? expected)
    {
        string? error = await RuleHarness.ErrorAsync(
            new Field<string> { Other = other },
            request => request.Value,
            rule => rule.AnyOf(rules => rules.RequiredIf(request => request.Other, "on"))
        );

        Assert.Equal(expected, error);
    }

    [Fact]
    public async Task AnyOf_WhenARuleInASetIsRefused_Throws()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => RuleHarness.ErrorAsync(
                new Field<string>(),
                request => request.Value,
                rule => rule.AnyOf(rules => rules.RequiredIf(request => request.Other))
            )
        );
    }
}
