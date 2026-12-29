namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class RequestValidatorThrowingValidator : Validator<RequestValidatorThrowingValidatorRequest>
{
    public const string Message = "The validator failed.";

    public RequestValidatorThrowingValidator() => throw new InvalidOperationException(Message);

    protected override void Rules() { }
}
