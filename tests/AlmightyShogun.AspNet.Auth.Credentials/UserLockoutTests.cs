namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class UserLockoutTests
{
    [Theory]
    [InlineData(null, false)]
    [InlineData(-1, false)]
    [InlineData(1, true)]
    public void IsLocked_WhenTheLockoutEndIsUnsetPastOrFuture_IsTrueOnlyForTheFuture(int? lockoutEndMinutes, bool isLocked)
    {
        UserLockout lockout = new() { LockoutEnd = lockoutEndMinutes is { } minutes ? DateTimeOffset.UtcNow.AddMinutes(minutes) : null };

        Assert.Equal(isLocked, lockout.IsLocked);
    }
}
