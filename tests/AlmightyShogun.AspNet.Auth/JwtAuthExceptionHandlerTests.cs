using Microsoft.AspNetCore.Http;
using AlmightyShogun.AspNet.Core;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http.Features;
using AlmightyShogun.AspNet.Localization;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.AspNet.Auth.Tests;

public sealed class JwtAuthExceptionHandlerTests
{
    public static TheoryData<Exception, int, string, string> AuthExceptions => new()
    {
        { new MissingUserIdClaimException(), StatusCodes.Status401Unauthorized, "missing_user_id_claim", "auth.missing-user-id(0)" },
        { new MissingRefreshTokenException(), StatusCodes.Status401Unauthorized, "missing_refresh_token", "auth.missing-refresh-token(0)" },
        { new UnknownAppException("unknown.example.com"), StatusCodes.Status403Forbidden, "unknown_app", "auth.unknown-app(0)" }
    };

    [Theory]
    [MemberData(nameof(AuthExceptions))]
    public async Task TryHandleAsync_WhenTheExceptionIsAnAuthException_WritesTheLocalizedErrorResponse(
        Exception exception,
        int statusCode,
        string code,
        string description
    )
    {
        DefaultHttpContext httpContext = HttpContext();

        bool handled = await Handler(new RecordingLogger<JwtAuthExceptionHandler>())
            .TryHandleAsync(httpContext, exception, TestContext.Current.CancellationToken);

        HttpErrorResponse body = await ErrorBody.Read(httpContext.Response.Body);

        Assert.True(handled);
        Assert.Equal(statusCode, httpContext.Response.StatusCode);
        Assert.Equal(statusCode, body.Code);
        Assert.Equal(code, body.Error);
        Assert.Equal(description, body.ErrorDescription);
    }

    [Fact]
    public async Task TryHandleAsync_WhenTheExceptionIsNotAnAuthException_LeavesItToTheNextHandler()
    {
        DefaultHttpContext httpContext = HttpContext();
        RecordingLogger<JwtAuthExceptionHandler> logger = new();

        bool handled = await Handler(logger)
            .TryHandleAsync(httpContext, new InvalidOperationException(), TestContext.Current.CancellationToken);

        Assert.False(handled);
        Assert.Equal(0, httpContext.Response.Body.Length);
        Assert.Empty(logger.Entries);
    }

    [Fact]
    public async Task TryHandleAsync_WhenTheResponseHasStarted_LeavesTheException()
    {
        DefaultHttpContext httpContext = HttpContext();
        RecordingLogger<JwtAuthExceptionHandler> logger = new();

        httpContext.Features.Set<IHttpResponseFeature>(new StartedResponseFeature());

        bool handled = await Handler(logger)
            .TryHandleAsync(httpContext, new MissingRefreshTokenException(), TestContext.Current.CancellationToken);

        Assert.False(handled);
        Assert.Empty(logger.Entries);
    }

    [Fact]
    public async Task TryHandleAsync_WhenTheExceptionHandlerFeatureHasAnEndpoint_LogsAWarningWithItsRoute()
    {
        DefaultHttpContext httpContext = HttpContext();
        RecordingLogger<JwtAuthExceptionHandler> logger = new();
        MissingRefreshTokenException exception = new();

        httpContext.SetEndpoint(Endpoint("/current"));
        httpContext.Features.Set<IExceptionHandlerFeature>(new ExceptionHandlerFeature
        {
            Error = exception,
            Path = "/sessions/refresh",
            Endpoint = Endpoint("/sessions/{action}")
        });

        await Handler(logger).TryHandleAsync(httpContext, exception, TestContext.Current.CancellationToken);

        LogEntry entry = Assert.Single(logger.Entries);

        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal("Request POST on route /sessions/{action} was rejected with 401 missing_refresh_token", entry.Message);
        Assert.Null(entry.Exception);
    }

    [Fact]
    public async Task TryHandleAsync_WhenOnlyTheCurrentEndpointIsKnown_LogsItsRoute()
    {
        DefaultHttpContext httpContext = HttpContext();
        RecordingLogger<JwtAuthExceptionHandler> logger = new();

        httpContext.SetEndpoint(Endpoint("/apps/{id}"));

        await Handler(logger).TryHandleAsync(httpContext, new UnknownAppException("x"), TestContext.Current.CancellationToken);

        Assert.Equal("Request POST on route /apps/{id} was rejected with 403 unknown_app", Assert.Single(logger.Entries).Message);
    }

    [Fact]
    public async Task TryHandleAsync_WhenNoRouteEndpointIsKnown_LogsAnUnknownRoute()
    {
        DefaultHttpContext httpContext = HttpContext();
        RecordingLogger<JwtAuthExceptionHandler> logger = new();

        httpContext.SetEndpoint(new Endpoint(_ => Task.CompletedTask, EndpointMetadataCollection.Empty, "plain"));

        await Handler(logger).TryHandleAsync(httpContext, new MissingUserIdClaimException(), TestContext.Current.CancellationToken);

        Assert.Equal(
            "Request POST on route (unknown route) was rejected with 401 missing_user_id_claim",
            Assert.Single(logger.Entries).Message
        );
    }

    [Fact]
    public async Task TryHandleAsync_WhenTheMessageResolverIsScoped_ResolvesItFromTheRequestServices()
    {
        await using ServiceProvider provider = new ServiceCollection()
            .AddLogging()
            .AddRouting()
            .AddScoped<IMessageResolver, KeyMessageResolver>()
            .AddAuth(TestConfiguration.Create())
            .BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });

        IExceptionHandler handler = Assert.Single(provider.GetServices<IExceptionHandler>());

        await using AsyncServiceScope scope = provider.CreateAsyncScope();

        DefaultHttpContext httpContext = HttpContext(scope.ServiceProvider);

        bool handled = await handler.TryHandleAsync(httpContext, new MissingRefreshTokenException(), TestContext.Current.CancellationToken);

        Assert.True(handled);
        Assert.Equal("auth.missing-refresh-token(0)", (await ErrorBody.Read(httpContext.Response.Body)).ErrorDescription);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TryHandleAsync_WhenTheMessageResolverIsMissingOrThrows_UsesTheMessageKey(bool registerThrowingResolver)
    {
        ServiceCollection services = new();

        services.AddHttpErrorResponseWriter();

        if (registerThrowingResolver)
        {
            services.AddSingleton<IMessageResolver, ThrowingMessageResolver>();
        }

        DefaultHttpContext httpContext = HttpContext(services.BuildServiceProvider());

        bool handled = await Handler(new RecordingLogger<JwtAuthExceptionHandler>())
            .TryHandleAsync(httpContext, new UnknownAppException("x"), TestContext.Current.CancellationToken);

        HttpErrorResponse body = await ErrorBody.Read(httpContext.Response.Body);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status403Forbidden, httpContext.Response.StatusCode);
        Assert.Equal("unknown_app", body.Error);
        Assert.Equal("auth.unknown-app", body.ErrorDescription);
    }

    private static JwtAuthExceptionHandler Handler(RecordingLogger<JwtAuthExceptionHandler> logger)
        => new(new JwtAuthExceptionMapper(), logger);

    private static DefaultHttpContext HttpContext(IServiceProvider? requestServices = null)
    {
        DefaultHttpContext httpContext = new()
        {
            RequestServices = requestServices ?? new ServiceCollection()
                .AddHttpErrorResponseWriter()
                .AddSingleton<IMessageResolver, KeyMessageResolver>()
                .BuildServiceProvider()
        };

        httpContext.Request.Method = HttpMethods.Post;
        httpContext.Response.Body = new MemoryStream();

        return httpContext;
    }

    private static RouteEndpoint Endpoint(string pattern)
        => new(_ => Task.CompletedTask, RoutePatternFactory.Parse(pattern), 0, EndpointMetadataCollection.Empty, pattern);
}
