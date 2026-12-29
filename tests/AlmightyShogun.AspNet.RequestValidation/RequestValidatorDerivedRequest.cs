namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class RequestValidatorDerivedRequest : RequestValidatorBaseRequest
{
    [Required]
    public string? Code { get; init; }
}
