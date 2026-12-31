namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class RegisterRequestTests
{
    [Fact]
    public void ToString_WhenCalled_HidesThePassword()
    {
        RegisterRequest request = new() { Username = "ada", Email = "ada@example.com", Password = "Secret-Password-1" };

        Assert.DoesNotContain("Secret-Password-1", request.ToString());
        Assert.Contains("ada@example.com", request.ToString());
    }

    [Fact]
    public async Task Validation_WhenTheEmailIsInvalidAndThePasswordShort_RejectsBoth()
        => Assert.Equal(
            ["email", "password"],
            await RequestValidationApi.RejectedFieldsAsync<RegisterRequest>(new { username = "ada", email = "not-an-email", password = "Ab1!" })
        );

    [Fact]
    public async Task Validation_WhenTheFieldsAreValid_PassesTheRequest()
        => Assert.Empty(await RequestValidationApi.RejectedFieldsAsync<RegisterRequest>(new
        {
            username = "ada",
            email = "ada@example.com",
            password = CredentialsHost.Password
        }));
}
