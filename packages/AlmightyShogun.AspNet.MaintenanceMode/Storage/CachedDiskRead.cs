namespace AlmightyShogun.AspNet.MaintenanceMode;

/// <summary>
/// Represents the last check of the maintenance state file.
/// </summary>
///
/// <param name="Known">The read of the last known content, or <c>null</c> when the file has not been read yet.</param>
/// <param name="Content">The last known content, or <c>null</c> when the file was missing or has not been read yet.</param>
/// <param name="Result">The read served until the next check.</param>
/// <param name="CheckedAt">The <see cref="TimeProvider"/> timestamp of the last check against the file.</param>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
internal sealed record CachedDiskRead(DiskRead? Known, byte[]? Content, DiskRead Result, long CheckedAt);
