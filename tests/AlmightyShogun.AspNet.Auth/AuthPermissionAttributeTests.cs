using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.AspNet.Auth.Tests;

public sealed class AuthPermissionAttributeTests
{
    [Theory]
    [InlineData("users.read")]
    [InlineData("users.*")]
    public void Constructor_WhenThePermissionIsSet_NamesThePermissionPolicy(string permission)
    {
        Assert.Equal($"permission:{permission}", new AuthPermissionAttribute(permission).Policy);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_WhenThePermissionIsBlank_ThrowsArgumentException(string? permission)
    {
        var exception = Assert.ThrowsAny<ArgumentException>(() => new AuthPermissionAttribute(permission!));

        Assert.Equal("permission", exception.ParamName);
    }

    [Theory]
    [InlineData("users.read", "users.read", HttpStatusCode.OK)]
    [InlineData("users.*", "users.read", HttpStatusCode.OK)]
    [InlineData("users.*", "users.read.all", HttpStatusCode.OK)]
    [InlineData("orders.read,users.read", "users.read", HttpStatusCode.OK)]
    [InlineData("users.*", "orders.read", HttpStatusCode.Forbidden)]
    [InlineData("users.read", "users.*", HttpStatusCode.Forbidden)]
    [InlineData("", "users.read", HttpStatusCode.Forbidden)]
    public async Task Constructor_WhenItGuardsAnEndpoint_AuthorizesByThePermissionClaims(
        string granted,
        string required,
        HttpStatusCode expected
    )
    {
        await using TestApi api = await StartApi(required);

        Claim[] claims =
        [
            .. granted
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(permission => new Claim(AuthClaimTypes.Permission, permission))
        ];

        AuthToken token = api.Services.GetRequiredService<IAuthTokenGenerator>().Generate(claims);

        using HttpResponseMessage response = await api.GetAsync("/resource", token.Token);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Constructor_WhenItGuardsAnEndpointAndNoTokenIsSent_RefusesWith401()
    {
        await using TestApi api = await StartApi("users.read");

        using HttpResponseMessage response = await api.GetAsync("/resource");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static Task<TestApi> StartApi(string permission)
    {
        IConfiguration configuration = TestConfiguration.Create();

        return TestApi.StartAsync(
            services => services.AddAuth(configuration),
            endpoints => endpoints.MapGet("/resource", () => "ok").RequireAuthorization(new AuthPermissionAttribute(permission))
        );
    }
}
