namespace AlmightyShogun.AspNet.RequestValidation.Tests;

// Fails "taken" with validation.unique, and logs its creation, use and disposal.
public sealed class CustomRuleUniqueRule : ICustomValidationRule<CustomRuleRequest, string>, IDisposable
{
    private readonly CustomRuleLog _log;

    public CustomRuleUniqueRule(CustomRuleLog log)
    {
        _log = log;
        _log.Entries.Add("created");
    }

    public Task<ValidationRuleResult> ValidateAsync(CustomRuleRequest request, string? value, CancellationToken cancellationToken = default)
    {
        _log.Entries.Add($"validated {value}");
        _log.LastToken = cancellationToken;

        ValidationRuleResult result = value is "taken"
            ? ValidationRuleResult.Failure("validation.unique", value)
            : ValidationRuleResult.Success();

        return Task.FromResult(result);
    }

    public void Dispose() => _log.Entries.Add("disposed");
}
