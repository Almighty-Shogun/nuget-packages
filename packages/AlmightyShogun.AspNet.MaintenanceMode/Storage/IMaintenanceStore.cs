namespace AlmightyShogun.AspNet.MaintenanceMode;

/// <summary>
/// Reads, writes, and clears persisted maintenance state.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal interface IMaintenanceStore
{
    /// <summary>
    /// Reads the current maintenance state, using the cache while it is valid.
    /// </summary>
    ///
    /// <returns>
    /// The read result; an unreadable file yields an <see cref="DiskReadOutcome.Unreadable"/> result with the last known
    /// enabled state, if any.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    ValueTask<DiskRead> ReadAsync();

    /// <summary>
    /// Replaces the persisted maintenance state.
    /// </summary>
    ///
    /// <param name="state">The state to persist.</param>
    ///
    /// <returns>A task that completes when the state has been written.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Task WriteAsync(PersistedMaintenanceState state);

    /// <summary>
    /// Removes the persisted maintenance state.
    /// </summary>
    ///
    /// <returns>A task that completes when the state has been cleared.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Task ClearAsync();
}
