namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class UserSessionTests
{
    [Theory]
    [InlineData(false, 1, true)]
    [InlineData(true, 1, false)]
    [InlineData(false, -1, false)]
    public void IsActive_WhenRevokedOrExpired_IsFalse(bool isRevoked, int expiresInMinutes, bool isActive)
    {
        UserSession session = new() { IsRevoked = isRevoked, ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(expiresInMinutes) };

        Assert.Equal(isActive, session.IsActive);
        Assert.Equal(expiresInMinutes < 0, session.IsExpired);
    }
}
