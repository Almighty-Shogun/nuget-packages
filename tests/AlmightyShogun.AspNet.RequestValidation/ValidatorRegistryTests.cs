namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ValidatorRegistryTests
{
    [Fact]
    public void Constructor_WhenTwoValidatorsNameOneRequest_ThrowsNamingBoth()
    {
        Type first = EmittedValidators.Create<PipelineItem>("FirstItemValidator");
        Type second = EmittedValidators.Create<PipelineItem>("SecondItemValidator");

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => new ValidatorRegistry([new FakeAssembly(first, second)])
        );

        Assert.Contains("'PipelineItem'", exception.Message);
        Assert.Contains(first.Name, exception.Message);
        Assert.Contains(second.Name, exception.Message);
    }

    [Fact]
    public void Constructor_WhenTheSameRequestHasValidatorsInTwoAssemblies_Throws()
    {
        Type first = EmittedValidators.Create<PipelineItem>("FirstItemValidator");
        Type second = EmittedValidators.Create<PipelineItem>("SecondItemValidator");

        Assert.Throws<InvalidOperationException>(() => new ValidatorRegistry([new FakeAssembly(first), new FakeAssembly(second)]));
    }

    [Fact]
    public void Constructor_WhenAValidatorHasNoPublicParameterlessConstructor_ThrowsNamingIt()
    {
        Type validator = EmittedValidators.Create<PipelineItem>("InjectedValidator", true);

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => new ValidatorRegistry([new FakeAssembly(validator)])
        );

        Assert.Contains(validator.Name, exception.Message);
        Assert.Contains("parameterless constructor", exception.Message);
    }

    [Fact]
    public void Constructor_WhenTypesAreNotValidators_IgnoresThem()
    {
        ValidatorRegistry registry = new([new FakeAssembly(typeof(PipelineItem), typeof(ValidatorRegistryTests), typeof(Validator<>))]);

        Assert.False(registry.HasValidator(typeof(PipelineItem)));
    }

    [Fact]
    public void HasValidator_WhenAValidatorDerivesFromAnotherValidatorType_FindsItsRequest()
    {
        ValidatorRegistry registry = new([new FakeAssembly(typeof(PipelineFluentRequestValidator))]);

        Assert.True(registry.HasValidator(typeof(PipelineFluentRequest)));
        Assert.False(registry.HasValidator(typeof(PipelineSignupRequest)));
    }

    [Fact]
    public void BuildRules_WhenTheRequestHasNoValidator_ReturnsNoRules()
    {
        Assert.Empty(new ValidatorRegistry([]).BuildRules<PipelineFluentRequest>());
    }

    [Fact]
    public void BuildRules_WhenTheRequestHasAValidator_ReturnsItsRules()
    {
        ValidatorRegistry registry = new([new FakeAssembly(typeof(PipelineFluentRequestValidator))]);

        Assert.Equal("name", Assert.Single(registry.BuildRules<PipelineFluentRequest>()).FieldName);
    }
}
