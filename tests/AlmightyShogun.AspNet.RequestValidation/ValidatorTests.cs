namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ValidatorTests
{
    [Fact]
    public async Task RuleFor_WhenTheSelectorReadsANestedProperty_ThrowsOnTheFirstValidation()
    {
        ArgumentOutOfRangeException exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => RuleHarness.ErrorsAsync(new ValidatorNestedReadRequest(), typeof(ValidatorNestedReadValidator))
        );

        Assert.Equal("expression", exception.ParamName);
    }

    [Fact]
    public async Task RuleFor_WhenTheSelectorAppliesAnOperator_ThrowsOnTheFirstValidation()
    {
        ArgumentOutOfRangeException exception = await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => RuleHarness.ErrorsAsync(new ValidatorOperatorRequest(), typeof(ValidatorOperatorValidator))
        );

        Assert.Equal("expression", exception.ParamName);
    }

    [Theory]
    [InlineData(1, "validation.min.numeric(3)")]
    [InlineData(3, null)]
    public async Task RuleFor_WhenACompilerConversionWrapsTheRead_AcceptsIt(int count, string? error)
    {
        IReadOnlyDictionary<string, string?> errors = await RuleHarness.ErrorsAsync(
            new ValidatorBoxedReadRequest { Count = count },
            typeof(ValidatorBoxedReadValidator)
        );

        Assert.Equal(error, errors.GetValueOrDefault("count"));
    }

    [Fact]
    public void BuildRules_WhenCalledAgain_ReplacesTheRules()
    {
        ValidatorCountingValidator validator = new();

        validator.BuildRules();

        IReadOnlyList<IRequestValidationRule<ValidatorCountingRequest>> rules = validator.BuildRules();

        Assert.Equal(2, validator.RulesCalls);
        Assert.Equal("count", Assert.Single(rules).FieldName);
    }
}
