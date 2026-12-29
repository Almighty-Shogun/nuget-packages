namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class StringsAttributeRequest
{
    [Alpha]
    public string? Alpha { get; init; }

    [Ascii]
    public string? Ascii { get; init; }

    [EndsWith(".jpg", ".png")]
    public string? EndsWith { get; init; }

    [Contains("admin", "editor")]
    public string? Contains { get; init; }

    [AlphaDash]
    public string? AlphaDash { get; init; }

    [Lowercase]
    public string? Lowercase { get; init; }

    [Uppercase]
    public string? Uppercase { get; init; }

    [StartsWith("ORD-", "INV-")]
    public string? StartsWith { get; init; }

    [DoesNotContain("password", "secret")]
    public List<string>? Tags { get; init; }

    [Contains("admin", "editor")]
    public List<string>? Roles { get; init; }

    [AlphaNumeric]
    public string? AlphaNumeric { get; init; }

    [DoesNotEndWith(".tmp", ".bak")]
    public string? DoesNotEndWith { get; init; }

    [DoesNotContain("password", "secret")]
    public string? DoesNotContain { get; init; }

    [DoesNotStartWith("admin", "system")]
    public string? DoesNotStartWith { get; init; }
}
