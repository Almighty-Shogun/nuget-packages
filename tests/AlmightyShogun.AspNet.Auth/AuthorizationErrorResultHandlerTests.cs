using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using AlmightyShogun.AspNet.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using AlmightyShogun.AspNet.Localization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AlmightyShogun.AspNet.Auth.Tests;

public sealed class AuthorizationErrorResultHandlerTests
{
    // "explicit": the application calls UseAuthentication and UseAuthorization without UseHttpErrorResponses.
    // "error-responses": the documented pipeline with UseHttpErrorResponses first.
    // "minimal-hosting": a WebApplication that calls only UseHttpErrorResponses and lets the host add the auth middleware.
    private const string _explicit = "explicit";

    private const string _errorResponses = "error-responses";

    private const string _minimalHosting = "minimal-hosting";

    [Theory]
    [InlineData(_explicit)]
    [InlineData(_errorResponses)]
    [InlineData(_minimalHosting)]
    public async Task HandleAsync_WhenNoTokenIsSent_WritesTheUnauthorizedErrorAndKeepsTheChallenge(string pipeline)
    {
        await using TestApi api = await StartApi(pipeline);

        using HttpResponseMessage response = await api.GetAsync("/me");

        await AssertError(response, HttpStatusCode.Unauthorized, "unauthorized", "http-error.401");
        Assert.Equal("Bearer", Assert.Single(response.Headers.WwwAuthenticate).Scheme);
    }

    [Theory]
    [InlineData(_explicit)]
    [InlineData(_minimalHosting)]
    public async Task HandleAsync_WhenTheTokenIsInvalid_WritesTheUnauthorizedErrorAndKeepsTheChallenge(string pipeline)
    {
        await using TestApi api = await StartApi(pipeline);

        string token = TestTokens.Create(TestConfiguration.DefaultApp, secret: "another-secret-of-at-least-32-bytes-long");

        using HttpResponseMessage response = await api.GetAsync("/me", token);

        await AssertError(response, HttpStatusCode.Unauthorized, "unauthorized", "http-error.401");
        Assert.Contains("invalid_token", Assert.Single(response.Headers.WwwAuthenticate).Parameter);
    }

    [Theory]
    [InlineData(_explicit)]
    [InlineData(_errorResponses)]
    [InlineData(_minimalHosting)]
    public async Task HandleAsync_WhenAPermissionIsMissing_WritesTheForbiddenError(string pipeline)
    {
        await using TestApi api = await StartApi(pipeline);

        string token = TestTokens.Create(TestConfiguration.DefaultApp, claims: new Claim(AuthClaimTypes.Permission, "orders.read"));

        using HttpResponseMessage response = await api.GetAsync("/resource", token);

        await AssertError(response, HttpStatusCode.Forbidden, "forbidden", "http-error.403");
    }

    [Theory]
    [InlineData(_explicit)]
    [InlineData(_minimalHosting)]
    public async Task HandleAsync_WhenAuthorizationSucceeds_LeavesTheResponseUnchanged(string pipeline)
    {
        await using TestApi api = await StartApi(pipeline);

        string token = TestTokens.Create(TestConfiguration.DefaultApp, claims: new Claim(AuthClaimTypes.Permission, "users.read"));

        using HttpResponseMessage response = await api.GetAsync("/resource", token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("ok", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task HandleAsync_WhenAnAuthorizedEndpointAnswers403Itself_LeavesTheResponseUnchanged()
    {
        await using TestApi api = await StartApi(_explicit);

        string token = TestTokens.Create(TestConfiguration.DefaultApp, claims: new Claim(AuthClaimTypes.Permission, "users.read"));

        using HttpResponseMessage response = await api.GetAsync("/denied", token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task HandleAsync_WhenTheChallengeHasStartedTheResponse_LeavesItAlone()
    {
        RecordingResponseWriter responseWriter = new();

        await using TestApi api = await StartApi(_explicit, services =>
        {
            services.RemoveAll<IHttpErrorResponseWriter>().AddSingleton<IHttpErrorResponseWriter>(responseWriter);
            services
                .AddAuthentication()
                .AddScheme<AuthenticationSchemeOptions, WritingChallengeHandler>(WritingChallengeHandler.SchemeName, null);
        });

        using HttpResponseMessage response = await api.GetAsync("/writing");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(WritingChallengeHandler.Body, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal(0, responseWriter.WriteCount);
    }

    [Fact]
    public async Task HandleAsync_WhenNoMessageResolverIsRegistered_FallsBackToTheMessageKey()
    {
        await using TestApi api = await StartApi(_explicit, services => services.RemoveAll<IMessageResolver>());

        using HttpResponseMessage response = await api.GetAsync("/me");

        await AssertError(response, HttpStatusCode.Unauthorized, "unauthorized", "http-error.401");
    }

    [Fact]
    public async Task HandleAsync_WhenTheMessageResolverThrows_FallsBackToTheMessageKey()
    {
        await using TestApi api = await StartApi(_explicit, services => services
            .RemoveAll<IMessageResolver>()
            .AddSingleton<IMessageResolver, ThrowingMessageResolver>());

        using HttpResponseMessage response = await api.GetAsync("/me");

        await AssertError(response, HttpStatusCode.Unauthorized, "unauthorized", "http-error.401");
    }

    [Fact]
    public async Task HandleAsync_WhenTheMessageResolverResolvesTheKey_UsesItsMessage()
    {
        await using TestApi api = await StartApi(_explicit, services => services
            .RemoveAll<IMessageResolver>()
            .AddSingleton<IMessageResolver, PrefixMessageResolver>());

        using HttpResponseMessage response = await api.GetAsync("/me");

        await AssertError(response, HttpStatusCode.Unauthorized, "unauthorized", "resolved:http-error.401");
    }

    [Theory]
    [InlineData(_explicit)]
    [InlineData(_minimalHosting)]
    public async Task HandleAsync_WhenTheChallengeIsACookieRedirect_LeavesItUnchanged(string pipeline)
    {
        await using TestApi api = await StartApi(pipeline, services => services.AddAuthentication().AddCookie("Cookies"));

        using HttpResponseMessage response = await api.GetAsync("/cookie");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Account/Login", response.Headers.Location?.ToString());
        Assert.Empty(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    private static Task<TestApi> StartApi(string pipeline, Action<IServiceCollection>? configure = null)
    {
        IConfiguration configuration = TestConfiguration.Create();

        void AddAuth(IServiceCollection services)
        {
            services.AddAuth(configuration);
            configure?.Invoke(services);
        }

        return pipeline switch
        {
            _explicit => TestApi.StartAsync(AddAuth, MapEndpoints, false),
            _errorResponses => TestApi.StartAsync(AddAuth, MapEndpoints),
            _ => TestApi.StartWebApplicationAsync(AddAuth, MapEndpoints)
        };
    }

    private static void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/me", () => "me").RequireAuthorization();
        endpoints.MapGet("/resource", () => "ok").RequireAuthorization(new AuthPermissionAttribute("users.read"));
        endpoints.MapGet("/denied", () => Results.StatusCode(StatusCodes.Status403Forbidden)).RequireAuthorization();
        endpoints.MapGet("/writing", () => "writing")
            .RequireAuthorization(new AuthorizeAttribute { AuthenticationSchemes = WritingChallengeHandler.SchemeName });
        endpoints.MapGet("/cookie", () => "cookie").RequireAuthorization(new AuthorizeAttribute { AuthenticationSchemes = "Cookies" });
    }

    private static async Task AssertError(HttpResponseMessage response, HttpStatusCode statusCode, string error, string description)
    {
        HttpErrorResponse body = await ErrorBody.Read(response);

        Assert.Equal(statusCode, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal((int)statusCode, body.Code);
        Assert.Equal(error, body.Error);
        Assert.Equal(description, body.ErrorDescription);
    }
}
