using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace AlmightyShogun.AspNet.MaintenanceMode;

/// <summary>
/// Persists maintenance state in a content-root JSON file and caches reads.
/// </summary>
///
/// <param name="webHostEnvironment">The environment used to locate the state file.</param>
/// <param name="timeProvider">The clock for the cache interval and the retry delays.</param>
/// <param name="logger">Logs file failures.</param>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class FileMaintenanceStore(
    IWebHostEnvironment webHostEnvironment,
    TimeProvider timeProvider,
    ILogger<FileMaintenanceStore> logger
) : IMaintenanceStore
{
    /// <summary>
    /// The last check of the file, or <c>null</c> before the first read or write.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private CachedDiskRead? _cached;

    /// <summary>
    /// 1 when the current run of unreadable reads has been logged; otherwise, 0.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private int _reportedUnreadable;

    /// <summary>
    /// The number of attempts to open a file that another process holds.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private const int _readAttempts = 3;

    /// <summary>
    /// The number of attempts to replace or delete a file that another process holds.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private const int _replaceAttempts = 5;

    /// <summary>
    /// Serializes writes and clears.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    /// <summary>
    /// Opens the state file for reading while other processes may write or delete it.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static readonly FileStreamOptions _readOptions = new()
    {
        Mode = FileMode.Open,
        Access = FileAccess.Read,
        Share = FileShare.ReadWrite | FileShare.Delete,
        Options = FileOptions.Asynchronous
    };

    /// <summary>
    /// Creates a new temporary file for writing.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static readonly FileStreamOptions _writeOptions = new()
    {
        Mode = FileMode.CreateNew,
        Access = FileAccess.Write,
        Share = FileShare.None,
        Options = FileOptions.Asynchronous
    };

    /// <summary>
    /// How long a cached read is served before the file is checked again.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static readonly TimeSpan _recheckInterval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// The read result for a missing file.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static readonly DiskRead _missing = new(DiskReadOutcome.Missing, null);

    /// <summary>
    /// The read result for an invalid file.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static readonly DiskRead _corrupt = new(DiskReadOutcome.Corrupt, null);

    /// <summary>
    /// The read result for a file that could not be read, without a last known enabled state.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static readonly DiskRead _unreadable = new(DiskReadOutcome.Unreadable, null);

    /// <summary>
    /// The maintenance state file in the content root.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly string _filePath = Path.Combine(webHostEnvironment.ContentRootPath, "maintenance.json");

    /// <summary>
    /// JSON serialization settings for the state file.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static readonly JsonSerializerOptions _jsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    /// <inheritdoc />
    public async ValueTask<DiskRead> ReadAsync()
    {
        CachedDiskRead? cached = Volatile.Read(ref _cached);

        long now = timeProvider.GetTimestamp();

        if (cached is not null && timeProvider.GetElapsedTime(cached.CheckedAt, now) < _recheckInterval)
            return cached.Result;

        (bool readable, byte[]? content) = await ReadFileAsync();

        CachedDiskRead next = readable ? CheckReadable(cached, content, now) : CheckUnreadable(cached, now);

        CachedDiskRead? current = Interlocked.CompareExchange(ref _cached, next, cached);

        // A write or another read replaced the entry meanwhile; that entry is at least as recent as this read.
        return ReferenceEquals(current, cached) ? next.Result : current!.Result;
    }

    /// <inheritdoc />
    public async Task WriteAsync(PersistedMaintenanceState state)
    {
        byte[] content = JsonSerializer.SerializeToUtf8Bytes(state, _jsonOptions);

        await _writeLock.WaitAsync();

        var tempFilePath = $"{_filePath}.{Guid.NewGuid():N}.tmp";

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_filePath) ?? webHostEnvironment.ContentRootPath);

            await using (FileStream stream = new(tempFilePath, _writeOptions))
            {
                await stream.WriteAsync(content);
            }

            await RetryAsync(() => File.Move(tempFilePath, _filePath, true));

            Publish(new DiskRead(DiskReadOutcome.Loaded, state), content);
        }
        finally
        {
            DeleteTempFile(tempFilePath);

            _writeLock.Release();
        }
    }

    /// <inheritdoc />
    public async Task ClearAsync()
    {
        await _writeLock.WaitAsync();

        try
        {
            await RetryAsync(() =>
            {
                if (File.Exists(_filePath))
                {
                    File.Delete(_filePath);
                }
            });

            Publish(_missing, null);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    /// <summary>
    /// Caches a read that this store wrote.
    /// </summary>
    ///
    /// <param name="read">The read to cache.</param>
    /// <param name="content">The written content, or <c>null</c> when the file was deleted.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private void Publish(DiskRead read, byte[]? content)
        => Volatile.Write(ref _cached, new CachedDiskRead(read, content, read, timeProvider.GetTimestamp()));

    /// <summary>
    /// Creates the check of a file that could be read, parsing its content only when it differs from the known content.
    /// </summary>
    ///
    /// <param name="cached">The current check, or <c>null</c>.</param>
    /// <param name="content">The content of the file, or <c>null</c> when it is missing.</param>
    /// <param name="now">The <see cref="TimeProvider"/> timestamp of the check.</param>
    ///
    /// <returns>The new check.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private CachedDiskRead CheckReadable(CachedDiskRead? cached, byte[]? content, long now)
    {
        Volatile.Write(ref _reportedUnreadable, 0);

        // The same content keeps the same read, so it is parsed only once and the service reuses its snapshot.
        if (cached?.Known is { } known && HasSameContent(cached.Content, content))
            return cached with { Result = known, CheckedAt = now };

        DiskRead read = content is null ? _missing : Parse(content);

        return new CachedDiskRead(read, content, read, now);
    }

    /// <summary>
    /// Creates the check of a file that could not be read, keeping the known content.
    /// </summary>
    ///
    /// <param name="cached">The current check, or <c>null</c>.</param>
    /// <param name="now">The <see cref="TimeProvider"/> timestamp of the check.</param>
    ///
    /// <returns>The new check, whose result holds the last known enabled state, if any.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static CachedDiskRead CheckUnreadable(CachedDiskRead? cached, long now)
    {
        // The content of the file is unknown, so the last known content stays as it is and only the result changes.
        DiskRead result = cached switch
        {
            { Result.Outcome: DiskReadOutcome.Unreadable } => cached.Result,
            { Known: { Outcome: DiskReadOutcome.Loaded, State: { IsEnabled: true } state } } => new DiskRead(DiskReadOutcome.Unreadable, state),
            _ => _unreadable
        };

        return new CachedDiskRead(cached?.Known, cached?.Content, result, now);
    }

    /// <summary>
    /// Determines whether two contents of the state file are equal.
    /// </summary>
    ///
    /// <param name="known">The known content, or <c>null</c> for a missing file.</param>
    /// <param name="content">The content just read, or <c>null</c> for a missing file.</param>
    ///
    /// <returns><c>true</c> if both files are missing or hold the same bytes; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool HasSameContent(byte[]? known, byte[]? content)
        => known is null ? content is null : content is not null && known.AsSpan().SequenceEqual(content);

    /// <summary>
    /// Reads the content of the state file, retrying briefly while another process holds it.
    /// </summary>
    ///
    /// <returns>Whether the file could be read, and its content, or <c>null</c> when it is missing.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private async Task<(bool Readable, byte[]? Content)> ReadFileAsync()
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await using FileStream stream = new(_filePath, _readOptions);

                using MemoryStream content = new();

                await stream.CopyToAsync(content);

                return (true, content.ToArray());
            }
            catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
            {
                return (true, null);
            }
            catch (IOException) when (attempt < _readAttempts)
            {
                // Another process may hold the file for a moment, for example while it replaces it.
                await Task.Delay(TimeSpan.FromMilliseconds(20 * attempt), timeProvider);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                ReportUnreadable(exception);

                return (false, null);
            }
        }
    }

    /// <summary>
    /// Parses the content of the state file, logging why it is invalid.
    /// </summary>
    ///
    /// <param name="content">The content of the state file.</param>
    ///
    /// <returns>The read result; invalid IP address entries and root path prefixes are skipped.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private DiskRead Parse(byte[] content)
    {
        try
        {
            // The stream overload skips a UTF-8 byte order mark, which an editor may write.
            using MemoryStream json = new(content, false);

            var state = JsonSerializer.Deserialize<PersistedMaintenanceState>(json, _jsonOptions);

            if (state is not null)
                return new DiskRead(DiskReadOutcome.Loaded, SkipInvalidEntries(state));

            logger.LogError("The maintenance state file at {FilePath} holds no state; maintenance stays enabled", _filePath);

            return _corrupt;
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            logger.LogError(
                exception,
                "The maintenance state file at {FilePath} could not be parsed; maintenance stays enabled",
                _filePath
            );

            return _corrupt;
        }
    }

    /// <summary>
    /// Logs that the state file could not be read, once until the next successful read.
    /// </summary>
    ///
    /// <param name="exception">The exception of the failed read.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private void ReportUnreadable(Exception exception)
    {
        if (Interlocked.Exchange(ref _reportedUnreadable, 1) is 1) return;

        logger.LogWarning(
            exception,
            "The maintenance state file at {FilePath} could not be read; maintenance stays enabled until it can be read",
            _filePath
        );
    }

    /// <summary>
    /// Removes invalid IP address entries and root path prefixes, logging a warning for each kind.
    /// </summary>
    ///
    /// <param name="state">The state read from the file.</param>
    ///
    /// <returns>The state without the invalid entries.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private PersistedMaintenanceState SkipInvalidEntries(PersistedMaintenanceState state)
    {
        if (state.AllowedIpAddresses is { } entries && MaintenanceIpAddress.FindInvalid(entries) is { Count: > 0 } invalid)
        {
            logger.LogWarning(
                "The maintenance state file at {FilePath} lists invalid IP addresses {InvalidEntries}; they are skipped",
                _filePath,
                MaintenanceIpAddress.Describe(invalid)
            );

            state = state with { AllowedIpAddresses = [.. entries.Where(entry => MaintenanceIpAddress.TryParse(entry, out _))] };
        }

        if (state.AllowedPathPrefixes is not { } prefixes || !prefixes.Any(MaintenancePath.IsRoot))
            return state;

        logger.LogWarning(
            "The maintenance state file at {FilePath} lists the root path as an allowed path prefix; it is skipped",
            _filePath
        );

        state = state with { AllowedPathPrefixes = [.. prefixes.Where(prefix => !MaintenancePath.IsRoot(prefix))] };

        return state;
    }

    /// <summary>
    /// Deletes a temporary file if it still exists, logging a failure.
    /// </summary>
    ///
    /// <param name="tempFilePath">The path of the temporary file.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private void DeleteTempFile(string tempFilePath)
    {
        if (!File.Exists(tempFilePath)) return;

        try
        {
            File.Delete(tempFilePath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "The temporary maintenance state file at {FilePath} could not be deleted", tempFilePath);
        }
    }

    /// <summary>
    /// Runs a file operation, retrying briefly while another process blocks it.
    /// </summary>
    ///
    /// <param name="operation">The file operation.</param>
    ///
    /// <returns>A task that completes when the operation has succeeded.</returns>
    ///
    /// <exception cref="IOException">
    /// The operation still failed after the last attempt.
    /// </exception>
    /// <exception cref="UnauthorizedAccessException">
    /// The operation was still denied after the last attempt.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private async Task RetryAsync(Action operation)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                operation();

                return;
            }
            catch (Exception exception) when ((exception is IOException or UnauthorizedAccessException) && attempt < _replaceAttempts)
            {
                // Windows refuses to replace or delete a file that another process holds open.
                await Task.Delay(TimeSpan.FromMilliseconds(20 * attempt), timeProvider);
            }
        }
    }
}
