using System.Text.Json.Serialization;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class PipelineSignupRequest
{
    [Email]
    [Required]
    public string? Email { get; init; }

    [Min(3)]
    [JsonPropertyName("display_name")]
    public string? DisplayName { get; init; }

    public int Count { get; init; }

    public List<PipelineItem>? Items { get; init; }
}
