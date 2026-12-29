using System.Text.Json.Serialization;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class DescriberConflictRequest
{
    [Required]
    public string? Email { get; init; }

    [Required]
    [JsonPropertyName("email")]
    public string? ContactEmail { get; init; }
}
