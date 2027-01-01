using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using System.Runtime.Versioning;

namespace AlmightyShogun.AspNet.MaintenanceMode.Tests;

public sealed class FileMaintenanceStoreTests : IDisposable
{
    private readonly TestDirectory _directory = new();

    private readonly RecordingLogger<FileMaintenanceStore> _logger = new();

    private readonly SignalingTimeProvider _timeProvider = new(new DateTimeOffset(2027, 1, 1, 12, 0, 0, TimeSpan.Zero));

    private const string _windowsOnly = "Only Windows refuses to open, replace or delete a file that another handle holds.";

    [Fact]
    public async Task ReadAsync_WhenNoFileExists_ReturnsMissing()
    {
        DiskRead read = await Store().ReadAsync();

        Assert.Equal(DiskReadOutcome.Missing, read.Outcome);
        Assert.Null(read.State);
    }

    [Fact]
    public async Task ReadAsync_WhenTheFileHoldsAState_ReturnsItLoaded()
    {
        File.WriteAllText(_directory.StateFilePath, """
            {
              "isEnabled": true,
              "message": "Upgrading",
              "startsAt": "2027-01-01T11:00:00+00:00",
              "endsAt": "2027-01-01T13:00:00+00:00",
              "enabledAt": "2027-01-01T10:00:00+00:00",
              "autoDisableWhenExpired": true,
              "redirectBlockedRequests": false,
              "allowedPaths": ["/health"],
              "allowedIpAddresses": ["10.0.0.1"],
              "allowedPathPrefixes": ["/api"]
            }
            """);

        DiskRead read = await Store().ReadAsync();

        Assert.Equal(DiskReadOutcome.Loaded, read.Outcome);
        Assert.NotNull(read.State);
        Assert.True(read.State.IsEnabled);
        Assert.Equal("Upgrading", read.State.Message);
        Assert.Equal(new DateTimeOffset(2027, 1, 1, 11, 0, 0, TimeSpan.Zero), read.State.StartsAt);
        Assert.Equal(new DateTimeOffset(2027, 1, 1, 13, 0, 0, TimeSpan.Zero), read.State.EndsAt);
        Assert.Equal(new DateTimeOffset(2027, 1, 1, 10, 0, 0, TimeSpan.Zero), read.State.EnabledAt);
        Assert.True(read.State.AutoDisableWhenExpired);
        Assert.False(read.State.RedirectBlockedRequests);
        Assert.Equal(["/health"], read.State.AllowedPaths);
        Assert.Equal(["10.0.0.1"], read.State.AllowedIpAddresses);
        Assert.Equal(["/api"], read.State.AllowedPathPrefixes);
    }

    [Fact]
    public async Task ReadAsync_WhenTheFileHasTheOldRevisionProperty_IgnoresIt()
    {
        File.WriteAllText(_directory.StateFilePath, """{ "revision": 7, "isEnabled": true, "message": "Old format" }""");

        DiskRead read = await Store().ReadAsync();

        Assert.Equal(DiskReadOutcome.Loaded, read.Outcome);
        Assert.Equal("Old format", read.State?.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("""{ "isEnabled": "yes" }""")]
    public async Task ReadAsync_WhenTheFileIsCorruptOrEmpty_ReturnsCorruptAndLogsAnError(string content)
    {
        File.WriteAllText(_directory.StateFilePath, content);

        DiskRead read = await Store().ReadAsync();

        Assert.Equal(DiskReadOutcome.Corrupt, read.Outcome);
        Assert.Null(read.State);
        Assert.Contains(_logger.Entries, entry => entry.Level is LogLevel.Error && entry.Message.Contains(_directory.StateFilePath));
    }

    [Fact]
    public async Task ReadAsync_WhenTheFileStartsWithAByteOrderMark_LoadsIt()
    {
        File.WriteAllText(_directory.StateFilePath, """{ "isEnabled": true, "message": "Edited" }""", new UTF8Encoding(true));

        DiskRead read = await Store().ReadAsync();

        Assert.Equal(DiskReadOutcome.Loaded, read.Outcome);
        Assert.Equal("Edited", read.State?.Message);
    }

    [Fact]
    public async Task ReadAsync_WhenTheFileListsInvalidEntries_SkipsThemWithAWarning()
    {
        File.WriteAllText(_directory.StateFilePath, """
            {
              "isEnabled": true,
              "allowedIpAddresses": ["10.0.0.1", "10.1", "10.0.0.0/8", "::1", "::1%", "fe80::1%no-such-interface"],
              "allowedPathPrefixes": ["/api", "/", "//"]
            }
            """);

        DiskRead read = await Store().ReadAsync();

        Assert.Equal(DiskReadOutcome.Loaded, read.Outcome);
        Assert.Equal(["10.0.0.1", "::1"], read.State?.AllowedIpAddresses);
        Assert.Equal(["/api"], read.State?.AllowedPathPrefixes);
        Assert.Equal(2, _logger.Entries.Count(entry => entry.Level is LogLevel.Warning));
    }

    [Fact]
    public async Task ReadAsync_WhenAnotherProcessHoldsTheFileOpenForWriting_StillReadsIt()
    {
        WriteState("Shared");

        await using FileStream writer = new(_directory.StateFilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite);

        DiskRead read = await Store().ReadAsync();

        Assert.Equal(DiskReadOutcome.Loaded, read.Outcome);
        Assert.Equal("Shared", read.State?.Message);
    }

    [Fact]
    public async Task ReadAsync_WhenAnotherWriterChangesTheFile_ShowsTheChangeOnlyAfterTheRecheckInterval()
    {
        FileMaintenanceStore store = Store();
        WriteState("First");
        await store.ReadAsync();

        WriteState("Second, longer");

        Assert.Equal("First", (await store.ReadAsync()).State?.Message);

        _timeProvider.Advance(TimeSpan.FromMilliseconds(999));

        Assert.Equal("First", (await store.ReadAsync()).State?.Message);

        _timeProvider.Advance(TimeSpan.FromMilliseconds(1));

        Assert.Equal("Second, longer", (await store.ReadAsync()).State?.Message);
    }

    [Fact]
    public async Task ReadAsync_WhenTheFileIsUnchangedAfterTheRecheckInterval_ReturnsTheCachedRead()
    {
        FileMaintenanceStore store = Store();
        WriteState("Unchanged");
        DiskRead first = await store.ReadAsync();

        _timeProvider.Advance(TimeSpan.FromSeconds(5));

        Assert.Same(first, await store.ReadAsync());
    }

    [Fact]
    public async Task ReadAsync_WhenAnotherWriterReplacesTheFileWithTheSameLengthAndWriteTime_ShowsTheChange()
    {
        FileMaintenanceStore store = Store();
        WriteState("First");
        DateTime writeTime = File.GetLastWriteTimeUtc(_directory.StateFilePath);
        await store.ReadAsync();

        WriteState("Other");
        File.SetLastWriteTimeUtc(_directory.StateFilePath, writeTime);
        _timeProvider.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal("Other", (await store.ReadAsync()).State?.Message);
    }

    [Fact]
    public async Task ReadAsync_WhenTheFileIsRewrittenWithTheSameContent_ReturnsTheCachedRead()
    {
        FileMaintenanceStore store = Store();
        WriteState("Same");
        DiskRead first = await store.ReadAsync();

        WriteState("Same");
        File.SetLastWriteTimeUtc(_directory.StateFilePath, File.GetLastWriteTimeUtc(_directory.StateFilePath).AddMinutes(1));
        _timeProvider.Advance(TimeSpan.FromSeconds(1));

        Assert.Same(first, await store.ReadAsync());
    }

    [Fact]
    public async Task ReadAsync_WhenACorruptFileStaysTheSame_ParsesAndLogsItOnce()
    {
        FileMaintenanceStore store = Store();
        File.WriteAllText(_directory.StateFilePath, "{");
        await store.ReadAsync();

        _timeProvider.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(DiskReadOutcome.Corrupt, (await store.ReadAsync()).Outcome);
        Assert.Single(_logger.Entries, entry => entry.Level is LogLevel.Error);
    }

    [Fact]
    public async Task ReadAsync_WhenAnotherWriterDeletesTheFile_ReturnsMissingAfterTheRecheckInterval()
    {
        FileMaintenanceStore store = Store();
        WriteState("Deleted soon");
        await store.ReadAsync();

        File.Delete(_directory.StateFilePath);

        Assert.Equal(DiskReadOutcome.Loaded, (await store.ReadAsync()).Outcome);

        _timeProvider.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(DiskReadOutcome.Missing, (await store.ReadAsync()).Outcome);
    }

    [Fact]
    public async Task ReadAsync_WhenASecondStoreWrites_ShowsTheChangeAfterTheRecheckInterval()
    {
        FileMaintenanceStore reader = Store();
        FileMaintenanceStore writer = Store();
        await reader.ReadAsync();

        await writer.WriteAsync(new PersistedMaintenanceState { IsEnabled = true, Message = "From the other instance" });

        Assert.Equal(DiskReadOutcome.Missing, (await reader.ReadAsync()).Outcome);

        _timeProvider.Advance(TimeSpan.FromSeconds(1));

        DiskRead read = await reader.ReadAsync();

        Assert.Equal(DiskReadOutcome.Loaded, read.Outcome);
        Assert.Equal("From the other instance", read.State?.Message);
    }

    [Fact]
    public async Task ReadAsync_WhenTheFileCannotBeReadAfterAnEnabledState_ReturnsUnreadableWithTheLastKnownState()
    {
        FileMaintenanceStore store = Store();
        WriteState("Known");
        await store.ReadAsync();

        WriteState("Newer, not yet readable");
        _timeProvider.Advance(TimeSpan.FromSeconds(1));

        using (new UnreadableFile(_directory.StateFilePath))
        {
            DiskRead whileUnreadable = await ReadAsync(store);

            Assert.Equal(DiskReadOutcome.Unreadable, whileUnreadable.Outcome);
            Assert.Equal("Known", whileUnreadable.State?.Message);
        }

        _timeProvider.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal("Newer, not yet readable", (await store.ReadAsync()).State?.Message);
    }

    [Fact]
    public async Task ReadAsync_WhenTheFileCannotBeReadWithoutAnEnabledState_ReturnsUnreadableUntilItCanBeRead()
    {
        FileMaintenanceStore store = Store();
        WriteState("Unreadable", false);

        using (new UnreadableFile(_directory.StateFilePath))
        {
            DiskRead whileUnreadable = await ReadAsync(store);

            Assert.Equal(DiskReadOutcome.Unreadable, whileUnreadable.Outcome);
            Assert.Null(whileUnreadable.State);
        }

        _timeProvider.Advance(TimeSpan.FromSeconds(1));

        DiskRead read = await store.ReadAsync();

        Assert.Equal(DiskReadOutcome.Loaded, read.Outcome);
        Assert.Equal("Unreadable", read.State?.Message);
    }

    [Fact]
    public async Task ReadAsync_WhenTheLastKnownStateIsDisabledAndTheFileCannotBeRead_ReturnsUnreadableWithoutAState()
    {
        FileMaintenanceStore store = Store();
        WriteState("Disabled", false);
        await store.ReadAsync();

        WriteState("Changed while disabled", false);
        _timeProvider.Advance(TimeSpan.FromSeconds(1));

        using UnreadableFile unreadable = new(_directory.StateFilePath);

        DiskRead read = await ReadAsync(store);

        Assert.Equal(DiskReadOutcome.Unreadable, read.Outcome);
        Assert.Null(read.State);
    }

    [Fact]
    public async Task ReadAsync_WhenTheFileWasUnreadable_DoesNotTryItAgainUntilTheRecheckInterval()
    {
        FileMaintenanceStore store = Store();
        WriteState("Readable again");

        using (new UnreadableFile(_directory.StateFilePath))
        {
            Assert.Equal(DiskReadOutcome.Unreadable, (await ReadAsync(store)).Outcome);
        }

        // The file can be read now, but the store does not look before the interval has passed.
        Assert.Equal(DiskReadOutcome.Unreadable, (await store.ReadAsync()).Outcome);

        _timeProvider.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal("Readable again", (await store.ReadAsync()).State?.Message);
    }

    [Fact]
    public async Task ReadAsync_WhenTheFileBecomesReadableWithTheKnownContent_ReturnsTheKnownRead()
    {
        FileMaintenanceStore store = Store();
        WriteState("Known");
        DiskRead first = await store.ReadAsync();
        _timeProvider.Advance(TimeSpan.FromSeconds(1));

        using (new UnreadableFile(_directory.StateFilePath))
        {
            Assert.Equal(DiskReadOutcome.Unreadable, (await ReadAsync(store)).Outcome);
        }

        _timeProvider.Advance(TimeSpan.FromSeconds(1));

        Assert.Same(first, await store.ReadAsync());
    }

    [Fact]
    public async Task ReadAsync_WhenAFileThatWasUnreadableIsDeleted_ReturnsMissing()
    {
        FileMaintenanceStore store = Store();
        WriteState("Deleted while unreadable");

        using (new UnreadableFile(_directory.StateFilePath))
        {
            Assert.Equal(DiskReadOutcome.Unreadable, (await ReadAsync(store)).Outcome);
        }

        File.Delete(_directory.StateFilePath);
        _timeProvider.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(DiskReadOutcome.Missing, (await store.ReadAsync()).Outcome);
    }

    [Fact]
    public async Task ReadAsync_WhenTheFileStaysUnreadable_LogsOneWarning()
    {
        FileMaintenanceStore store = Store();
        WriteState("Unreadable");

        using UnreadableFile unreadable = new(_directory.StateFilePath);

        await ReadAsync(store);
        _timeProvider.Advance(TimeSpan.FromSeconds(1));
        await ReadAsync(store);

        LogEntry warning = Assert.Single(_logger.Entries);

        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.True(warning.Exception is IOException or UnauthorizedAccessException, $"Unexpected {warning.Exception?.GetType()}");
    }

    [Fact]
    [UnsupportedOSPlatform("windows")]
    public async Task ReadAsync_WhenTheDirectoryCannotBeSearched_ReturnsUnreadableWithTheLastKnownState()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows has no search permission bit on a directory.");
        Assert.SkipWhen(Environment.IsPrivilegedProcess, "The process runs as root, which searches a directory whatever its mode.");

        FileMaintenanceStore store = Store();
        WriteState("Known");
        await store.ReadAsync();
        _timeProvider.Advance(TimeSpan.FromSeconds(1));

        File.SetUnixFileMode(_directory.Path, UnixFileMode.None);

        DiskRead read;

        try
        {
            read = await store.ReadAsync();
        }
        finally
        {
            File.SetUnixFileMode(_directory.Path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        // The file exists but cannot be reached, which must not count as a missing file.
        Assert.Equal(DiskReadOutcome.Unreadable, read.Outcome);
        Assert.Equal("Known", read.State?.Message);
    }

    [Fact]
    public async Task ReadAsync_WhenTheFileIsReleasedDuringTheRetries_ReadsIt()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), _windowsOnly);

        FileMaintenanceStore store = Store();
        WriteState("Released");

        FileStream blocker = new(_directory.StateFilePath, FileMode.Open, FileAccess.Read, FileShare.None);
        Task timerCreated = _timeProvider.TimerCreated;
        Task<DiskRead> read = store.ReadAsync().AsTask();

        // The first attempt failed, and the store waits for its first retry.
        Assert.Same(timerCreated, await Task.WhenAny(timerCreated, read));

        await blocker.DisposeAsync();
        _timeProvider.Advance(_timeProvider.LastDueTime);

        Assert.Equal("Released", (await read).State?.Message);
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public async Task WriteAsync_WhenCalled_MakesTheStateVisibleAtOnceAndWritesTheFile()
    {
        FileMaintenanceStore store = Store();
        await store.ReadAsync();
        PersistedMaintenanceState state = new() { IsEnabled = true, Message = "Written", AllowedPaths = ["/health"] };

        await store.WriteAsync(state);

        DiskRead read = await store.ReadAsync();

        Assert.Equal(DiskReadOutcome.Loaded, read.Outcome);
        Assert.Same(state, read.State);
        PersistedMaintenanceState? file = ReadFile();

        Assert.Equal("Written", file?.Message);
        Assert.Equal(["/health"], file?.AllowedPaths);
        Assert.Empty(_directory.TempFiles());
    }

    [Fact]
    public async Task WriteAsync_WhenTheRecheckIntervalPassesAfterTheWrite_KeepsTheWrittenState()
    {
        FileMaintenanceStore store = Store();
        PersistedMaintenanceState state = new() { IsEnabled = true, Message = "Own write" };

        await store.WriteAsync(state);
        _timeProvider.Advance(TimeSpan.FromSeconds(5));

        Assert.Same(state, (await store.ReadAsync()).State);
    }

    [Fact]
    public async Task WriteAsync_WhenTheContentRootDoesNotExist_CreatesIt()
    {
        string contentRoot = Path.Combine(_directory.Path, "missing", "root");
        FileMaintenanceStore store = new(new TestWebHostEnvironment(contentRoot), _timeProvider, _logger);

        await store.WriteAsync(new PersistedMaintenanceState { IsEnabled = true });

        Assert.True(File.Exists(Path.Combine(contentRoot, "maintenance.json")));
    }

    [Fact]
    public async Task WriteAsync_WhenTheReplaceStaysBlocked_ThrowsAndDeletesTheTempFile()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), _windowsOnly);

        FileMaintenanceStore store = Store();
        WriteState("Original");
        DiskRead before = await store.ReadAsync();

        await using (new FileStream(_directory.StateFilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Exception exception = await Assert.ThrowsAnyAsync<Exception>(
                () => CompleteAsync(() => store.WriteAsync(new PersistedMaintenanceState { IsEnabled = true, Message = "Blocked" }))
            );

            Assert.True(exception is IOException or UnauthorizedAccessException, $"Unexpected {exception.GetType()}: {exception.Message}");
        }

        Assert.Empty(_directory.TempFiles());
        Assert.Equal("Original", ReadFile()?.Message);
        Assert.Same(before, await store.ReadAsync());
    }

    [Fact]
    public async Task WriteAsync_WhenTheBlockEndsDuringTheRetries_ReplacesTheFile()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), _windowsOnly);

        FileMaintenanceStore store = Store();
        await store.WriteAsync(new PersistedMaintenanceState { IsEnabled = true, Message = "Original" });

        FileStream blocker = new(_directory.StateFilePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        Task timerCreated = _timeProvider.TimerCreated;
        Task write = store.WriteAsync(new PersistedMaintenanceState { IsEnabled = true, Message = "Replaced" });

        // The first replace attempt failed, and the store waits for its first retry.
        Assert.Same(timerCreated, await Task.WhenAny(timerCreated, write));

        await blocker.DisposeAsync();
        _timeProvider.Advance(_timeProvider.LastDueTime);
        await write;

        Assert.Equal("Replaced", ReadFile()?.Message);
        Assert.Empty(_directory.TempFiles());
    }

    [Fact]
    public async Task ClearAsync_WhenTheFileExists_DeletesItAndReadsMissingAtOnce()
    {
        FileMaintenanceStore store = Store();
        WriteState("Enabled");
        await store.ReadAsync();

        await store.ClearAsync();

        Assert.False(File.Exists(_directory.StateFilePath));
        Assert.Equal(DiskReadOutcome.Missing, (await store.ReadAsync()).Outcome);
    }

    [Fact]
    public async Task ClearAsync_WhenNoFileExists_Succeeds()
    {
        FileMaintenanceStore store = Store();

        await store.ClearAsync();

        Assert.Equal(DiskReadOutcome.Missing, (await store.ReadAsync()).Outcome);
    }

    [Fact]
    public async Task ClearAsync_WhenTheDeleteStaysBlocked_ThrowsAndKeepsTheFile()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), _windowsOnly);

        FileMaintenanceStore store = Store();
        WriteState("Still here");
        await store.ReadAsync();

        await using (new FileStream(_directory.StateFilePath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Exception exception = await Assert.ThrowsAnyAsync<Exception>(() => CompleteAsync(store.ClearAsync));

            Assert.True(exception is IOException or UnauthorizedAccessException, $"Unexpected {exception.GetType()}: {exception.Message}");
        }

        Assert.True(File.Exists(_directory.StateFilePath));
        Assert.Equal("Still here", (await store.ReadAsync()).State?.Message);
    }

    public void Dispose() => _directory.Dispose();

    private FileMaintenanceStore Store() => new(new TestWebHostEnvironment(_directory.Path), _timeProvider, _logger);

    // Runs a store operation to its end, advancing the clock over each retry delay as soon as the store waits for it.
    private async Task CompleteAsync(Func<Task> start)
    {
        Task timerCreated = _timeProvider.TimerCreated;
        Task operation = start();

        while (await Task.WhenAny(timerCreated, operation) != operation)
        {
            timerCreated = _timeProvider.TimerCreated;
            _timeProvider.Advance(_timeProvider.LastDueTime);
        }

        await operation;
    }

    private async Task<DiskRead> ReadAsync(FileMaintenanceStore store)
    {
        DiskRead? read = null;

        await CompleteAsync(async () => read = await store.ReadAsync());

        return read!;
    }

    private void WriteState(string message, bool enabled = true)
        => File.WriteAllText(_directory.StateFilePath, JsonSerializer.Serialize(new { isEnabled = enabled, message }));

    private PersistedMaintenanceState? ReadFile()
        => JsonSerializer.Deserialize<PersistedMaintenanceState>(File.ReadAllText(_directory.StateFilePath), JsonSerializerOptions.Web);
}
