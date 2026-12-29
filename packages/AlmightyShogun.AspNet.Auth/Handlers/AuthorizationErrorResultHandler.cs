using Microsoft.AspNetCore.Http;
using AlmightyShogun.AspNet.Core;
using Microsoft.AspNetCore.Authorization;
using AlmightyShogun.AspNet.Localization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Authorization.Policy;

namespace AlmightyShogun.AspNet.Auth;

/// <summary>
/// Handles authorization results and writes a standardized error body for a challenge or a forbidden response.
/// </summary>
///
/// <remarks>
/// Writes the body itself because the authorization middleware may run before the status code pages middleware.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
internal sealed class AuthorizationErrorResultHandler : IAuthorizationMiddlewareResultHandler
{
    /// <summary>
    /// The framework handler that runs the challenge, the forbid or the next middleware.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private readonly AuthorizationMiddlewareResultHandler _defaultHandler = new();

    /// <inheritdoc />
    public async Task HandleAsync(
        RequestDelegate next,
        HttpContext context,
        AuthorizationPolicy policy,
        PolicyAuthorizationResult authorizeResult
    )
    {
        await _defaultHandler.HandleAsync(next, context, policy, authorizeResult);

        if (authorizeResult.Succeeded || context.Response.HasStarted) return;

        string? errorCode = context.Response.StatusCode switch
        {
            StatusCodes.Status401Unauthorized => "unauthorized",
            StatusCodes.Status403Forbidden => "forbidden",
            _ => null
        };

        if (errorCode is null) return;

        int statusCode = context.Response.StatusCode;

        var messageKey = $"http-error.{statusCode}";

        string description;

        try
        {
            description = context.RequestServices
                .GetRequiredService<IMessageResolver>()
                .Resolve(messageKey);
        }
        catch (Exception)
        {
            description = messageKey;
        }

        await context.RequestServices
            .GetRequiredService<IHttpErrorResponseWriter>()
            .WriteAsync(context, statusCode, errorCode, description, context.RequestAborted);
    }
}
