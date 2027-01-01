using Microsoft.AspNetCore.Http;
using AlmightyShogun.AspNet.Core;

namespace AlmightyShogun.AspNet.MaintenanceMode.Tests;

public sealed class SilentResponseWriter : IHttpErrorResponseWriter
{
    public Task WriteAsync(
        HttpContext context,
        int statusCode,
        string errorCode,
        string? description,
        CancellationToken cancellationToken = default
    ) => Task.CompletedTask;
}
