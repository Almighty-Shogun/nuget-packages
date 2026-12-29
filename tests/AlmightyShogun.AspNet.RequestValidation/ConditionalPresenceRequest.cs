using System.Text.Json.Serialization;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ConditionalPresenceRequest
{
    public int? Count { get; init; }

    [JsonPropertyName("plan_mode")]
    public string? Mode { get; init; }

    public object? First { get; init; }

    public string? Value { get; init; }

    public object? Second { get; init; }
}
