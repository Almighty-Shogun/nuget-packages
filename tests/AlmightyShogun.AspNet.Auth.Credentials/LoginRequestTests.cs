namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class LoginRequestTests
{
    [Fact]
    public void ToString_WhenCalled_HidesThePassword()
    {
        LoginRequest request = new() { Identifier = "ada", Password = "Secret-Password-1" };

        Assert.DoesNotContain("Secret-Password-1", request.ToString());
        Assert.Contains("ada", request.ToString());
    }

    [Fact]
    public async Task Validation_WhenTheFieldsAreMissing_RejectsBoth()
        => Assert.Equal(["identifier", "password"], await RequestValidationApi.RejectedFieldsAsync<LoginRequest>(new { }));

    [Fact]
    public async Task Validation_WhenTheFieldsArePresent_PassesTheRequest()
        => Assert.Empty(await RequestValidationApi.RejectedFieldsAsync<LoginRequest>(new { identifier = "ada", password = "x" }));
}
