namespace AlmightyShogun.AspNet.MaintenanceMode;

/// <summary>
/// Represents the result of reading the maintenance state file.
/// </summary>
///
/// <param name="Outcome">The result of reading the file.</param>
/// <param name="State">The loaded state, the last known enabled state when the file is unreadable, or <c>null</c>.</param>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
internal sealed record DiskRead(DiskReadOutcome Outcome, PersistedMaintenanceState? State);
