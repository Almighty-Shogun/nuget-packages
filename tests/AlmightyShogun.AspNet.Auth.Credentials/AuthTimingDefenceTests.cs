using Microsoft.AspNetCore.Identity;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class AuthTimingDefenceTests
{
    // The decoy hash is a real hash of "decoy", so an unknown user's sign-in spends the same verification a known user's does.
    [Theory]
    [InlineData("decoy", PasswordVerificationResult.Success)]
    [InlineData(CredentialsHost.Password, PasswordVerificationResult.Failed)]
    [InlineData("", PasswordVerificationResult.Failed)]
    public void SpendVerification_WhenAPasswordIsGiven_VerifiesItAgainstTheDecoyHash(string password, PasswordVerificationResult expected)
    {
        Assert.Equal(expected, AuthTimingDefence.SpendVerification(password));
    }
}
