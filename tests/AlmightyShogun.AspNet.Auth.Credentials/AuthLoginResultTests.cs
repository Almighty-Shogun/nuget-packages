namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class AuthLoginResultTests
{
    [Theory]
    [InlineData("challenge", true)]
    [InlineData(null, false)]
    public void RequiresTwoFactor_WhenAChallengeIsOrIsNotSet_ReportsIt(string? challenge, bool requiresTwoFactor)
    {
        AuthLoginResult<TestUser> result = new() { User = new TestUser { Username = "ada", Email = "ada@example.com" }, Challenge = challenge };

        Assert.Equal(requiresTwoFactor, result.RequiresTwoFactor);
    }
}
