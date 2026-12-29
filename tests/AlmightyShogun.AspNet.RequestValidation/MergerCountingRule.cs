namespace AlmightyShogun.AspNet.RequestValidation.Tests;

// Logs every run, so a test sees how often a rule declared more than once is checked.
public sealed class MergerCountingRule(CustomRuleLog log) : ICustomValidationRule<object, object>
{
    public Task<ValidationRuleResult> ValidateAsync(object request, object? value, CancellationToken cancellationToken = default)
    {
        log.Entries.Add("counted");

        return Task.FromResult(ValidationRuleResult.Success());
    }
}
