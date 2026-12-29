namespace AlmightyShogun.AspNet.RequestValidation.Tests;

// Every presence attribute reads the same value, so one request shows how each treats it.
public sealed class PresenceAttributeRequest
{
    public string? Value { get; init; }

    [Filled]
    public string? Filled => Value;

    [Missing]
    public string? Missing => Value;

    [Present]
    public string? Present => Value;

    [Required]
    public string? Required => Value;

    [Prohibited]
    public string? Prohibited => Value;
}
