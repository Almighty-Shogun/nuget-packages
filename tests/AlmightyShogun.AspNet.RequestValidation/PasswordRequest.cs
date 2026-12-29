namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class PasswordRequest
{
    [Password(false, false, true, false)]
    public string? Pin { get; init; }

    [Password]
    public string? Full { get; init; }

    [PasswordMixed]
    public string? Mixed { get; init; }

    [PasswordSecure]
    public string? Secure { get; init; }

    [PasswordLetters]
    public string? Letters { get; init; }

    [PasswordNumbers]
    public string? Numbers { get; init; }

    [PasswordSymbols]
    public string? Symbols { get; init; }

    [Password(true, true, true, false)]
    public string? NoSymbols { get; init; }
}
