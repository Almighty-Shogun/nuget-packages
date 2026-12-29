namespace AlmightyShogun.AspNet.RequestValidation.Tests;

// Fluent Confirmed() targets: Code has both confirmation names, Secret only a differently cased one.
public sealed class ComparisonConfirmationRequest
{
    public string? Pin { get; init; }

    public string? Code { get; init; }

    public string? Secret { get; init; }

    public string? Password { get; init; }

    public string? RepeatPin { get; init; }

    public string? ConfirmPin { get; init; }

    public string? ConfirmCode { get; init; }

    public string? CodeConfirmation { get; init; }

    public string? Secretconfirmation { get; init; }

    public string? PasswordConfirmation { get; init; }
}
