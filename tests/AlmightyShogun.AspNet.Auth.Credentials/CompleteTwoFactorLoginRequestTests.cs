namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class CompleteTwoFactorLoginRequestTests
{
    [Fact]
    public void ToString_WhenCalled_HidesTheChallengeAndCode()
    {
        CompleteTwoFactorLoginRequest request = new() { Challenge = "challenge-token", Code = "123456" };

        string text = request.ToString();

        Assert.DoesNotContain("challenge-token", text);
        Assert.DoesNotContain("123456", text);
    }

    [Fact]
    public async Task Validation_WhenTheFieldsAreMissing_RejectsBoth()
        => Assert.Equal(["challenge", "code"], await RequestValidationApi.RejectedFieldsAsync<CompleteTwoFactorLoginRequest>(new { }));
}
