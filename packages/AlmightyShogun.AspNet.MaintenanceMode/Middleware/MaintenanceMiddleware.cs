using System.Globalization;
using Microsoft.AspNetCore.Http;
using AlmightyShogun.AspNet.Core;
using Microsoft.Extensions.Options;

namespace AlmightyShogun.AspNet.MaintenanceMode;

/// <summary>
/// Enforces maintenance windows for incoming HTTP requests.
/// </summary>
///
/// <param name="next">The next request delegate.</param>
/// <param name="maintenanceService">Provides the current maintenance state.</param>
/// <param name="maintenanceOptions">The configured maintenance options.</param>
/// <param name="responseWriter">Writes error responses for blocked requests.</param>
/// <param name="timeProvider">The clock for expiry, the window start and <c>Retry-After</c>.</param>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class MaintenanceMiddleware(
    RequestDelegate next,
    MaintenanceService maintenanceService,
    IOptions<MaintenanceOptions> maintenanceOptions,
    IHttpErrorResponseWriter responseWriter,
    TimeProvider timeProvider
)
{
    /// <summary>
    /// The normalized maintenance endpoint path.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly PathString _maintenancePath = MaintenancePath.Normalize(maintenanceOptions.Value.MaintenancePath, "/maintenance");

    /// <summary>
    /// Handles maintenance requests and enforces the current window.
    /// </summary>
    ///
    /// <param name="context">The current HTTP context.</param>
    ///
    /// <returns>A task that completes when the request has been handled.</returns>
    ///
    /// <remarks>
    /// The maintenance endpoint, with or without trailing slashes, returns the window as JSON with status 503 when
    /// active, or status 404 otherwise. Other requests pass through unless the active window blocks them.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public async Task InvokeAsync(HttpContext context)
    {
        // One time for the whole request, so expiry, activity and Retry-After agree.
        DateTimeOffset now = timeProvider.GetUtcNow();

        MaintenanceSnapshot snapshot = await maintenanceService.GetSnapshotAsync(now);

        bool active = snapshot.IsActiveAt(now);

        if (MaintenancePath.TrimTrailingSlash(context.Request.Path).Equals(_maintenancePath, StringComparison.OrdinalIgnoreCase))
        {
            if (!active)
            {
                if (context.Response.HasStarted) return;

                context.Response.StatusCode = StatusCodes.Status404NotFound;

                return;
            }

            await WriteDetailsAsync(context, snapshot, now);

            return;
        }

        if (!active || ShouldPassThrough(context, snapshot))
        {
            await next(context);

            return;
        }

        SetBlockedHeaders(context, snapshot, now);

        if (snapshot.RedirectBlockedRequests && AcceptsHtml(context.Request))
        {
            if (!context.Response.HasStarted)
            {
                context.Response.Redirect(context.Request.PathBase.Add(_maintenancePath));
            }

            return;
        }

        await responseWriter.WriteAsync(
            context,
            StatusCodes.Status503ServiceUnavailable,
            "service_unavailable",
            snapshot.Message,
            context.RequestAborted
        );
    }

    /// <summary>
    /// Writes the active window to the maintenance endpoint unless the response has started.
    /// </summary>
    ///
    /// <param name="context">The current HTTP context.</param>
    /// <param name="snapshot">The current maintenance window.</param>
    /// <param name="now">The current time.</param>
    ///
    /// <returns>A task that completes when the response has been written.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static async Task WriteDetailsAsync(HttpContext context, MaintenanceSnapshot snapshot, DateTimeOffset now)
    {
        // A started response takes neither a status code nor headers, and its body belongs to whoever started it.
        if (context.Response.HasStarted) return;

        SetBlockedHeaders(context, snapshot, now);

        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;

        await context.Response.WriteAsJsonAsync(new MaintenanceResponse
        {
            Message = snapshot.Message,
            StartsAt = snapshot.StartsAt,
            EndsAt = snapshot.EndsAt,
            EnabledAt = snapshot.EnabledAt
        }, context.RequestAborted);
    }

    /// <summary>
    /// Sets <c>Cache-Control: no-store</c>, and <c>Retry-After</c> to the remaining seconds when the estimated end is in
    /// the future.
    /// </summary>
    ///
    /// <param name="context">The current HTTP context.</param>
    /// <param name="snapshot">The current maintenance window.</param>
    /// <param name="now">The current time.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static void SetBlockedHeaders(HttpContext context, MaintenanceSnapshot snapshot, DateTimeOffset now)
    {
        if (context.Response.HasStarted) return;

        context.Response.Headers.CacheControl = "no-store";

        if (snapshot.EndsAt is not { } endsAt) return;

        double seconds = Math.Ceiling((endsAt - now).TotalSeconds);

        if (seconds > 0)
        {
            context.Response.Headers.RetryAfter = seconds.ToString("F0", CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    /// Checks whether a request matches an allowed path, prefix, or IP address.
    /// </summary>
    ///
    /// <param name="context">The current HTTP context.</param>
    /// <param name="snapshot">The current maintenance window.</param>
    ///
    /// <returns>True if the request may pass through; otherwise, false.</returns>
    ///
    /// <remarks>
    /// Exact paths match that path with or without trailing slashes. Prefixes match on path-segment boundaries.
    /// Both comparisons are case-insensitive.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool ShouldPassThrough(HttpContext context, MaintenanceSnapshot snapshot)
    {
        PathString path = MaintenancePath.TrimTrailingSlash(context.Request.Path);

        if (snapshot.AllowedPaths.Any(allowed => path.Equals(allowed, StringComparison.OrdinalIgnoreCase)))
            return true;

        if (snapshot.AllowedPathPrefixes.Any(prefix => context.Request.Path.StartsWithSegments(prefix, StringComparison.OrdinalIgnoreCase)))
            return true;

        // Behind a reverse proxy, the forwarded headers middleware must run first to set the client address.
        return context.Connection.RemoteIpAddress is { } remote && snapshot.AllowedIpAddresses.Contains(remote);
    }

    /// <summary>
    /// Checks whether the request explicitly accepts HTML.
    /// </summary>
    ///
    /// <param name="request">The current HTTP request.</param>
    ///
    /// <returns>
    /// True if the Accept header includes text/html with a positive quality value;
    /// otherwise, false.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool AcceptsHtml(HttpRequest request) => request.GetTypedHeaders().Accept
        .Where(accept => accept.Quality.GetValueOrDefault(1) > 0)
        .Any(accept => accept.MediaType.HasValue && accept.MediaType.Value.Equals("text/html", StringComparison.OrdinalIgnoreCase));
}
