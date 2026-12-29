namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class RequestValidatorTests
{
    [Fact]
    public async Task ValidateAsync_WhenTheRequestIsNull_ReportsNothing()
    {
        Assert.Empty(await RuleHarness.ErrorsAsync<PipelineSignupRequest>(null!));
    }

    [Fact]
    public async Task ValidateAsync_WhenTheTypeDeclaresNoRules_ReportsNothing()
    {
        Assert.Empty(await RuleHarness.ErrorsAsync(new PipelineItem()));
    }

    [Fact]
    public async Task ValidateAsync_WhenSeveralFieldsFail_ReportsEachFieldsFirstFailure()
    {
        IReadOnlyDictionary<string, string?> errors = await RuleHarness.ErrorsAsync(new PipelineSignupRequest { DisplayName = "ab" });

        Assert.Equal("validation.required", errors["email"]);
        Assert.Equal("validation.min.string(3)", errors["display_name"]);
    }

    [Fact]
    public async Task ValidateAsync_WhenAttributesAndAValidatorDeclareRules_RunsTheAttributeRulesFirst()
    {
        IReadOnlyDictionary<string, string?> errors = await RuleHarness.ErrorsAsync(
            new RequestValidatorMergedRequest { Name = "ab12cd" },
            typeof(RequestValidatorMergedRequestValidator)
        );

        Assert.Equal("validation.max.string(3)", errors["name"]);
    }

    [Fact]
    public async Task ValidateAsync_WhenAValidatorAddsAPresenceRule_RunsItBeforeTheAttributeRules()
    {
        IReadOnlyDictionary<string, string?> errors = await RuleHarness.ErrorsAsync(
            new RequestValidatorMergedRequest(),
            typeof(RequestValidatorMergedRequestValidator)
        );

        Assert.Equal("validation.required", errors["name"]);
    }

    [Fact]
    public async Task ValidateAsync_WhenTheValidatorRulesPass_ReportsNothing()
    {
        IReadOnlyDictionary<string, string?> errors = await RuleHarness.ErrorsAsync(
            new RequestValidatorMergedRequest { Name = "abc" },
            typeof(RequestValidatorMergedRequestValidator)
        );

        Assert.Empty(errors);
    }

    [Fact]
    public async Task ValidateAsync_WhenABasePropertyCarriesAttributes_ValidatesThemOnTheDerivedType()
    {
        IReadOnlyDictionary<string, string?> errors = await RuleHarness.ErrorsAsync(new RequestValidatorDerivedRequest());

        Assert.Equal("validation.required", errors["name"]);
        Assert.Equal("validation.required", errors["code"]);
    }

    [Fact]
    public async Task ValidateAsync_WhenAValidatorNamesABaseType_DoesNotCoverTheDerivedType()
    {
        IReadOnlyDictionary<string, string?> errors = await RuleHarness.ErrorsAsync(
            new RequestValidatorDerivedRequest { Name = "a", Code = "b" },
            typeof(RequestValidatorBaseRequestValidator)
        );

        IReadOnlyDictionary<string, string?> baseErrors = await RuleHarness.ErrorsAsync(
            new RequestValidatorBaseRequest { Name = "a" },
            typeof(RequestValidatorBaseRequestValidator)
        );

        Assert.Empty(errors);
        Assert.Equal("validation.min.string(5)", baseErrors["name"]);
    }

    [Fact]
    public async Task ValidateAsync_WhenAPropertyGetterThrows_PropagatesTheExceptionUnwrapped()
    {
        InvalidOperationException exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => RuleHarness.ErrorsAsync(new RequestValidatorThrowingRequest())
        );

        Assert.Equal(RequestValidatorThrowingRequest.Message, exception.Message);
    }

    [Fact]
    public async Task ValidateAsync_WhenAValidatorConstructorThrows_PropagatesTheExceptionUnwrapped()
    {
        InvalidOperationException exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => RuleHarness.ErrorsAsync(new RequestValidatorThrowingValidatorRequest(), typeof(RequestValidatorThrowingValidator))
        );

        Assert.Equal(RequestValidatorThrowingValidator.Message, exception.Message);
    }

    [Fact]
    public async Task ValidateAsync_WhenAJsonPropertyNameIsDeclared_KeysTheErrorByIt()
    {
        IReadOnlyDictionary<string, string?> errors = await RuleHarness.ErrorsAsync(
            new RequestValidatorRenamedRequest(),
            typeof(RequestValidatorRenamedRequestValidator)
        );

        Assert.Equal("validation.required", errors["first_name"]);
        Assert.Equal("validation.required", errors["lastName"]);
    }
}
