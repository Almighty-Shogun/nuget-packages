using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;

namespace AlmightyShogun.AspNet.Auth.Tests;

public sealed class PermissionPolicyProviderTests
{
    [Theory]
    [InlineData("permission:users.read", "users.read")]
    [InlineData("PERMISSION:Users.Read", "Users.Read")]
    public async Task GetPolicyAsync_WhenTheNameHasThePermissionPrefix_RequiresAnAuthenticatedUserWithThatPermission(
        string policyName,
        string expectedPermission
    )
    {
        AuthorizationPolicy? policy = await Provider().GetPolicyAsync(policyName);

        Assert.NotNull(policy);

        Assert.Collection(
            policy.Requirements,
            requirement => Assert.IsType<DenyAnonymousAuthorizationRequirement>(requirement),
            requirement => Assert.Equal(expectedPermission, Assert.IsType<PermissionRequirement>(requirement).Permission)
        );
    }

    [Fact]
    public async Task GetPolicyAsync_WhenAPermissionPolicyIsRequestedTwice_ReturnsTheCachedPolicy()
    {
        PermissionPolicyProvider provider = Provider();

        AuthorizationPolicy? first = await provider.GetPolicyAsync("permission:users.read");
        AuthorizationPolicy? second = await provider.GetPolicyAsync("permission:users.read");

        Assert.NotNull(first);
        Assert.Same(first, second);
    }

    [Theory]
    [InlineData("permission:")]
    [InlineData("permission:   ")]
    public async Task GetPolicyAsync_WhenThePermissionIsBlank_ThrowsArgumentException(string policyName)
    {
        var exception = await Assert.ThrowsAsync<ArgumentException>(() => Provider().GetPolicyAsync(policyName));

        Assert.Equal("policyName", exception.ParamName);
    }

    [Fact]
    public async Task GetPolicyAsync_WhenTheNameIsARegisteredPolicy_DelegatesToTheAuthorizationOptions()
    {
        AuthorizationPolicy registered = new AuthorizationPolicyBuilder().RequireRole("admin").Build();

        AuthorizationPolicy? policy = await Provider(options => options.AddPolicy("admin", registered)).GetPolicyAsync("admin");

        Assert.Same(registered, policy);
    }

    [Fact]
    public async Task GetPolicyAsync_WhenTheNameIsUnknown_ReturnsNull()
    {
        Assert.Null(await Provider().GetPolicyAsync("unknown"));
    }

    [Fact]
    public async Task GetDefaultPolicyAsync_WhenCalled_ReturnsTheConfiguredDefaultPolicy()
    {
        AuthorizationPolicy defaultPolicy = new AuthorizationPolicyBuilder().RequireClaim("scope").Build();

        Assert.Same(defaultPolicy, await Provider(options => options.DefaultPolicy = defaultPolicy).GetDefaultPolicyAsync());
    }

    [Fact]
    public async Task GetFallbackPolicyAsync_WhenCalled_ReturnsTheConfiguredFallbackPolicy()
    {
        AuthorizationPolicy fallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();

        Assert.Same(fallbackPolicy, await Provider(options => options.FallbackPolicy = fallbackPolicy).GetFallbackPolicyAsync());
        Assert.Null(await Provider().GetFallbackPolicyAsync());
    }

    private static PermissionPolicyProvider Provider(Action<AuthorizationOptions>? configure = null)
    {
        AuthorizationOptions options = new();

        configure?.Invoke(options);

        return new PermissionPolicyProvider(Options.Create(options));
    }
}
