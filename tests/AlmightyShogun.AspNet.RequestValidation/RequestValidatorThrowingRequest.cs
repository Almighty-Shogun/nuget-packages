namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class RequestValidatorThrowingRequest
{
    public const string Message = "The getter failed.";

    [Required]
    public string Name => throw new InvalidOperationException(Message);
}
