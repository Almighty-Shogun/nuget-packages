namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class CustomRuleFluentRule(CustomRuleLog log) : ICustomValidationRule<CustomRuleFluentRequest, string?>
{
    public Task<ValidationRuleResult> ValidateAsync(
        CustomRuleFluentRequest request,
        string? value,
        CancellationToken cancellationToken = default
    )
    {
        log.Entries.Add($"fluent {value}");

        ValidationRuleResult result = value is "taken@example.com"
            ? ValidationRuleResult.Failure("validation.unique")
            : ValidationRuleResult.Success();

        return Task.FromResult(result);
    }
}
