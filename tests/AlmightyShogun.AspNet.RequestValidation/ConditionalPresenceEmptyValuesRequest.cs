namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ConditionalPresenceEmptyValuesRequest
{
    public string? Mode { get; init; }

    [RequiredIf("Mode")]
    public string? Value { get; init; }
}
