namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ConditionalPresenceUnknownStateFieldRequest
{
    [ProhibitedIfAccepted("Unknown")]
    public string? Value { get; init; }
}
