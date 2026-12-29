using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.AspNet.Core.Tests;

public sealed class HttpErrorResultTests
{
    [Fact]
    public void Constructor_WhenTheResponseIsNull_Throws()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new HttpErrorResult(null!));

        Assert.Equal("response", exception.ParamName);
    }

    [Fact]
    public async Task ExecuteResultAsync_WhenExecuted_WritesTheResponseWithItsCodeAsStatus()
    {
        await using ServiceProvider provider = new ServiceCollection().AddLogging().AddControllers().Services.BuildServiceProvider();
        DefaultHttpContext httpContext = new() { RequestServices = provider };

        httpContext.Response.Body = new MemoryStream();

        HttpErrorResult result = new(new HttpErrorResponse { Code = 409, Error = "conflict", ErrorDescription = "Taken" });

        await result.ExecuteResultAsync(new ActionContext(httpContext, new RouteData(), new ActionDescriptor()));

        Assert.Equal(409, httpContext.Response.StatusCode);
        Assert.StartsWith("application/json", httpContext.Response.ContentType);
        Assert.Equal("""{"code":409,"error":"conflict","errorDescription":"Taken"}""", await ErrorBody.Read(httpContext.Response.Body));
    }
}
