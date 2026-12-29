using System.Security.Claims;

namespace AlmightyShogun.AspNet.Auth.Tests;

public sealed class AppAudienceTests
{
    [Theory]
    [InlineData("aud")]
    [InlineData("http://schemas.microsoft.com/identity/claims/audience")]
    public void Matches_WhenAnAudienceClaimEqualsTheApp_ReturnsTrue(string claimType)
    {
        ClaimsPrincipal principal = Principal(new Claim(claimType, "other"), new Claim(claimType, "api"));

        Assert.True(AppAudience.Matches(principal, "api"));
    }

    [Fact]
    public void Matches_WhenTheAudienceDiffersInCase_ReturnsFalse()
    {
        Assert.False(AppAudience.Matches(Principal(new Claim("aud", "API")), "api"));
    }

    [Fact]
    public void Matches_WhenOnlyAnotherClaimTypeCarriesTheApp_ReturnsFalse()
    {
        Assert.False(AppAudience.Matches(Principal(new Claim("app", "api"), new Claim("aud", "admin")), "api"));
    }

    [Fact]
    public void Matches_WhenThePrincipalIsNull_ReturnsFalse()
    {
        Assert.False(AppAudience.Matches(null, "api"));
    }

    private static ClaimsPrincipal Principal(params Claim[] claims) => new(new ClaimsIdentity(claims, "test"));
}
