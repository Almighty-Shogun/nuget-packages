namespace AlmightyShogun.AspNet.RequestValidation.Tests;

// Every conditional presence attribute reads Target and depends on Mode, Flag, First and Second, so one request shows how
// each reacts to the same state.
public sealed class ConditionalPresenceAttributeRequest
{
    public object? Flag { get; init; }

    public string? Mode { get; init; }

    public string? First { get; init; }

    [PresentIf("Mode", "on")]
    public string? PresentIf => Target;

    [MissingIf("Mode", "on")]
    public string? MissingIf => Target;

    [Prohibits("First", "Second")]
    public string? Prohibits => Target;

    public string? Second { get; init; }

    public string? Target { get; init; }

    [RequiredIf("Mode", "on")]
    public string? RequiredIf => Target;

    [PresentWith("First", "Second")]
    public string? PresentWith => Target;

    [MissingWith("First", "Second")]
    public string? MissingWith => Target;

    [RequiredWith("First", "Second")]
    public string? RequiredWith => Target;

    [ProhibitedIf("Mode", "on")]
    public string? ProhibitedIf => Target;

    [PresentUnless("Mode", "on")]
    public string? PresentUnless => Target;

    [MissingUnless("Mode", "on")]
    public string? MissingUnless => Target;

    [RequiredUnless("Mode", "on")]
    public string? RequiredUnless => Target;

    [PresentWithAll("First", "Second")]
    public string? PresentWithAll => Target;

    [MissingWithAll("First", "Second")]
    public string? MissingWithAll => Target;

    [RequiredWithAll("First", "Second")]
    public string? RequiredWithAll => Target;

    [RequiredWithout("First", "Second")]
    public string? RequiredWithout => Target;

    [ProhibitedUnless("Mode", "on")]
    public string? ProhibitedUnless => Target;

    [RequiredIfAccepted("Flag")]
    public string? RequiredIfAccepted => Target;

    [RequiredIfDeclined("Flag")]
    public string? RequiredIfDeclined => Target;

    [RequiredWithoutAll("First", "Second")]
    public string? RequiredWithoutAll => Target;

    [ProhibitedIfAccepted("Flag")]
    public string? ProhibitedIfAccepted => Target;

    [ProhibitedIfDeclined("Flag")]
    public string? ProhibitedIfDeclined => Target;
}
