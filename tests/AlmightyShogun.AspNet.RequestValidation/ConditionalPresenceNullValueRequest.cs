namespace AlmightyShogun.AspNet.RequestValidation.Tests;

// A lone null binds as the params array itself, not as one null value.
public sealed class ConditionalPresenceNullValueRequest
{
    public string? Mode { get; init; }

    public string? Target { get; init; }

    [MissingIf("Mode", null)]
    public string? MissingIf => Target;

    [PresentIf("Mode", null)]
    public string? PresentIf => Target;

    [RequiredIf("Mode", null)]
    public string? RequiredIf => Target;

    [ProhibitedIf("Mode", null)]
    public string? ProhibitedIf => Target;

    [MissingUnless("Mode", null)]
    public string? MissingUnless => Target;

    [PresentUnless("Mode", null)]
    public string? PresentUnless => Target;

    [RequiredUnless("Mode", null)]
    public string? RequiredUnless => Target;

    [ProhibitedUnless("Mode", null)]
    public string? ProhibitedUnless => Target;
}
