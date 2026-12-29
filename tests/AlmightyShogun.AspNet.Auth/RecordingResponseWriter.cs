using Microsoft.AspNetCore.Http;
using AlmightyShogun.AspNet.Core;

namespace AlmightyShogun.AspNet.Auth.Tests;

// Writes the standard error body and marks it, so a test sees which writer ran and how often.
public sealed class RecordingResponseWriter : IHttpErrorResponseWriter
{
    public int WriteCount => _writeCount;

    public const string MarkerHeader = "X-Recording-Writer";

    private int _writeCount;

    public async Task WriteAsync(
        HttpContext context,
        int statusCode,
        string errorCode,
        string? description,
        CancellationToken cancellationToken = default
    )
    {
        Interlocked.Increment(ref _writeCount);

        if (context.Response.HasStarted) return;

        context.Response.StatusCode = statusCode;
        context.Response.Headers[MarkerHeader] = "1";

        await context.Response.WriteAsJsonAsync(
            new HttpErrorResponse { Code = statusCode, Error = errorCode, ErrorDescription = description },
            cancellationToken
        );
    }
}
