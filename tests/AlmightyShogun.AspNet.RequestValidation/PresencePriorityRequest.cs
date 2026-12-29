namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class PresencePriorityRequest
{
    [Min(3)]
    public string? Value { get; init; }

    [Min(3)]
    [Prohibited]
    public string? Other { get; init; }
}
