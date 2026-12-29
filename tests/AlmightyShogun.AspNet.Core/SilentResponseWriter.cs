using Microsoft.AspNetCore.Http;

namespace AlmightyShogun.AspNet.Core.Tests;

public sealed class SilentResponseWriter : IHttpErrorResponseWriter
{
    public Task WriteAsync(
        HttpContext context,
        int statusCode,
        string errorCode,
        string? description,
        CancellationToken cancellationToken = default
    )
    {
        return Task.CompletedTask;
    }
}
