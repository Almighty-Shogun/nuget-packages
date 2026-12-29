using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;

namespace AlmightyShogun.AspNet.Core.Tests;

public sealed class HttpErrorResponseWriterTests
{
    [Fact]
    public async Task WriteAsync_WhenTheResponseHasNotStarted_WritesTheStatusAndJsonBody()
    {
        DefaultHttpContext httpContext = Context();

        await new HttpErrorResponseWriter().WriteAsync(httpContext, 404, "not_found", "Not here", TestContext.Current.CancellationToken);

        Assert.Equal(404, httpContext.Response.StatusCode);
        Assert.Equal("application/json; charset=utf-8", httpContext.Response.ContentType);
        Assert.Equal("""{"code":404,"error":"not_found","errorDescription":"Not here"}""", await ErrorBody.Read(httpContext.Response.Body));
    }

    [Fact]
    public async Task WriteAsync_WhenTheDescriptionIsNull_WritesANullDescription()
    {
        DefaultHttpContext httpContext = Context();

        await new HttpErrorResponseWriter().WriteAsync(httpContext, 500, "internal_server_error", null, TestContext.Current.CancellationToken);

        Assert.Equal("""{"code":500,"error":"internal_server_error","errorDescription":null}""", await ErrorBody.Read(httpContext.Response.Body));
    }

    [Fact]
    public async Task WriteAsync_WhenAContentLengthWasSet_ClearsIt()
    {
        DefaultHttpContext httpContext = Context();

        httpContext.Response.ContentLength = 5;

        await new HttpErrorResponseWriter().WriteAsync(httpContext, 400, "bad_request", "Bad", TestContext.Current.CancellationToken);

        Assert.Null(httpContext.Response.ContentLength);
    }

    [Fact]
    public async Task WriteAsync_WhenTheResponseHasStarted_WritesNothing()
    {
        DefaultHttpContext httpContext = Context();

        httpContext.Features.Set<IHttpResponseFeature>(new StartedResponseFeature());

        await new HttpErrorResponseWriter().WriteAsync(httpContext, 500, "internal_server_error", "Boom", TestContext.Current.CancellationToken);

        Assert.Equal(StatusCodes.Status200OK, httpContext.Response.StatusCode);
        Assert.Equal(0, httpContext.Response.Body.Length);
    }

    [Fact]
    public async Task WriteAsync_WhenTheTokenIsCanceled_ThrowsOperationCanceledException()
    {
        DefaultHttpContext httpContext = Context();
        using CancellationTokenSource cancellation = new();

        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new HttpErrorResponseWriter().WriteAsync(httpContext, 500, "internal_server_error", "Boom", cancellation.Token)
        );
    }

    private static DefaultHttpContext Context()
    {
        DefaultHttpContext httpContext = new();

        httpContext.Response.Body = new MemoryStream();

        return httpContext;
    }
}
