namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public class RequestValidatorBaseRequest
{
    [Required]
    public string? Name { get; init; }
}
