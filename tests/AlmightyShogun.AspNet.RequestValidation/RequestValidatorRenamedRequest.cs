using System.Text.Json.Serialization;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class RequestValidatorRenamedRequest
{
    [Required]
    [JsonPropertyName("first_name")]
    public string? FirstName { get; init; }

    public string? LastName { get; init; }
}
