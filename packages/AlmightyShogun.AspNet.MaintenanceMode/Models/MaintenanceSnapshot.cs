using Microsoft.AspNetCore.Http;

namespace AlmightyShogun.AspNet.MaintenanceMode;

/// <summary>
/// Represents a maintenance state resolved with the configured defaults for request enforcement.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
internal sealed record MaintenanceSnapshot
{
    /// <summary>
    /// Indicates whether maintenance mode is enabled.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public bool IsEnabled { get; init; }

    /// <summary>
    /// The maintenance message.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public string? Message { get; init; }

    /// <summary>
    /// The estimated end of the window, if any.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public DateTimeOffset? EndsAt { get; init; }

    /// <summary>
    /// The scheduled start of the window, if any.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public DateTimeOffset? StartsAt { get; init; }

    /// <summary>
    /// When maintenance mode was enabled, if known.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public DateTimeOffset? EnabledAt { get; init; }

    /// <summary>
    /// Indicates whether the window ends at its end time.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public bool AutoDisableWhenExpired { get; init; }

    /// <summary>
    /// Indicates whether blocked requests are redirected to the maintenance endpoint.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public bool RedirectBlockedRequests { get; init; }

    /// <summary>
    /// The persisted state this snapshot was resolved from.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public required PersistedMaintenanceState Source { get; init; }

    /// <summary>
    /// The normalized request paths allowed during maintenance.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public required IReadOnlyList<PathString> AllowedPaths { get; init; }

    /// <summary>
    /// The IP addresses allowed during maintenance.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public required MaintenanceAddressSet AllowedIpAddresses { get; init; }

    /// <summary>
    /// The normalized request path prefixes allowed during maintenance.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public required IReadOnlyList<PathString> AllowedPathPrefixes { get; init; }

    /// <summary>
    /// Determines whether an enabled window has expired.
    /// </summary>
    ///
    /// <param name="now">The current time.</param>
    ///
    /// <returns>
    /// <c>true</c> if the window ends automatically and its end time is at or before <paramref name="now"/>; otherwise,
    /// <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public bool IsExpiredAt(DateTimeOffset now) => IsEnabled && AutoDisableWhenExpired && EndsAt is { } endsAt && endsAt <= now;

    /// <summary>
    /// Determines whether an enabled window has started.
    /// </summary>
    ///
    /// <param name="now">The current time.</param>
    ///
    /// <returns>
    /// <c>true</c> if the window is enabled and has no start or started by <paramref name="now"/>; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public bool IsActiveAt(DateTimeOffset now) => IsEnabled && (StartsAt is not { } startsAt || startsAt <= now);

    /// <summary>
    /// Converts the snapshot to its public state.
    /// </summary>
    ///
    /// <returns>The public maintenance state.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public MaintenanceState ToState() => new()
    {
        Message = Message,
        EndsAt = EndsAt,
        StartsAt = StartsAt,
        EnabledAt = EnabledAt,
        IsEnabled = IsEnabled
    };
}
