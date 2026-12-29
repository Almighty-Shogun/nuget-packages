namespace AlmightyShogun.AspNet.RequestValidation.Tests;

// A lone null is the single value null, which a non-nullable property never holds.
public sealed class ConditionalPresenceNonNullableRequest
{
    public int Count { get; init; }

    public bool Enabled { get; init; }

    public string? Target { get; init; }

    [RequiredIf("Count", null)]
    public string? RequiredIfCount => Target;

    [RequiredIf("Enabled", null)]
    public string? RequiredIfEnabled => Target;

    [RequiredUnless("Count", null)]
    public string? RequiredUnlessCount => Target;

    [RequiredUnless("Enabled", null)]
    public string? RequiredUnlessEnabled => Target;
}
