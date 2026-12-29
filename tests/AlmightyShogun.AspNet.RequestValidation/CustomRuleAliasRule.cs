namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class CustomRuleAliasRule : ICustomValidationRule<CustomRuleRequest, string>
{
    public Task<ValidationRuleResult> ValidateAsync(CustomRuleRequest request, string? value, CancellationToken cancellationToken = default)
        => Task.FromResult(value is "admin" ? ValidationRuleResult.Failure("validation.alias", value) : ValidationRuleResult.Success());
}
