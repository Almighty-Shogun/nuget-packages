namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ComparisonCollectionRequest
{
    [InArray("AllowedRoles")]
    public string? Role { get; init; }

    [Distinct]
    public int[]? RoleIds { get; init; }

    public string[]? AllowedRoles { get; init; }

    [RequiredArrayKeys("street", "city")]
    public Dictionary<string, string>? Address { get; init; }

    [InArrayKeys("theme", "locale")]
    public Dictionary<string, string>? Settings { get; init; }
}
