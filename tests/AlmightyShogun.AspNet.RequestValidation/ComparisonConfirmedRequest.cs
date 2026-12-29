namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ComparisonConfirmedRequest
{
    [Confirmed("RepeatPin")]
    public string? Pin { get; init; }

    [Confirmed]
    public string? Password { get; init; }

    public string? RepeatPin { get; init; }

    public string? PasswordConfirmation { get; init; }
}
