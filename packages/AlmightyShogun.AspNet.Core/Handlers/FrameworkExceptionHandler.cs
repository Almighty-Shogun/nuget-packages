using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Diagnostics;
using AlmightyShogun.AspNet.Localization;
using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.AspNet.Core;

/// <summary>
/// Handles framework exceptions that can be mapped to HTTP error responses.
/// </summary>
///
/// <param name="serviceScopeFactory">The factory used to create scopes for resolving localized messages.</param>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class FrameworkExceptionHandler(IServiceScopeFactory serviceScopeFactory) : IExceptionHandler
{
    /// <inheritdoc />
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        int? statusCode = exception switch
        {
            BadHttpRequestException badRequest => badRequest.StatusCode,
            _ => null
        };

        if (statusCode is null || httpContext.Response.HasStarted)
            return false;

        string description;

        var messageKey = $"http-error.{statusCode.Value}";

        try
        {
            await using AsyncServiceScope scope = serviceScopeFactory.CreateAsyncScope();

            description = scope.ServiceProvider
                .GetRequiredService<IMessageResolver>()
                .Resolve(messageKey);
        }
        catch (Exception)
        {
            description = messageKey;
        }

        await httpContext.RequestServices.GetRequiredService<IHttpErrorResponseWriter>().WriteAsync(
            httpContext,
            statusCode.Value,
            HttpErrorCodes.FromStatusCode(statusCode.Value),
            description,
            cancellationToken
        );

        return true;
    }
}
