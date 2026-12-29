namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class DescriberFluentRequest
{
    [Required]
    public string? Name { get; init; }

    public string? Email { get; init; }
}
