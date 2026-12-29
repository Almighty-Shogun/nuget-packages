namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ConditionalPresenceUnknownFieldRequest
{
    [RequiredIf("Unknown", "on")]
    public string? Value { get; init; }
}
