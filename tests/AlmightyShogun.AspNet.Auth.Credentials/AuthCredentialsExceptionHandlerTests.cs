using Microsoft.AspNetCore.Http;
using AlmightyShogun.AspNet.Core;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class AuthCredentialsExceptionHandlerTests
{
    public static TheoryData<Exception, int, string, string> CredentialExceptions => new()
    {
        { new InvalidCredentialsException(), StatusCodes.Status401Unauthorized, "invalid_credentials", "auth.failed(0)" },
        { new AccountDisabledException(), StatusCodes.Status403Forbidden, "account_disabled", "auth.disabled(0)" },
        { new ConcurrentSessionUpdateException(), StatusCodes.Status409Conflict, "concurrent_session_update", "auth.session-update-conflict(0)" },
        { new InvalidPasswordResetTokenException(), StatusCodes.Status410Gone, "invalid_password_reset_token", "passwords.token-invalid(0)" },
        { new PasswordReusedException(), StatusCodes.Status422UnprocessableEntity, "password_reused", "passwords.reused(0)" },
        { new AccountLockedException(DateTimeOffset.UnixEpoch), StatusCodes.Status423Locked, "account_locked_out", "auth.locked-out(1)" }
    };

    [Theory]
    [MemberData(nameof(CredentialExceptions))]
    public async Task TryHandleAsync_WhenTheExceptionIsACredentialException_WritesTheLocalizedErrorResponse(
        Exception exception,
        int statusCode,
        string code,
        string description
    )
    {
        DefaultHttpContext httpContext = HttpContext();

        bool handled = await Handler(new RecordingLogger<AuthCredentialsExceptionHandler>())
            .TryHandleAsync(httpContext, exception, TestContext.Current.CancellationToken);

        HttpErrorResponse body = await ErrorBody.Read(httpContext.Response.Body);

        Assert.True(handled);
        Assert.Equal(statusCode, httpContext.Response.StatusCode);
        Assert.Equal(statusCode, body.Code);
        Assert.Equal(code, body.Error);
        Assert.Equal(description, body.ErrorDescription);
    }

    [Fact]
    public async Task TryHandleAsync_WhenTheExceptionIsNotACredentialException_LeavesItToTheNextHandler()
    {
        DefaultHttpContext httpContext = HttpContext();
        RecordingLogger<AuthCredentialsExceptionHandler> logger = new();

        bool handled = await Handler(logger).TryHandleAsync(httpContext, new InvalidOperationException(), TestContext.Current.CancellationToken);

        Assert.False(handled);
        Assert.Equal(0, httpContext.Response.Body.Length);
        Assert.Empty(logger.Entries);
    }

    [Fact]
    public async Task TryHandleAsync_WhenTheResponseHasStarted_LeavesTheException()
    {
        DefaultHttpContext httpContext = HttpContext();
        RecordingLogger<AuthCredentialsExceptionHandler> logger = new();

        httpContext.Features.Set<IHttpResponseFeature>(new StartedResponseFeature());

        bool handled = await Handler(logger).TryHandleAsync(httpContext, new InvalidSessionException(), TestContext.Current.CancellationToken);

        Assert.False(handled);
        Assert.Empty(logger.Entries);
    }

    [Fact]
    public async Task TryHandleAsync_WhenTheExceptionHandlerFeatureHasAnEndpoint_LogsAWarningWithItsRoute()
    {
        DefaultHttpContext httpContext = HttpContext();
        RecordingLogger<AuthCredentialsExceptionHandler> logger = new();
        InvalidSessionException exception = new();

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
        Assert.Equal("Request POST on route /sessions/{action} was rejected with 401 invalid_session", entry.Message);
        Assert.Null(entry.Exception);
    }

    [Fact]
    public async Task TryHandleAsync_WhenNoRouteEndpointIsKnown_LogsAnUnknownRoute()
    {
        DefaultHttpContext httpContext = HttpContext();
        RecordingLogger<AuthCredentialsExceptionHandler> logger = new();

        await Handler(logger).TryHandleAsync(httpContext, new EmailTakenException(), TestContext.Current.CancellationToken);

        Assert.Equal("Request POST on route (unknown route) was rejected with 422 email_taken", Assert.Single(logger.Entries).Message);
    }

    private static AuthCredentialsExceptionHandler Handler(RecordingLogger<AuthCredentialsExceptionHandler> logger)
    {
        IHttpErrorResponseWriter writer = new ServiceCollection()
            .AddHttpErrorResponseWriter()
            .BuildServiceProvider()
            .GetRequiredService<IHttpErrorResponseWriter>();

        return new AuthCredentialsExceptionHandler(new AuthCredentialsExceptionMapper(), new KeyMessageResolver(), writer, logger);
    }

    private static DefaultHttpContext HttpContext()
    {
        DefaultHttpContext httpContext = new() { RequestServices = new ServiceCollection().BuildServiceProvider() };

        httpContext.Request.Method = HttpMethods.Post;
        httpContext.Response.Body = new MemoryStream();

        return httpContext;
    }

    private static RouteEndpoint Endpoint(string pattern)
        => new(_ => Task.CompletedTask, RoutePatternFactory.Parse(pattern), 0, EndpointMetadataCollection.Empty, pattern);
}
