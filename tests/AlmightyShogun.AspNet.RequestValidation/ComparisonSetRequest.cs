namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ComparisonSetRequest
{
    [In(1, 2)]
    public long Count { get; init; }

    [In("1", "2")]
    public int? Level { get; init; }

    [In("admin", "editor")]
    public string? Role { get; init; }

    [In(0.1)]
    public float? Ratio { get; init; }

    [In(0.1, 0.25)]
    public decimal? Price { get; init; }

    [In("8a4e2b8c-1d0f-4c47-9f3e-6c2a5b7d9e01")]
    public Guid? TenantId { get; init; }

    [NotIn("admin", "system")]
    public string? Username { get; init; }

    [In("2026-07-20T10:00:00")]
    public DateTime? StartsAt { get; init; }

    [In("Green", 2)]
    public ComparisonColor? Color { get; init; }

    [In("2026-07-20T10:00:00+02:00")]
    public DateTimeOffset? EndsAt { get; init; }
}
