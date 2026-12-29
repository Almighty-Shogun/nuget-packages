namespace AlmightyShogun.AspNet.RequestValidation.Tests;

// Records what the custom rules of one test did; each test registers its own instance.
public sealed class CustomRuleLog
{
    public List<string> Entries { get; } = [];

    public CancellationToken LastToken { get; set; }
}
