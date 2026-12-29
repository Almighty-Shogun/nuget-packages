namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ValidationRuleResultTests
{
    [Fact]
    public void Success_WhenCalled_ReturnsOneSharedInstanceWithoutKeyOrParameters()
    {
        ValidationRuleResult result = ValidationRuleResult.Success();

        Assert.Same(result, ValidationRuleResult.Success());
        Assert.True(result.IsValid);
        Assert.Equal(string.Empty, result.Key);
        Assert.Empty(result.Parameters);
    }

    [Fact]
    public void Failure_WhenGivenKeyAndParameters_KeepsThem()
    {
        ValidationRuleResult result = ValidationRuleResult.Failure("validation.between.numeric", 1, null);

        Assert.False(result.IsValid);
        Assert.Equal("validation.between.numeric", result.Key);
        Assert.Equal([1, null], result.Parameters);
    }

    [Fact]
    public void Failure_WhenGivenNoParameters_HasAnEmptyParameterList()
    {
        Assert.Empty(ValidationRuleResult.Failure("validation.required").Parameters);
    }

    [Fact]
    public void ToString_WhenCalled_ListsKeyFirst()
    {
        string text = ValidationRuleResult.Failure("validation.required").ToString();

        Assert.StartsWith("ValidationRuleResult { Key = validation.required, IsValid = False, Parameters = ", text);
    }
}
