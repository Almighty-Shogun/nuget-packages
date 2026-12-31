namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class CompleteEmailVerificationRequestTests
{
    [Fact]
    public void ToString_WhenCalled_HidesTheToken()
        => Assert.DoesNotContain("verification-token", new CompleteEmailVerificationRequest { Token = "verification-token" }.ToString());

    [Fact]
    public async Task Validation_WhenTheTokenIsMissing_RejectsIt()
        => Assert.Equal(["token"], await RequestValidationApi.RejectedFieldsAsync<CompleteEmailVerificationRequest>(new { }));
}
