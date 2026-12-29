using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using AlmightyShogun.AspNet.Localization;
using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.AspNet.Core.Tests;

public sealed class FrameworkExceptionHandlerTests
{
    public static TheoryData<Exception> OtherExceptions =>
    [
        new InvalidOperationException(),
        new OperationCanceledException(),
        new ArgumentException()
    ];

    [Theory]
    [InlineData(400, "bad_request")]
    [InlineData(413, "payload_too_large")]
    [InlineData(431, "request_header_fields_too_large")]
    public async Task TryHandleAsync_WhenTheExceptionIsABadHttpRequest_WritesItsStatusCode(int statusCode, string expectedError)
    {
        await using ServiceProvider provider = Services(true);
        DefaultHttpContext httpContext = Context(provider);

        bool handled = await Handler(provider).TryHandleAsync(
            httpContext,
            new BadHttpRequestException("Bad request.", statusCode),
            TestContext.Current.CancellationToken
        );

        HttpErrorResponse body = ErrorBody.Parse(await ErrorBody.Read(httpContext.Response.Body));

        Assert.True(handled);
        Assert.Equal(statusCode, httpContext.Response.StatusCode);
        Assert.Equal(new HttpErrorResponse { Code = statusCode, Error = expectedError, ErrorDescription = $"resolved:http-error.{statusCode}" }, body);
    }

    [Fact]
    public async Task TryHandleAsync_WhenNoMessageResolverIsRegistered_UsesTheMessageKey()
    {
        await using ServiceProvider provider = Services(false);
        DefaultHttpContext httpContext = Context(provider);

        await Handler(provider).TryHandleAsync(httpContext, new BadHttpRequestException("Bad request."), TestContext.Current.CancellationToken);

        Assert.Equal("http-error.400", ErrorBody.Parse(await ErrorBody.Read(httpContext.Response.Body)).ErrorDescription);
    }

    [Fact]
    public async Task TryHandleAsync_WhenTheResolverAndWriterAreScoped_ResolvesBoth()
    {
        ServiceCollection services = new();

        services.AddScoped<IMessageResolver, PrefixMessageResolver>();
        services.AddScoped<IHttpErrorResponseWriter, HttpErrorResponseWriter>();

        await using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        await using AsyncServiceScope requestScope = provider.CreateAsyncScope();
        DefaultHttpContext httpContext = Context(requestScope.ServiceProvider);

        await Handler(provider).TryHandleAsync(httpContext, new BadHttpRequestException("Bad request."), TestContext.Current.CancellationToken);

        Assert.Equal("resolved:http-error.400", ErrorBody.Parse(await ErrorBody.Read(httpContext.Response.Body)).ErrorDescription);
    }

    [Theory]
    [MemberData(nameof(OtherExceptions))]
    public async Task TryHandleAsync_WhenTheExceptionIsNotABadHttpRequest_DeclinesIt(Exception exception)
    {
        await using ServiceProvider provider = Services(true);
        DefaultHttpContext httpContext = Context(provider);

        bool handled = await Handler(provider).TryHandleAsync(httpContext, exception, TestContext.Current.CancellationToken);

        Assert.False(handled);
        Assert.Equal(StatusCodes.Status200OK, httpContext.Response.StatusCode);
        Assert.Equal(0, httpContext.Response.Body.Length);
    }

    [Fact]
    public async Task TryHandleAsync_WhenTheResponseHasStarted_DeclinesIt()
    {
        await using ServiceProvider provider = Services(true);
        DefaultHttpContext httpContext = Context(provider);

        httpContext.Features.Set<IHttpResponseFeature>(new StartedResponseFeature());

        bool handled = await Handler(provider).TryHandleAsync(
            httpContext,
            new BadHttpRequestException("Bad request."),
            TestContext.Current.CancellationToken
        );

        Assert.False(handled);
        Assert.Equal(0, httpContext.Response.Body.Length);
    }

    [Fact]
    public async Task TryHandleAsync_WhenCreatingTheScopeThrows_StillWritesTheMessageKey()
    {
        await using ServiceProvider provider = Services(true);
        DefaultHttpContext httpContext = Context(provider);

        bool handled = await new FrameworkExceptionHandler(new ThrowingServiceScopeFactory())
            .TryHandleAsync(httpContext, new BadHttpRequestException("Bad request."), TestContext.Current.CancellationToken);

        Assert.True(handled);
        Assert.Equal(400, httpContext.Response.StatusCode);
        Assert.Equal("http-error.400", ErrorBody.Parse(await ErrorBody.Read(httpContext.Response.Body)).ErrorDescription);
    }

    [Fact]
    public async Task TryHandleAsync_WhenTheResolverThrows_UsesTheMessageKey()
    {
        ServiceCollection services = new();

        services.AddSingleton<IMessageResolver, ThrowingMessageResolver>();
        services.AddSingleton<IHttpErrorResponseWriter, HttpErrorResponseWriter>();

        await using ServiceProvider provider = services.BuildServiceProvider();
        DefaultHttpContext httpContext = Context(provider);

        await Handler(provider)
            .TryHandleAsync(httpContext, new BadHttpRequestException("Bad request."), TestContext.Current.CancellationToken);

        Assert.Equal("http-error.400", ErrorBody.Parse(await ErrorBody.Read(httpContext.Response.Body)).ErrorDescription);
    }

    private static ServiceProvider Services(bool withResolver)
    {
        ServiceCollection services = new();

        services.AddSingleton<IHttpErrorResponseWriter, HttpErrorResponseWriter>();

        if (withResolver)
        {
            services.AddSingleton<IMessageResolver, PrefixMessageResolver>();
        }

        return services.BuildServiceProvider();
    }

    private static FrameworkExceptionHandler Handler(ServiceProvider provider)
    {
        return new FrameworkExceptionHandler(provider.GetRequiredService<IServiceScopeFactory>());
    }

    private static DefaultHttpContext Context(IServiceProvider requestServices)
    {
        DefaultHttpContext httpContext = new() { RequestServices = requestServices };

        httpContext.Response.Body = new MemoryStream();

        return httpContext;
    }
}
