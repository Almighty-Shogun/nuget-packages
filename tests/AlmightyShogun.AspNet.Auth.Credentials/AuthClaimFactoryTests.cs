using System.Security.Claims;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class AuthClaimFactoryTests
{
    [Fact]
    public void Create_WhenCalled_IssuesTheUserIdUsernameNameIdentifierAndRoleClaims()
    {
        TestUser user = new() { Username = "ada", Email = "ada@example.com", Role = "Admin" };

        List<Claim> claims = AuthClaimFactory.Create(user, null);

        Assert.Equal(user.Identifier.ToString(), Assert.Single(claims, claim => claim.Type is AuthClaimTypes.UserId).Value);
        Assert.Equal("ada", Assert.Single(claims, claim => claim.Type is "username").Value);
        Assert.Equal(user.Identifier.ToString(), Assert.Single(claims, claim => claim.Type is ClaimTypes.NameIdentifier).Value);
        Assert.Equal("Admin", Assert.Single(claims, claim => claim.Type is ClaimTypes.Role).Value);
    }

    [Fact]
    public void Create_WhenNoApplicationIsGiven_IssuesEveryPermissionAsStored()
    {
        TestUser user = new() { Username = "ada", Email = "ada@example.com", Permissions = ["app:read", "admin:write", "list"] };

        Assert.Equal(["app:read", "admin:write", "list"], Permissions(AuthClaimFactory.Create(user, null)));
    }

    // A permission belongs to an application by its prefix, in any case; the claim carries it without the prefix.
    [Fact]
    public void Create_WhenAnApplicationIsGiven_IssuesOnlyItsPermissionsWithoutThePrefix()
    {
        TestUser user = new()
        {
            Username = "ada",
            Email = "ada@example.com",
            Permissions = ["app:read", "admin:write", "APP:list", "application:delete", "app", "read"]
        };

        Assert.Equal(["read", "list"], Permissions(AuthClaimFactory.Create(user, "app")));
    }

    [Fact]
    public void Create_WhenTheUserHasNoPermissions_IssuesNoPermissionClaim()
    {
        TestUser user = new() { Username = "ada", Email = "ada@example.com" };

        Assert.Empty(Permissions(AuthClaimFactory.Create(user, "app")));
        Assert.Equal(4, AuthClaimFactory.Create(user, null).Count);
    }

    private static List<string> Permissions(List<Claim> claims)
        => claims.Where(claim => claim.Type is AuthClaimTypes.Permission).Select(claim => claim.Value).ToList();
}
