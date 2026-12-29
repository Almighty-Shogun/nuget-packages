namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ValidationRuleCacheTests
{
    [Fact]
    public void GetRules_WhenCalledTwice_BuildsTheRulesOnce()
    {
        ValidationRuleCache cache = new(new ValidatorRegistry([new FakeAssembly(typeof(PipelineFluentRequestValidator))]));

        Assert.Same(cache.GetRules<PipelineFluentRequest>(), cache.GetRules<PipelineFluentRequest>());
    }

    [Fact]
    public void GetRules_WhenAttributesAndAValidatorTargetOneField_MergesThemIntoOneRule()
    {
        ValidationRuleCache cache = new(new ValidatorRegistry([new FakeAssembly(typeof(RequestValidatorMergedRequestValidator))]));

        Assert.Equal("name", Assert.Single(cache.GetRules<RequestValidatorMergedRequest>()).FieldName);
    }

    [Theory]
    [InlineData(typeof(PipelineSignupRequest), true)]
    [InlineData(typeof(PipelineFluentRequest), true)]
    [InlineData(typeof(PipelineItem), false)]
    [InlineData(typeof(int), false)]
    [InlineData(typeof(string), false)]
    public void HasRules_WhenGivenAType_ReportsWhetherAttributesOrAValidatorDeclareRules(Type requestType, bool expected)
    {
        ValidationRuleCache cache = new(new ValidatorRegistry([new FakeAssembly(typeof(PipelineFluentRequestValidator))]));

        Assert.Equal(expected, cache.HasRules(requestType));
    }
}
