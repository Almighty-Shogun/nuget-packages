using System.Security.Claims;

namespace AlmightyShogun.AspNet.Auth.Tests;

public sealed class ClaimsPrincipalExtensionsTests
{
    private static readonly Guid _userId = Guid.Parse("0195f0c8-9a1e-7d3f-8b21-5c9a4e2f7d10");

    private static readonly Guid _otherUserId = Guid.Parse("0195f0c8-9a1e-7d3f-8b21-5c9a4e2f7d11");

    [Theory]
    [InlineData(AuthClaimTypes.UserId)]
    [InlineData(ClaimTypes.NameIdentifier)]
    public void TryGetCurrentUserId_WhenAUserIdClaimIsAGuid_ReturnsIt(string claimType)
    {
        Assert.Equal(_userId, Principal(new Claim(claimType, _userId.ToString())).TryGetCurrentUserId());
    }

    [Fact]
    public void TryGetCurrentUserId_WhenBothClaimsAreSet_PrefersTheUserIdClaim()
    {
        ClaimsPrincipal principal = Principal(
            new Claim(ClaimTypes.NameIdentifier, _otherUserId.ToString()),
            new Claim(AuthClaimTypes.UserId, _userId.ToString())
        );

        Assert.Equal(_userId, principal.TryGetCurrentUserId());
    }

    [Fact]
    public void TryGetCurrentUserId_WhenTheUserIdClaimIsNotAGuid_ReturnsNullWithoutFallingBack()
    {
        ClaimsPrincipal principal = Principal(
            new Claim(AuthClaimTypes.UserId, "not-a-guid"),
            new Claim(ClaimTypes.NameIdentifier, _userId.ToString())
        );

        Assert.Null(principal.TryGetCurrentUserId());
    }

    [Theory]
    [InlineData("")]
    [InlineData("42")]
    [InlineData("not-a-guid")]
    public void TryGetCurrentUserId_WhenTheClaimIsNotAGuid_ReturnsNull(string value)
    {
        Assert.Null(Principal(new Claim(AuthClaimTypes.UserId, value)).TryGetCurrentUserId());
    }

    [Fact]
    public void TryGetCurrentUserId_WhenNoUserIdClaimIsSet_ReturnsNull()
    {
        Assert.Null(Principal(new Claim(AuthClaimTypes.Permission, "users.read")).TryGetCurrentUserId());
        Assert.Null(new ClaimsPrincipal().TryGetCurrentUserId());
    }

    [Fact]
    public void GetCurrentUserId_WhenAUserIdClaimIsAGuid_ReturnsIt()
    {
        Assert.Equal(_userId, Principal(new Claim(AuthClaimTypes.UserId, _userId.ToString())).GetCurrentUserId());
    }

    [Theory]
    [InlineData(AuthClaimTypes.Permission, "users.read")]
    [InlineData(AuthClaimTypes.UserId, "not-a-guid")]
    public void GetCurrentUserId_WhenNoUsableUserIdClaimIsSet_ThrowsMissingUserIdClaimException(string claimType, string value)
    {
        Assert.Throws<MissingUserIdClaimException>(() => Principal(new Claim(claimType, value)).GetCurrentUserId());
    }

    private static ClaimsPrincipal Principal(params Claim[] claims) => new(new ClaimsIdentity(claims, "test"));
}
