using System.Net;
using System.Text;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using AlmightyShogun.AspNet.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Extensions.Time.Testing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using AlmightyShogun.AspNet.Localization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AlmightyShogun.AspNet.Auth.Tests;

public sealed class AuthExtensionsTests
{
    private const string _userId = "0195f0c8-9a1e-7d3f-8b21-5c9a4e2f7d10";

    private static readonly Dictionary<string, string?> _scopedHosts = new()
    {
        ["Auth:DefaultApp"] = "default",
        ["Auth:LocalhostApp"] = "local",
        ["Auth:Hosts:api.example.com"] = "api",
        ["Auth:Hosts:admin.example.com"] = "admin"
    };

    [Fact]
    public void AddAuth_WhenCalled_ReturnsTheSameServiceCollection()
    {
        ServiceCollection services = new();

        Assert.Same(services, services.AddAuth(TestConfiguration.Create()));
    }

    [Fact]
    public void AddAuth_WhenCalled_RegistersTheAuthServices()
    {
        ServiceCollection services = new();

        services.AddAuth(TestConfiguration.Create());

        AssertSingle<IAppHostResolver, AppHostResolver>(services, ServiceLifetime.Singleton);
        AssertSingle<IAuthTokenGenerator, AuthTokenGenerator>(services, ServiceLifetime.Singleton);
        AssertSingle<JwtAuthExceptionMapper, JwtAuthExceptionMapper>(services, ServiceLifetime.Singleton);
        AssertSingle<IAuthorizationPolicyProvider, PermissionPolicyProvider>(services, ServiceLifetime.Singleton);
        AssertSingle<IExceptionHandler, JwtAuthExceptionHandler>(services, ServiceLifetime.Singleton);
        AssertSingle<IAuthorizationMiddlewareResultHandler, AuthorizationErrorResultHandler>(services, ServiceLifetime.Singleton);
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IHttpErrorResponseWriter));
        Assert.Same(
            TimeProvider.System,
            Assert.Single(services, descriptor => descriptor.ServiceType == typeof(TimeProvider)).ImplementationInstance
        );
        Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(IHttpContextAccessor));
        Assert.Contains(services, descriptor => descriptor.ServiceType == typeof(IAuthorizationHandler)
            && descriptor.ImplementationType == typeof(PermissionAuthorizationHandler)
            && descriptor.Lifetime is ServiceLifetime.Scoped);
    }

    [Fact]
    public async Task AddAuth_WhenATimeProviderIsRegisteredFirst_KeepsItForTheTokenGenerator()
    {
        FakeTimeProvider timeProvider = new(TestConfiguration.Now);

        await using ServiceProvider provider = new ServiceCollection()
            .AddSingleton<TimeProvider>(timeProvider)
            .AddLogging()
            .AddAuth(TestConfiguration.Create())
            .BuildServiceProvider();

        Assert.Same(timeProvider, provider.GetRequiredService<TimeProvider>());
        Assert.Equal(TestConfiguration.Now.AddMinutes(60), provider.GetRequiredService<IAuthTokenGenerator>().Generate([]).ExpiresAt);
    }

    [Fact]
    public void AddAuth_WhenTheConsumerRegisteredServicesFirst_ReplacesTheAuthorizationServicesAndKeepsTheWriter()
    {
        ServiceCollection services = new();

        services
            .AddSingleton<IAuthorizationPolicyProvider, DefaultAuthorizationPolicyProvider>()
            .AddSingleton<IAuthorizationMiddlewareResultHandler, AuthorizationMiddlewareResultHandler>()
            .AddSingleton<IHttpErrorResponseWriter, RecordingResponseWriter>()
            .AddAuth(TestConfiguration.Create());

        AssertSingle<IAuthorizationPolicyProvider, PermissionPolicyProvider>(services, ServiceLifetime.Singleton);
        AssertSingle<IAuthorizationMiddlewareResultHandler, AuthorizationErrorResultHandler>(services, ServiceLifetime.Singleton);
        AssertSingle<IHttpErrorResponseWriter, RecordingResponseWriter>(services, ServiceLifetime.Singleton);
    }

    [Fact]
    public void AddAuth_WhenTheExceptionHandlerIsDisabled_DoesNotRegisterIt()
    {
        ServiceCollection services = new();

        services.AddAuth(TestConfiguration.Create(), false);

        Assert.DoesNotContain(services, descriptor => descriptor.ServiceType == typeof(IExceptionHandler));
        AssertSingle<JwtAuthExceptionMapper, JwtAuthExceptionMapper>(services, ServiceLifetime.Singleton);
    }

    [Fact]
    public async Task AddAuth_WhenResolved_UsesJwtBearerAsTheDefaultScheme()
    {
        await using ServiceProvider provider = Provider(TestConfiguration.Create());

        var schemeProvider = provider.GetRequiredService<IAuthenticationSchemeProvider>();

        AuthenticationScheme? scheme = await schemeProvider.GetDefaultAuthenticateSchemeAsync();

        Assert.NotNull(scheme);

        Assert.Equal(JwtBearerDefaults.AuthenticationScheme, scheme.Name);
        Assert.Equal(typeof(JwtBearerHandler), scheme.HandlerType);
    }

    [Fact]
    public async Task AddAuth_WhenResolved_ConfiguresTokenValidationFromTheAuthSection()
    {
        await using ServiceProvider provider = Provider(TestConfiguration.Create(new Dictionary<string, string?>(_scopedHosts)
        {
            ["Auth:ClockSkewSeconds"] = "45"
        }));

        TokenValidationParameters parameters = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme)
            .TokenValidationParameters;

        Assert.True(parameters.ValidateIssuer);
        Assert.True(parameters.ValidateLifetime);
        Assert.True(parameters.ValidateAudience);
        Assert.True(parameters.ValidateIssuerSigningKey);
        Assert.Equal(TimeSpan.FromSeconds(45), parameters.ClockSkew);
        Assert.Equal(TestConfiguration.Issuer, parameters.ValidIssuer);
        Assert.Equal(["admin", "api", "default", "local"], parameters.ValidAudiences.Order());
        Assert.Equal(
            Encoding.UTF8.GetBytes(TestConfiguration.Secret),
            Assert.IsType<SymmetricSecurityKey>(parameters.IssuerSigningKey).Key
        );
    }

    [Fact]
    public async Task AddAuth_WhenTheAuthSectionIsSet_BindsEveryValue()
    {
        await using ServiceProvider provider = Provider(TestConfiguration.Create(new Dictionary<string, string?>(_scopedHosts)
        {
            ["Auth:AccessTokenMinutes"] = "15",
            ["Auth:RefreshTokenDays"] = "7",
            ["Auth:ClockSkewSeconds"] = "0",
            ["Auth:SameSite"] = "Strict"
        }));

        AuthOptions options = provider.GetRequiredService<IOptions<AuthOptions>>().Value;

        Assert.Equal(TestConfiguration.Issuer, options.Issuer);
        Assert.Equal(TestConfiguration.Secret, options.Secret);
        Assert.Equal(15, options.AccessTokenMinutes);
        Assert.Equal(7, options.RefreshTokenDays);
        Assert.Equal(0, options.ClockSkewSeconds);
        Assert.Equal(SameSiteMode.Strict, options.SameSite);
        Assert.Equal("default", options.DefaultApp);
        Assert.Equal("local", options.LocalhostApp);
        Assert.Equal("api", options.Hosts["api.example.com"]);
        Assert.Equal("admin", options.Hosts["admin.example.com"]);
    }

    [Theory]
    [InlineData("Auth:Issuer", null, "Issuer")]
    [InlineData("Auth:Issuer", "", "Issuer")]
    [InlineData("Auth:Secret", null, "Secret")]
    [InlineData("Auth:Secret", "0123456789abcdef0123456789abcde", "Secret")]
    [InlineData("Auth:AccessTokenMinutes", "0", "AccessTokenMinutes")]
    [InlineData("Auth:AccessTokenMinutes", "1441", "AccessTokenMinutes")]
    [InlineData("Auth:RefreshTokenDays", "0", "RefreshTokenDays")]
    [InlineData("Auth:RefreshTokenDays", "366", "RefreshTokenDays")]
    [InlineData("Auth:ClockSkewSeconds", "-1", "ClockSkewSeconds")]
    [InlineData("Auth:ClockSkewSeconds", "301", "ClockSkewSeconds")]
    public async Task AddAuth_WhenAnAuthValueIsInvalid_FailsAtStartup(string key, string? value, string member)
    {
        await using ServiceProvider provider = Provider(TestConfiguration.Create(new Dictionary<string, string?> { [key] = value }));

        var exception = await Assert.ThrowsAsync<OptionsValidationException>(() => ValidateOnStart(provider));

        Assert.Equal(typeof(AuthOptions), exception.OptionsType);
        Assert.Contains($"'{member}'", exception.Message);
    }

    [Theory]
    [InlineData("Auth:Secret", "0123456789abcdef0123456789abcdef")]
    [InlineData("Auth:AccessTokenMinutes", "1")]
    [InlineData("Auth:AccessTokenMinutes", "1440")]
    [InlineData("Auth:RefreshTokenDays", "1")]
    [InlineData("Auth:RefreshTokenDays", "365")]
    [InlineData("Auth:ClockSkewSeconds", "0")]
    [InlineData("Auth:ClockSkewSeconds", "300")]
    public async Task AddAuth_WhenAnAuthValueIsAtItsBound_PassesStartupValidation(string key, string value)
    {
        await using ServiceProvider provider = Provider(TestConfiguration.Create(new Dictionary<string, string?> { [key] = value }));

        await ValidateOnStart(provider);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task AddAuth_WhenNeitherDefaultAppNorHostsIsSet_FailsAtStartup(string? defaultApp)
    {
        await using ServiceProvider provider = Provider(TestConfiguration.Create(new Dictionary<string, string?>
        {
            ["Auth:DefaultApp"] = defaultApp,
            ["Auth:LocalhostApp"] = "local"
        }));

        var exception = await Assert.ThrowsAsync<OptionsValidationException>(() => ValidateOnStart(provider));

        string failure = Assert.Single(exception.Failures);

        Assert.Equal(typeof(AuthOptions), exception.OptionsType);
        Assert.Contains("'DefaultApp'", failure);
        Assert.Contains(
            "Auth:DefaultApp must be set when Auth:Hosts is empty, because every token carries an audience and it is always validated.",
            failure
        );
    }

    [Fact]
    public async Task AddAuth_WhenAHostHasABlankAudience_FailsAtStartup()
    {
        await using ServiceProvider provider = Provider(TestConfiguration.Create(new Dictionary<string, string?>
        {
            ["Auth:Hosts:api.example.com"] = "api",
            ["Auth:Hosts:admin.example.com"] = ""
        }));

        var exception = await Assert.ThrowsAsync<OptionsValidationException>(() => ValidateOnStart(provider));

        string failure = Assert.Single(exception.Failures);

        Assert.Equal(typeof(AuthOptions), exception.OptionsType);
        Assert.Contains("'Hosts'", failure);
        Assert.Contains("Every Auth:Hosts entry must have an audience value.", failure);
    }

    [Fact]
    public async Task AddAuth_WhenHostsIsSetWithoutDefaultApp_PassesStartupValidation()
    {
        await using ServiceProvider provider = Provider(TestConfiguration.Create(new Dictionary<string, string?>
        {
            ["Auth:DefaultApp"] = null,
            ["Auth:Hosts:api.example.com"] = "api"
        }));

        await ValidateOnStart(provider);
    }

    [Theory]
    [InlineData("Auth:Secret", "short")]
    [InlineData("Auth:DefaultApp", null)]
    [InlineData("Auth:Hosts:api.example.com", " ")]
    public async Task AddAuth_WhenTheAuthSectionIsInvalid_StopsTheHostFromStarting(string key, string? value)
    {
        IConfiguration configuration = TestConfiguration.Create(new Dictionary<string, string?> { [key] = value });

        await Assert.ThrowsAsync<OptionsValidationException>(() => StartApi(configuration));
    }

    [Fact]
    public async Task AddAuth_WhenAValidTokenIsSent_AuthenticatesTheRequest()
    {
        await using TestApi api = await StartApi(TestConfiguration.Create());

        AuthToken token = api.Services.GetRequiredService<IAuthTokenGenerator>().Generate([new Claim(AuthClaimTypes.UserId, _userId)]);

        using HttpResponseMessage response = await api.GetAsync("/me", token.Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(_userId, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AddAuth_WhenNoTokenIsSent_RefusesAProtectedEndpointWith401()
    {
        await using TestApi api = await StartApi(TestConfiguration.Create());

        using HttpResponseMessage response = await api.GetAsync("/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData("https://other-issuer.example.com", TestConfiguration.Secret, TestConfiguration.DefaultApp)]
    [InlineData(TestConfiguration.Issuer, "another-secret-of-at-least-32-bytes-long", TestConfiguration.DefaultApp)]
    [InlineData(TestConfiguration.Issuer, TestConfiguration.Secret, "other-app")]
    public async Task AddAuth_WhenTheTokenHasAWrongIssuerKeyOrAudience_RefusesItWith401(string issuer, string secret, string audience)
    {
        await using TestApi api = await StartApi(TestConfiguration.Create());

        string token = TestTokens.Create(audience, issuer, secret, claims: new Claim(AuthClaimTypes.UserId, _userId));

        using HttpResponseMessage response = await api.GetAsync("/me", token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(30, 10, HttpStatusCode.OK)]
    [InlineData(0, 10, HttpStatusCode.Unauthorized)]
    [InlineData(30, 90, HttpStatusCode.Unauthorized)]
    public async Task AddAuth_WhenTheTokenHasExpired_AppliesTheClockSkew(
        int clockSkewSeconds,
        int expiredSecondsAgo,
        HttpStatusCode expected
    )
    {
        await using TestApi api = await StartApi(TestConfiguration.Create(new Dictionary<string, string?>
        {
            ["Auth:ClockSkewSeconds"] = clockSkewSeconds.ToString()
        }));

        // The JWT bearer handler validates lifetime against the system clock, so the margins are wide.
        string token = TestTokens.Create(
            TestConfiguration.DefaultApp,
            expires: DateTime.UtcNow.AddSeconds(-expiredSecondsAgo),
            claims: new Claim(AuthClaimTypes.UserId, _userId)
        );

        using HttpResponseMessage response = await api.GetAsync("/me", token);

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task AddAuth_WhenHostsIsEmpty_AcceptsAnyValidAudienceOnAnyHost()
    {
        IConfiguration configuration = TestConfiguration.Create(new Dictionary<string, string?> { ["Auth:LocalhostApp"] = "local" });

        await using TestApi api = await StartApi(configuration);

        string token = TestTokens.Create("local", claims: new Claim(AuthClaimTypes.UserId, _userId));

        using HttpResponseMessage response = await api.GetAsync("http://other.example.com/me", token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("api.example.com", "api", HttpStatusCode.OK)]
    [InlineData("admin.example.com", "admin", HttpStatusCode.OK)]
    [InlineData("localhost", "local", HttpStatusCode.OK)]
    [InlineData("127.0.0.1", "local", HttpStatusCode.OK)]
    [InlineData("admin.example.com", "api", HttpStatusCode.Unauthorized)]
    [InlineData("localhost", "api", HttpStatusCode.Unauthorized)]
    [InlineData("unknown.example.com", "api", HttpStatusCode.Unauthorized)]
    [InlineData("unknown.example.com", "default", HttpStatusCode.Unauthorized)]
    public async Task AddAuth_WhenHostsIsSet_AcceptsOnlyTokensForTheAppOfTheRequestHost(
        string host,
        string audience,
        HttpStatusCode expected
    )
    {
        await using TestApi api = await StartApi(TestConfiguration.Create(_scopedHosts));

        string token = TestTokens.Create(audience, claims: new Claim(AuthClaimTypes.UserId, _userId));

        using HttpResponseMessage response = await api.GetAsync($"http://{host}/me", token);

        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData("/refresh", HttpStatusCode.Unauthorized, "missing_refresh_token", "auth.missing-refresh-token(0)")]
    [InlineData("/user", HttpStatusCode.Unauthorized, "missing_user_id_claim", "auth.missing-user-id(0)")]
    [InlineData("/app", HttpStatusCode.Forbidden, "unknown_app", "auth.unknown-app(0)")]
    public async Task AddAuth_WhenAnEndpointThrowsAnAuthException_AnswersWithTheMappedError(
        string path,
        HttpStatusCode statusCode,
        string code,
        string description
    )
    {
        await using TestApi api = await StartApi(TestConfiguration.Create(_scopedHosts));

        using HttpResponseMessage response = await api.GetAsync($"http://unknown.example.com{path}");

        HttpErrorResponse body = await ErrorBody.Read(response);

        Assert.Equal(statusCode, response.StatusCode);
        Assert.Equal((int)statusCode, body.Code);
        Assert.Equal(code, body.Error);
        Assert.Equal(description, body.ErrorDescription);
    }

    [Fact]
    public async Task AddAuth_WhenTheMessageResolverIsScoped_StartsAndLocalizesAuthErrors()
    {
        IConfiguration configuration = TestConfiguration.Create();

        await using TestApi api = await TestApi.StartAsync(
            services => services
                .RemoveAll<IMessageResolver>()
                .AddScoped<IMessageResolver, KeyMessageResolver>()
                .AddAuth(configuration),
            MapEndpoints
        );

        using HttpResponseMessage response = await api.GetAsync("/refresh");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("auth.missing-refresh-token(0)", (await ErrorBody.Read(response)).ErrorDescription);
    }

    [Fact]
    public async Task AddAuth_WhenTheResponseWriterIsScoped_BothHandlersUseIt()
    {
        IConfiguration configuration = TestConfiguration.Create();

        void AddAuth(IServiceCollection services) => services
            .RemoveAll<IHttpErrorResponseWriter>()
            .AddScoped<IHttpErrorResponseWriter, RecordingResponseWriter>()
            .AddAuth(configuration);

        // The exception handler needs UseHttpErrorResponses; without it, status code pages cannot stand in for the result handler.
        await using TestApi exceptionApi = await TestApi.StartAsync(AddAuth, MapEndpoints);
        await using TestApi challengeApi = await TestApi.StartAsync(AddAuth, MapEndpoints, false);

        using HttpResponseMessage exceptionResponse = await exceptionApi.GetAsync("/refresh");
        using HttpResponseMessage challengeResponse = await challengeApi.GetAsync("/me");

        Assert.Equal(HttpStatusCode.Unauthorized, exceptionResponse.StatusCode);
        Assert.Equal("missing_refresh_token", (await ErrorBody.Read(exceptionResponse)).Error);
        Assert.True(exceptionResponse.Headers.Contains(RecordingResponseWriter.MarkerHeader));
        Assert.Equal(HttpStatusCode.Unauthorized, challengeResponse.StatusCode);
        Assert.Equal("unauthorized", (await ErrorBody.Read(challengeResponse)).Error);
        Assert.True(challengeResponse.Headers.Contains(RecordingResponseWriter.MarkerHeader));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AddAuth_WhenTheMessageResolverIsMissingOrThrows_AnswersAuthExceptionsWithTheMessageKey(bool registerThrowingResolver)
    {
        IConfiguration configuration = TestConfiguration.Create(_scopedHosts);

        await using TestApi api = await TestApi.StartAsync(
            services =>
            {
                services.RemoveAll<IMessageResolver>().AddAuth(configuration);

                if (registerThrowingResolver)
                {
                    services.AddSingleton<IMessageResolver, ThrowingMessageResolver>();
                }
            },
            MapEndpoints
        );

        using HttpResponseMessage refreshResponse = await api.GetAsync("/refresh");
        using HttpResponseMessage appResponse = await api.GetAsync("http://unknown.example.com/app");

        HttpErrorResponse refreshBody = await ErrorBody.Read(refreshResponse);
        HttpErrorResponse appBody = await ErrorBody.Read(appResponse);

        Assert.Equal(HttpStatusCode.Unauthorized, refreshResponse.StatusCode);
        Assert.Equal(("missing_refresh_token", "auth.missing-refresh-token"), (refreshBody.Error, refreshBody.ErrorDescription));
        Assert.Equal(HttpStatusCode.Forbidden, appResponse.StatusCode);
        Assert.Equal(("unknown_app", "auth.unknown-app"), (appBody.Error, appBody.ErrorDescription));
    }

    [Fact]
    public async Task AddAuth_WhenCalledBeforeAddExceptionHandling_AnswersAuthExceptionsBeforeTheFallbackHandler()
    {
        IConfiguration configuration = TestConfiguration.Create();

        await using TestApi api = await TestApi.StartAsync(
            services => services.AddAuth(configuration).AddExceptionHandling(),
            MapEndpoints
        );

        using HttpResponseMessage response = await api.GetAsync("/refresh");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("missing_refresh_token", (await ErrorBody.Read(response)).Error);
    }

    [Fact]
    public async Task AddAuth_WhenTheExceptionHandlerIsDisabled_LeavesAuthExceptionsToTheApplication()
    {
        IConfiguration configuration = TestConfiguration.Create();

        await using TestApi api = await TestApi.StartAsync(
            services => services.AddAuth(configuration, false).AddExceptionHandling(),
            MapEndpoints
        );

        using HttpResponseMessage response = await api.GetAsync("/refresh");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.NotEqual("missing_refresh_token", (await ErrorBody.Read(response)).Error);
    }

    private static ServiceProvider Provider(IConfiguration configuration)
        => new ServiceCollection().AddLogging().AddAuth(configuration).BuildServiceProvider();

    private static async Task ValidateOnStart(ServiceProvider provider)
        => await provider.GetRequiredService<IAsyncStartupValidator>().ValidateAsync(TestContext.Current.CancellationToken);

    private static Task<TestApi> StartApi(IConfiguration configuration)
        => TestApi.StartAsync(services => services.AddAuth(configuration), MapEndpoints);

    private static void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/me", (ClaimsPrincipal user) => user.GetCurrentUserId().ToString()).RequireAuthorization();
        endpoints.MapGet("/user", (ClaimsPrincipal user) => user.GetCurrentUserId().ToString());
        endpoints.MapGet("/refresh", (HttpRequest request) => request.GetRefreshTokenCookie());
        endpoints.MapGet("/app", (IAppHostResolver appHostResolver) => appHostResolver.Resolve() ?? "(none)");
    }

    private static void AssertSingle<TService, TImplementation>(IServiceCollection services, ServiceLifetime lifetime)
    {
        ServiceDescriptor descriptor = Assert.Single(services, descriptor => descriptor.ServiceType == typeof(TService));

        Assert.Equal(typeof(TImplementation), descriptor.ImplementationType);
        Assert.Equal(lifetime, descriptor.Lifetime);
    }
}
