namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class ChangePasswordRequestTests
{
    [Fact]
    public async Task Validation_WhenTheConfirmationDiffers_RejectsIt()
        => Assert.Equal(["confirmPassword"], await RequestValidationApi.RejectedFieldsAsync<ChangePasswordRequest>(new
        {
            currentPassword = "anything",
            newPassword = CredentialsHost.Password,
            confirmPassword = "Different-Horse-9"
        }));

    [Fact]
    public async Task Validation_WhenTheFieldsAreValid_PassesTheRequest()
        => Assert.Empty(await RequestValidationApi.RejectedFieldsAsync<ChangePasswordRequest>(new
        {
            currentPassword = "anything",
            newPassword = CredentialsHost.Password,
            confirmPassword = CredentialsHost.Password
        }));
}
