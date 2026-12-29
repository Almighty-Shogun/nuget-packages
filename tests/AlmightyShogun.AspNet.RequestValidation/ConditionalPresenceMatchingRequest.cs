using System.Text.Json.Serialization;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

// Attribute field names resolve by declared or JSON name, case-insensitively; attribute values compare without conversion.
public sealed class ConditionalPresenceMatchingRequest
{
    public long Count { get; init; }

    [JsonPropertyName("plan_mode")]
    public string? Mode { get; init; }

    [RequiredIf("Count", 1)]
    public string? ByInt { get; init; }

    [RequiredIf("Count", 1L)]
    public string? ByLong { get; init; }

    [RequiredIf("PLAN_MODE", "on")]
    public string? ByJsonName { get; init; }

    [RequiredIf("MODE", "on")]
    public string? ByDeclaredName { get; init; }
}
