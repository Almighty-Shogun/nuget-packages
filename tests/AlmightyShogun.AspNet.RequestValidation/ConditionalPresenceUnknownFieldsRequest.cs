namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ConditionalPresenceUnknownFieldsRequest
{
    public string? Other { get; init; }

    [RequiredWith("Other", "Unknown")]
    public string? Value { get; init; }
}
