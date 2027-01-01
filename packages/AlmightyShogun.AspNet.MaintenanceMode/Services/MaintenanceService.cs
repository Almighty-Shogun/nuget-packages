using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace AlmightyShogun.AspNet.MaintenanceMode;

/// <summary>
/// Manages persisted maintenance state, configured defaults, and expiry.
/// </summary>
///
/// <param name="maintenanceOptions">The configured maintenance options.</param>
/// <param name="store">The persisted state store.</param>
/// <param name="timeProvider">The clock for expiry and the enabled time.</param>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class MaintenanceService(
    IOptions<MaintenanceOptions> maintenanceOptions,
    IMaintenanceStore store,
    TimeProvider timeProvider
) : IMaintenanceService
{
    /// <summary>
    /// The snapshot of the last resolved enabled state.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private MaintenanceSnapshot? _resolved;

    /// <summary>
    /// The configured maintenance defaults.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly MaintenanceOptions _options = maintenanceOptions.Value;

    /// <summary>
    /// The snapshot served while maintenance is disabled or expired.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private readonly MaintenanceSnapshot _disabled = CreateDisabledSnapshot(maintenanceOptions.Value);

    /// <summary>
    /// The enabled snapshot with configured defaults, served for an invalid or unreadable state file.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private readonly MaintenanceSnapshot _failClosed = CreateFailClosedSnapshot(maintenanceOptions.Value);

    /// <inheritdoc />
    public async Task<MaintenanceState> GetAsync()
    {
        MaintenanceSnapshot snapshot = await GetSnapshotAsync(timeProvider.GetUtcNow());

        return snapshot.ToState();
    }

    /// <inheritdoc />
    public async Task<bool> IsEnabledAsync()
    {
        MaintenanceSnapshot snapshot = await GetSnapshotAsync(timeProvider.GetUtcNow());

        return snapshot.IsEnabled;
    }

    /// <inheritdoc />
    public async Task EnableAsync(MaintenanceRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (request is { StartsAt: { } startsAt, EndsAt: { } endsAt } && endsAt <= startsAt)
            throw new ArgumentException("A maintenance window must end after it starts.", nameof(request));

        if (request.AllowedIpAddresses is { } addresses && MaintenanceIpAddress.FindInvalid(addresses) is { Count: > 0 } invalid)
        {
            throw new ArgumentException(
                $"AllowedIpAddresses accepts single IP addresses only; invalid entries: {MaintenanceIpAddress.Describe(invalid)}.",
                nameof(request)
            );
        }

        if (request.AllowedPathPrefixes is { } prefixes && prefixes.Any(MaintenancePath.IsRoot))
        {
            throw new ArgumentException(
                "AllowedPathPrefixes must not contain the root path '/', which would allow every request.",
                nameof(request)
            );
        }

        await store.WriteAsync(new PersistedMaintenanceState
        {
            IsEnabled = true,
            StartsAt = request.StartsAt,
            EndsAt = request.EndsAt,
            EnabledAt = timeProvider.GetUtcNow(),
            Message = request.Message ?? _options.DefaultMessage,
            AllowedPaths = ResolvePathValues(request.AllowedPaths, _options.AllowedPaths),
            AllowedPathPrefixes = ResolvePathValues(request.AllowedPathPrefixes, _options.AllowedPathPrefixes),
            AllowedIpAddresses = ResolveAddressValues(request.AllowedIpAddresses, _options.AllowedIpAddresses),
            AutoDisableWhenExpired = request.AutoDisableWhenExpired ?? _options.AutoDisableWhenExpired,
            RedirectBlockedRequests = request.RedirectBlockedRequests ?? _options.RedirectBlockedRequests
        });
    }

    /// <inheritdoc />
    public Task DisableAsync() => store.ClearAsync();

    /// <summary>
    /// Resolves an enabled state into a snapshot, reusing the last snapshot for the same state.
    /// </summary>
    ///
    /// <param name="state">The enabled persisted state.</param>
    ///
    /// <returns>The resolved snapshot.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private MaintenanceSnapshot Resolve(PersistedMaintenanceState state)
    {
        if (Volatile.Read(ref _resolved) is { } resolved && ReferenceEquals(resolved.Source, state))
            return resolved;

        MaintenanceSnapshot snapshot = CreateSnapshot(state, _options);

        Volatile.Write(ref _resolved, snapshot);

        return snapshot;
    }

    /// <summary>
    /// Creates a disabled snapshot using configured defaults.
    /// </summary>
    ///
    /// <param name="options">The maintenance options.</param>
    ///
    /// <returns>The disabled snapshot.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static MaintenanceSnapshot CreateDisabledSnapshot(MaintenanceOptions options) => CreateSnapshot(new PersistedMaintenanceState
    {
        IsEnabled = false,
        Message = options.DefaultMessage,
        AutoDisableWhenExpired = options.AutoDisableWhenExpired,
        RedirectBlockedRequests = options.RedirectBlockedRequests
    }, options);

    /// <summary>
    /// Creates an enabled snapshot without an end time, using configured defaults.
    /// </summary>
    ///
    /// <param name="options">The maintenance options.</param>
    ///
    /// <returns>The fail-closed snapshot.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static MaintenanceSnapshot CreateFailClosedSnapshot(MaintenanceOptions options) => CreateSnapshot(new PersistedMaintenanceState
    {
        IsEnabled = true,
        Message = options.DefaultMessage,
        AutoDisableWhenExpired = false,
        RedirectBlockedRequests = options.RedirectBlockedRequests
    }, options);

    /// <summary>
    /// Creates a snapshot of a persisted state, using configured defaults for omitted allow-lists.
    /// </summary>
    ///
    /// <param name="state">The persisted state.</param>
    /// <param name="options">The maintenance options.</param>
    ///
    /// <returns>The snapshot.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static MaintenanceSnapshot CreateSnapshot(PersistedMaintenanceState state, MaintenanceOptions options) => new()
    {
        Source = state,
        IsEnabled = state.IsEnabled,
        Message = state.Message,
        StartsAt = state.StartsAt,
        EndsAt = state.EndsAt,
        EnabledAt = state.EnabledAt,
        AutoDisableWhenExpired = state.AutoDisableWhenExpired,
        RedirectBlockedRequests = state.RedirectBlockedRequests,
        AllowedPaths = ResolvePaths(state.AllowedPaths, options.AllowedPaths),
        AllowedPathPrefixes = ResolvePaths(state.AllowedPathPrefixes, options.AllowedPathPrefixes),
        AllowedIpAddresses = new MaintenanceAddressSet(state.AllowedIpAddresses ?? options.AllowedIpAddresses)
    };

    /// <summary>
    /// Resolves, normalizes, and deduplicates supplied paths or configured defaults.
    /// </summary>
    ///
    /// <param name="supplied">The supplied paths, or null to use defaults.</param>
    /// <param name="defaults">The configured defaults.</param>
    ///
    /// <returns>The normalized, non-empty paths, without case-insensitive duplicates.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static IReadOnlyList<PathString> ResolvePaths(IReadOnlyList<string>? supplied, IReadOnlyList<string> defaults) =>
    [
        .. (supplied ?? defaults).Select(path => MaintenancePath.Normalize(path))
        .Where(path => path.HasValue)
        .DistinctBy(path => path.Value, StringComparer.OrdinalIgnoreCase)
    ];

    /// <summary>
    /// Resolves supplied values or configured defaults, removing case-insensitive duplicates.
    /// </summary>
    ///
    /// <param name="supplied">The supplied values, or null to use defaults.</param>
    /// <param name="defaults">The configured defaults.</param>
    ///
    /// <returns>The resolved values.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static IReadOnlyList<string> ResolveAddressValues(IReadOnlyList<string>? supplied, IReadOnlyList<string> defaults)
        => [.. (supplied ?? defaults).Distinct(StringComparer.OrdinalIgnoreCase)];

    /// <summary>
    /// Resolves supplied paths or configured defaults to the normalized path values to persist.
    /// </summary>
    ///
    /// <param name="supplied">The supplied paths, or <c>null</c> to use defaults.</param>
    /// <param name="defaults">The configured defaults.</param>
    ///
    /// <returns>The normalized, non-empty path values.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static IReadOnlyList<string> ResolvePathValues(IReadOnlyList<string>? supplied, IReadOnlyList<string> defaults)
        => [.. ResolvePaths(supplied, defaults).Select(path => path.Value!)];

    /// <summary>
    /// Reads the current state as a snapshot, applying defaults and expiry.
    /// </summary>
    ///
    /// <param name="now">The time to decide expiry at.</param>
    ///
    /// <returns>
    /// The current snapshot; the disabled snapshot when no window is enabled or the window read from the file has
    /// expired, or the fail-closed snapshot when the state file is invalid or cannot be read.
    /// </returns>
    ///
    /// <remarks>
    /// While the state file cannot be read, its last known enabled window is served until that window expires.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    internal async ValueTask<MaintenanceSnapshot> GetSnapshotAsync(DateTimeOffset now)
    {
        DiskRead read = await store.ReadAsync();

        if (read.State is not { IsEnabled: true } state)
            return read.Outcome is DiskReadOutcome.Corrupt or DiskReadOutcome.Unreadable ? _failClosed : _disabled;

        MaintenanceSnapshot snapshot = Resolve(state);

        if (!snapshot.IsExpiredAt(now))
            return snapshot;

        // Only a file that can be read ends maintenance: an unreadable one may hold a newer window.
        return read.Outcome is DiskReadOutcome.Unreadable ? _failClosed : _disabled;
    }
}
