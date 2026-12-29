using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Diagnostics;

namespace AlmightyShogun.AspNet.Core.Tests;

public sealed class ClaimingExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        httpContext.Response.StatusCode = StatusCodes.Status418ImATeapot;

        await httpContext.Response.WriteAsync("claimed", cancellationToken);

        return true;
    }
}
