namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class CompleteForgotPasswordRequestTests
{
    [Fact]
    public void ToString_WhenCalled_HidesTheTokenAndPasswords()
    {
        CompleteForgotPasswordRequest request = new() { Token = "reset-token", NewPassword = "Secret-Password-1", ConfirmPassword = "Secret-Password-2" };

        string text = request.ToString();

        Assert.DoesNotContain("reset-token", text);
        Assert.DoesNotContain("Secret-Password", text);
    }

    [Fact]
    public async Task Validation_WhenTheTokenIsMissingAndTheConfirmationDiffers_RejectsBoth()
        => Assert.Equal(["confirmPassword", "token"], await RequestValidationApi.RejectedFieldsAsync<CompleteForgotPasswordRequest>(new
        {
            newPassword = CredentialsHost.Password,
            confirmPassword = "Different-Horse-9"
        }));
}
