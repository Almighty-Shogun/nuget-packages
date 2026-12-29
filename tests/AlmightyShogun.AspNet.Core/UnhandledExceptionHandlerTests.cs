using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Http.Features;
using AlmightyShogun.AspNet.Localization;
using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.AspNet.Core.Tests;

public sealed class UnhandledExceptionHandlerTests
{
    public static TheoryData<Exception> Exceptions =>
    [
        new InvalidOperationException(),
        new BadHttpRequestException("Bad request."),
        new NotSupportedException()
    ];

    [Theory]
    [MemberData(nameof(Exceptions))]
    public async Task TryHandleAsync_WhenAnyExceptionIsThrown_WritesAnInternalServerError(Exception exception)
    {
        await using ServiceProvider provider = Services(true);
        DefaultHttpContext httpContext = Context(provider);

        bool handled = await Handler(provider, new RecordingLogger<UnhandledExceptionHandler>())
            .TryHandleAsync(httpContext, exception, TestContext.Current.CancellationToken);

        HttpErrorResponse body = ErrorBody.Parse(await ErrorBody.Read(httpContext.Response.Body));

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status500InternalServerError, httpContext.Response.StatusCode);
        Assert.Equal(new HttpErrorResponse { Code = 500, Error = "internal_server_error", ErrorDescription = "resolved:http-error.500" }, body);
    }

    [Fact]
    public async Task TryHandleAsync_WhenItHandlesAnException_LogsItAsAnError()
    {
        await using ServiceProvider provider = Services(true);
        RecordingLogger<UnhandledExceptionHandler> logger = new();
        InvalidOperationException exception = new("Boom.");

        await Handler(provider, logger).TryHandleAsync(Context(provider), exception, TestContext.Current.CancellationToken);

        LogEntry entry = Assert.Single(logger.Entries);

        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Same(exception, entry.Exception);
    }

    [Fact]
    public async Task TryHandleAsync_WhenNoMessageResolverIsRegistered_UsesTheMessageKey()
    {
        await using ServiceProvider provider = Services(false);
        DefaultHttpContext httpContext = Context(provider);

        await Handler(provider, new RecordingLogger<UnhandledExceptionHandler>())
            .TryHandleAsync(httpContext, new InvalidOperationException(), TestContext.Current.CancellationToken);

        Assert.Equal("http-error.500", ErrorBody.Parse(await ErrorBody.Read(httpContext.Response.Body)).ErrorDescription);
    }

    [Fact]
    public async Task TryHandleAsync_WhenTheResponseHasStarted_DeclinesItWithoutLogging()
    {
        await using ServiceProvider provider = Services(true);
        RecordingLogger<UnhandledExceptionHandler> logger = new();
        DefaultHttpContext httpContext = Context(provider);

        httpContext.Features.Set<IHttpResponseFeature>(new StartedResponseFeature());

        bool handled = await Handler(provider, logger)
            .TryHandleAsync(httpContext, new InvalidOperationException(), TestContext.Current.CancellationToken);

        Assert.False(handled);
        Assert.Empty(logger.Entries);
        Assert.Equal(0, httpContext.Response.Body.Length);
    }

    [Fact]
    public async Task TryHandleAsync_WhenCreatingTheScopeThrows_StillWritesTheMessageKey()
    {
        await using ServiceProvider provider = Services(true);
        DefaultHttpContext httpContext = Context(provider);

        bool handled = await new UnhandledExceptionHandler(new ThrowingServiceScopeFactory(), new RecordingLogger<UnhandledExceptionHandler>())
            .TryHandleAsync(httpContext, new InvalidOperationException(), TestContext.Current.CancellationToken);

        Assert.True(handled);
        Assert.Equal(500, httpContext.Response.StatusCode);
        Assert.Equal("http-error.500", ErrorBody.Parse(await ErrorBody.Read(httpContext.Response.Body)).ErrorDescription);
    }

    [Fact]
    public async Task TryHandleAsync_WhenTheResolverThrows_UsesTheMessageKey()
    {
        ServiceCollection services = new();

        services.AddSingleton<IMessageResolver, ThrowingMessageResolver>();
        services.AddSingleton<IHttpErrorResponseWriter, HttpErrorResponseWriter>();

        await using ServiceProvider provider = services.BuildServiceProvider();
        DefaultHttpContext httpContext = Context(provider);

        await Handler(provider, new RecordingLogger<UnhandledExceptionHandler>())
            .TryHandleAsync(httpContext, new InvalidOperationException(), TestContext.Current.CancellationToken);

        Assert.Equal("http-error.500", ErrorBody.Parse(await ErrorBody.Read(httpContext.Response.Body)).ErrorDescription);
    }

    private static ServiceProvider Services(bool withResolver)
    {
        ServiceCollection services = new();

        services.AddSingleton<IHttpErrorResponseWriter, HttpErrorResponseWriter>();

        if (withResolver)
        {
            services.AddScoped<IMessageResolver, PrefixMessageResolver>();
        }

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
    }

    private static UnhandledExceptionHandler Handler(ServiceProvider provider, ILogger<UnhandledExceptionHandler> logger)
    {
        return new UnhandledExceptionHandler(provider.GetRequiredService<IServiceScopeFactory>(), logger);
    }

    private static DefaultHttpContext Context(IServiceProvider requestServices)
    {
        DefaultHttpContext httpContext = new() { RequestServices = requestServices };

        httpContext.Response.Body = new MemoryStream();

        return httpContext;
    }
}
