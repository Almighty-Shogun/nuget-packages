namespace AlmightyShogun.AspNet.RequestValidation.Tests;

// Implements the interface for any request and value, which contravariance lets it check a string property with.
public sealed class CustomRuleAnyValueRule : ICustomValidationRule<object, object>, IAsyncDisposable
{
    private readonly CustomRuleLog _log;

    public CustomRuleAnyValueRule(CustomRuleLog log)
    {
        _log = log;
    }

    public Task<ValidationRuleResult> ValidateAsync(object request, object? value, CancellationToken cancellationToken = default)
        => Task.FromResult(value is "reserved" ? ValidationRuleResult.Failure("validation.reserved") : ValidationRuleResult.Success());

    public ValueTask DisposeAsync()
    {
        _log.Entries.Add("disposed async");

        return ValueTask.CompletedTask;
    }
}
