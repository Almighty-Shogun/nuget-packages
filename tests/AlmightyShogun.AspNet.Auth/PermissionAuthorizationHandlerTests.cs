using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;

namespace AlmightyShogun.AspNet.Auth.Tests;

public sealed class PermissionAuthorizationHandlerTests
{
    [Theory]
    [InlineData("users.read", "users.read")]
    [InlineData("USERS.READ", "users.read")]
    [InlineData("users.*", "users.read")]
    [InlineData("users.*", "users.read.all")]
    [InlineData("Users.*", "users.read")]
    [InlineData("users.*", "users.*")]
    [InlineData("orders.read,users.read", "users.read")]
    public async Task HandleAsync_WhenAGrantedPermissionSatisfiesTheRequirement_Succeeds(string granted, string required)
    {
        Assert.True(await Handle(granted.Split(','), required));
    }

    [Theory]
    [InlineData("users.*", "orders.read")]
    [InlineData("users.read", "users.*")]
    [InlineData("users.read", "users.read.all")]
    [InlineData("users.*", "users")]
    [InlineData("users*", "users.read")]
    [InlineData("users.read", "users.write")]
    public async Task HandleAsync_WhenNoGrantedPermissionSatisfiesTheRequirement_DoesNotSucceed(string granted, string required)
    {
        Assert.False(await Handle([granted], required));
    }

    [Fact]
    public async Task HandleAsync_WhenTheUserHasNoPermissionClaims_DoesNotSucceed()
    {
        Assert.False(await Handle([], "users.read"));
    }

    [Fact]
    public async Task HandleAsync_WhenThePermissionIsInAnotherClaimType_DoesNotSucceed()
    {
        ClaimsPrincipal user = new(new ClaimsIdentity([new Claim(ClaimTypes.Role, "users.read")], "test"));

        Assert.False(await Handle(user, "users.read"));
    }

    private static Task<bool> Handle(string[] granted, string required)
    {
        Claim[] claims = [.. granted.Select(permission => new Claim(AuthClaimTypes.Permission, permission))];

        return Handle(new ClaimsPrincipal(new ClaimsIdentity(claims, "test")), required);
    }

    private static async Task<bool> Handle(ClaimsPrincipal user, string required)
    {
        AuthorizationHandlerContext context = new([new PermissionRequirement(required)], user, null);

        await new PermissionAuthorizationHandler().HandleAsync(context);

        return context.HasSucceeded;
    }
}
