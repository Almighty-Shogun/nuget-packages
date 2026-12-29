using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ValidationRuleMergerTests
{
    [Fact]
    public async Task Merge_WhenOneRuleIsDeclaredTwiceOnAField_ChecksItOnce()
    {
        CustomRuleLog log = new();

        await RuleHarness.ErrorsAsync(new MergerRequest { Name = "a" }, services => services.AddSingleton(log));

        Assert.Equal(["counted"], log.Entries);
    }

    [Theory]
    [InlineData("ab", "validation.min.string(3)")]
    [InlineData("abcde", "validation.max.string(4)")]
    [InlineData("abcdef", "validation.max.string(5)")]
    [InlineData("abcd", null)]
    public async Task Merge_WhenAttributesAndRuleForCallsShareAField_KeepsEachDistinctRuleInOrder(string code, string? error)
    {
        CustomRuleLog log = new();

        IReadOnlyDictionary<string, string?> errors = await RuleHarness.ErrorsAsync(
            new MergerRequest { Code = code },
            services => services.AddSingleton(log),
            typeof(MergerRequestValidator)
        );

        Assert.Equal(error, errors.GetValueOrDefault("code"));
    }

    [Fact]
    public void Merge_WhenRulesTargetTheSameField_MergesThemIntoOne()
    {
        ValidationRuleCache cache = new(new ValidatorRegistry([new FakeAssembly(typeof(MergerRequestValidator))]));

        Assert.Equal(["code", "name"], cache.GetRules<MergerRequest>().Select(rule => rule.FieldName).Order());
    }
}
