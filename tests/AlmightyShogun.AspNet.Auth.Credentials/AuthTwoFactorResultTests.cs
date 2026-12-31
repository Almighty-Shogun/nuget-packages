namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class AuthTwoFactorResultTests
{
    [Fact]
    public void ToString_WhenCalled_HidesTheSecretAndTheUriThatCarriesIt()
    {
        AuthTwoFactorResult result = new() { Secret = "JBSWY3DPEHPK3PXP", Uri = "otpauth://totp/App:ada?secret=JBSWY3DPEHPK3PXP" };

        string text = result.ToString();

        Assert.DoesNotContain("JBSWY3DPEHPK3PXP", text);
        Assert.DoesNotContain("otpauth://", text);
    }
}
