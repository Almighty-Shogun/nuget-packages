using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class DescriberSignupRequest
{
    [Regex("^[a-z0-9]+$", RegexOptions.None, "lowercase letters and digits only")]
    public string? Username { get; init; }

    [Min(2)]
    [Required]
    [JsonPropertyName("display_name")]
    public string? DisplayName { get; init; }

    [In("red", "green")]
    public string? Color { get; init; }

    [Regex("^x$", RegexOptions.IgnoreCase)]
    public string? Pattern { get; init; }

    public string? Note { get; init; }
}
