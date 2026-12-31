namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class ForgotPasswordRequestTests
{
    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    public async Task Validation_WhenTheEmailIsMissingOrInvalid_RejectsIt(string email)
        => Assert.Equal(["email"], await RequestValidationApi.RejectedFieldsAsync<ForgotPasswordRequest>(new { email }));
}
