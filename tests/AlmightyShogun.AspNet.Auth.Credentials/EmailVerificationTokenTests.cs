namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class EmailVerificationTokenTests
{
    [Theory]
    [InlineData(false, 1, true)]
    [InlineData(true, 1, false)]
    [InlineData(false, -1, false)]
    public void IsActive_WhenUsedOrExpired_IsFalse(bool used, int expiresInMinutes, bool isActive)
    {
        EmailVerificationToken token = new()
        {
            UsedAt = used ? DateTimeOffset.UtcNow : null,
            ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(expiresInMinutes)
        };

        Assert.Equal(isActive, token.IsActive);
    }
}
