using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class AuthCredentialsExtensionsTests
{
    [Fact]
    public async Task AddAuthCredentials_WhenCalled_RegistersEveryServiceAsScoped()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await using AsyncServiceScope first = host.Services.CreateAsyncScope();
        await using AsyncServiceScope second = host.Services.CreateAsyncScope();

        AssertScoped<IAuthUserService<TestUser>>(first, second);
        AssertScoped<IAuthSessionService<TestUser>>(first, second);
        AssertScoped<IAuthPasswordService>(first, second);
        AssertScoped<IAuthEmailService>(first, second);
        AssertScoped<IAuthTwoFactorService<TestUser>>(first, second);
    }

    [Fact]
    public async Task AddAuthCredentials_WhenCalled_ResolvesTheBaseContextToTheRequestsOwnContext()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();

        Assert.Same(
            scope.ServiceProvider.GetRequiredService<TestDbContext>(),
            scope.ServiceProvider.GetRequiredService<AuthDbContext<TestUser>>()
        );
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AddAuthCredentials_WhenTheContextIsRegisteredPlainOrPooled_SignsInAndRefreshes(bool pooled)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(), pooled: pooled);
        await host.AddUserAsync();

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => host.LoginAsync(password: "Wrong-Password-1"));

        AuthSessionResult<TestUser> session = (await host.LoginAsync()).Session!;
        HttpContext httpContext = host.CreateHttpContext();

        AuthSessionResult<TestUser> refreshed = await host.RunAsync((IAuthSessionService<TestUser> sessions)
            => sessions.RefreshSessionAsync(session.RefreshToken, httpContext, TestContext.Current.CancellationToken));

        Assert.NotEqual(session.RefreshToken, refreshed.RefreshToken);
    }

    [Fact]
    public async Task AddAuthCredentials_WhenCalled_ResolvesTheTwoFactorInterfaceToTheInstanceSignInUses()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();

        Assert.Same(
            scope.ServiceProvider.GetRequiredService<AuthTwoFactorService<TestUser>>(),
            scope.ServiceProvider.GetRequiredService<IAuthTwoFactorService<TestUser>>()
        );
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AddAuthCredentials_WhenTheHandlerIsOptedInOrOut_RegistersItAccordinglyAndKeepsTheMapper(bool registerExceptionHandler)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(registerExceptionHandler: registerExceptionHandler);

        IEnumerable<IExceptionHandler> handlers = host.Services.GetServices<IExceptionHandler>();

        Assert.Equal(registerExceptionHandler, handlers.Any(handler => handler is AuthCredentialsExceptionHandler));
        Assert.NotNull(host.Services.GetService<AuthCredentialsExceptionMapper>());
    }

    [Fact]
    public async Task AddAuthCredentials_WhenAnEndpointThrowsACredentialException_AnswersWithItsError()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(mapEndpoints: MapLogin);
        await host.AddUserAsync();

        HttpResponseMessage response = await host.CreateClient().PostAsync("/login", null, TestContext.Current.CancellationToken);

        Assert.Equal(StatusCodes.Status401Unauthorized, (int)response.StatusCode);
        Assert.Equal("invalid_credentials", (await ErrorBody.Read(response)).Error);
    }

    [Fact]
    public async Task AddAuthCredentials_WhenTheHandlerIsOptedOut_LeavesTheExceptionToTheFallback()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(registerExceptionHandler: false, mapEndpoints: MapLogin);
        await host.AddUserAsync();

        HttpResponseMessage response = await host.CreateClient().PostAsync("/login", null, TestContext.Current.CancellationToken);

        Assert.Equal(StatusCodes.Status500InternalServerError, (int)response.StatusCode);
    }

    private static void MapLogin(IEndpointRouteBuilder endpoints)
        => endpoints.MapPost("/login", (HttpContext httpContext, IAuthUserService<TestUser> users) => users.LoginAsync(
            new LoginRequest { Identifier = "ada", Password = "Wrong-Password-1" },
            httpContext,
            httpContext.RequestAborted
        ));

    private static void AssertScoped<TService>(AsyncServiceScope first, AsyncServiceScope second) where TService : class
    {
        TService service = first.ServiceProvider.GetRequiredService<TService>();

        Assert.Same(service, first.ServiceProvider.GetRequiredService<TService>());
        Assert.NotSame(service, second.ServiceProvider.GetRequiredService<TService>());
    }
}
