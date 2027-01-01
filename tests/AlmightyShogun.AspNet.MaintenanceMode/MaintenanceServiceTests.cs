using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Microsoft.Extensions.Logging.Abstractions;

namespace AlmightyShogun.AspNet.MaintenanceMode.Tests;

public sealed class MaintenanceServiceTests
{
    private readonly FakeTimeProvider _timeProvider = new(_now);

    // Far from the real clock, so a test that reads the system time instead of the TimeProvider fails.
    private static readonly DateTimeOffset _now = new(2035, 6, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task GetAsync_WhenNoStateFileExists_ReturnsADisabledStateWithTheDefaultMessage()
    {
        MaintenanceService service = Service(new FakeMaintenanceStore(), new MaintenanceOptions { DefaultMessage = "Back soon" });

        MaintenanceState state = await service.GetAsync();

        Assert.Equal(new MaintenanceState { IsEnabled = false, Message = "Back soon" }, state);
        Assert.False(await service.IsEnabledAsync());
    }

    [Fact]
    public async Task GetAsync_WhenTheStoredStateIsEnabled_ReturnsIt()
    {
        FakeMaintenanceStore store = FakeMaintenanceStore.Loaded(new PersistedMaintenanceState
        {
            IsEnabled = true,
            Message = "Upgrading",
            StartsAt = _now.AddMinutes(-5),
            EndsAt = _now.AddHours(1),
            EnabledAt = _now.AddMinutes(-10)
        });

        MaintenanceState state = await Service(store, new MaintenanceOptions { DefaultMessage = "Default" }).GetAsync();

        Assert.Equal(
            new MaintenanceState
            {
                IsEnabled = true,
                Message = "Upgrading",
                StartsAt = _now.AddMinutes(-5),
                EndsAt = _now.AddHours(1),
                EnabledAt = _now.AddMinutes(-10)
            },
            state
        );
    }

    [Fact]
    public async Task GetAsync_WhenTheStoredStateIsDisabled_ReturnsTheDisabledDefaults()
    {
        FakeMaintenanceStore store = FakeMaintenanceStore.Loaded(new PersistedMaintenanceState { IsEnabled = false, Message = "Stored" });

        MaintenanceState state = await Service(store, new MaintenanceOptions { DefaultMessage = "Default" }).GetAsync();

        Assert.Equal(new MaintenanceState { IsEnabled = false, Message = "Default" }, state);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(true, false)]
    public async Task GetSnapshotAsync_WhenTheFileIsCorruptOrUnreadable_KeepsMaintenanceOnWithTheDefaults(bool unreadable, bool redirect)
    {
        FakeMaintenanceStore store = new() { Read = new DiskRead(unreadable ? DiskReadOutcome.Unreadable : DiskReadOutcome.Corrupt, null) };
        MaintenanceOptions options = new()
        {
            DefaultMessage = "Default",
            AutoDisableWhenExpired = true,
            RedirectBlockedRequests = redirect,
            AllowedPaths = ["/health"],
            AllowedIpAddresses = ["10.0.0.1"]
        };

        MaintenanceSnapshot snapshot = await Service(store, options).GetSnapshotAsync(_now);

        Assert.True(snapshot.IsEnabled);
        Assert.True(snapshot.IsActiveAt(_now));
        Assert.Equal("Default", snapshot.Message);
        Assert.Null(snapshot.EnabledAt);
        Assert.Null(snapshot.StartsAt);
        Assert.Null(snapshot.EndsAt);
        Assert.Equal(redirect, snapshot.RedirectBlockedRequests);
        Assert.Equal([new PathString("/health")], snapshot.AllowedPaths);
        Assert.True(snapshot.AllowedIpAddresses.Contains(System.Net.IPAddress.Parse("10.0.0.1")));
    }

    [Fact]
    public async Task GetSnapshotAsync_WhenTheFileIsUnreadableWithAnEnabledLastKnownState_ServesThatState()
    {
        PersistedMaintenanceState state = new() { IsEnabled = true, Message = "Known", EndsAt = _now.AddMinutes(5), AutoDisableWhenExpired = true };
        FakeMaintenanceStore store = new() { Read = new DiskRead(DiskReadOutcome.Unreadable, state) };

        MaintenanceSnapshot snapshot = await Service(store, new MaintenanceOptions { DefaultMessage = "Default" }).GetSnapshotAsync(_now);

        Assert.True(snapshot.IsEnabled);
        Assert.Same(state, snapshot.Source);
    }

    [Theory]
    [InlineData(-60)]
    [InlineData(0)]
    public async Task GetSnapshotAsync_WhenTheFileIsUnreadableAndTheLastKnownStateHasExpired_KeepsMaintenanceOnWithTheDefaults(int endsInSeconds)
    {
        PersistedMaintenanceState state = new()
        {
            IsEnabled = true,
            Message = "Known",
            EndsAt = _now.AddSeconds(endsInSeconds),
            AutoDisableWhenExpired = true
        };
        FakeMaintenanceStore store = new() { Read = new DiskRead(DiskReadOutcome.Unreadable, state) };

        MaintenanceSnapshot snapshot = await Service(store, new MaintenanceOptions { DefaultMessage = "Default" }).GetSnapshotAsync(_now);

        Assert.True(snapshot.IsEnabled);
        Assert.True(snapshot.IsActiveAt(_now));
        Assert.Equal("Default", snapshot.Message);
        Assert.Null(snapshot.EndsAt);
    }

    [Fact]
    public async Task GetSnapshotAsync_WhenGivenATime_DecidesExpiryAtThatTime()
    {
        PersistedMaintenanceState state = new() { IsEnabled = true, EndsAt = _now.AddMinutes(1), AutoDisableWhenExpired = true };
        MaintenanceService service = Service(FakeMaintenanceStore.Loaded(state), new MaintenanceOptions());

        Assert.True((await service.GetSnapshotAsync(_now)).IsEnabled);
        Assert.False((await service.GetSnapshotAsync(_now.AddMinutes(1))).IsEnabled);
    }

    [Theory]
    [InlineData(-60)]
    [InlineData(0)]
    public async Task GetAsync_WhenTheWindowHasExpiredAndAutoDisableIsOn_ReturnsADisabledStateWithoutDates(int endsInSeconds)
    {
        FakeMaintenanceStore store = FakeMaintenanceStore.Loaded(new PersistedMaintenanceState
        {
            IsEnabled = true,
            Message = "Stored",
            StartsAt = _now.AddHours(-1),
            EndsAt = _now.AddSeconds(endsInSeconds),
            EnabledAt = _now.AddHours(-2),
            AutoDisableWhenExpired = true
        });
        MaintenanceService service = Service(store, new MaintenanceOptions { DefaultMessage = "Default" });

        Assert.Equal(new MaintenanceState { IsEnabled = false, Message = "Default" }, await service.GetAsync());
        Assert.False(await service.IsEnabledAsync());
        Assert.Equal(0, store.ClearCount);
    }

    [Fact]
    public async Task GetAsync_WhenTheWindowHasExpiredWithoutAutoDisable_StaysEnabled()
    {
        FakeMaintenanceStore store = FakeMaintenanceStore.Loaded(new PersistedMaintenanceState
        {
            IsEnabled = true,
            Message = "Stored",
            EndsAt = _now.AddMinutes(-1),
            AutoDisableWhenExpired = false
        });
        MaintenanceService service = Service(store, new MaintenanceOptions { AutoDisableWhenExpired = true });

        MaintenanceState state = await service.GetAsync();

        Assert.True(state.IsEnabled);
        Assert.Equal("Stored", state.Message);
        Assert.Equal(_now.AddMinutes(-1), state.EndsAt);
    }

    [Fact]
    public async Task GetAsync_WhenTheTimeProviderPassesTheEnd_DisablesAtReadTimeAndKeepsTheFile()
    {
        using TestDirectory directory = new();
        TestWebHostEnvironment environment = new(directory.Path);
        FileMaintenanceStore store = new(environment, _timeProvider, NullLogger<FileMaintenanceStore>.Instance);
        MaintenanceService service = Service(store, new MaintenanceOptions { DefaultMessage = "Default" });

        await service.EnableAsync(new MaintenanceRequest { EndsAt = _now.AddMinutes(1), AutoDisableWhenExpired = true });

        Assert.True(await service.IsEnabledAsync());

        _timeProvider.Advance(TimeSpan.FromMinutes(1));

        Assert.Equal(new MaintenanceState { IsEnabled = false, Message = "Default" }, await service.GetAsync());
        Assert.True(File.Exists(directory.StateFilePath));
    }

    [Fact]
    public async Task GetSnapshotAsync_WhenTheWindowStartsLater_IsEnabledButNotActiveUntilItStarts()
    {
        PersistedMaintenanceState state = new() { IsEnabled = true, StartsAt = _now.AddMinutes(10) };
        FakeMaintenanceStore store = FakeMaintenanceStore.Loaded(state);
        MaintenanceService service = Service(store, new MaintenanceOptions());

        MaintenanceSnapshot snapshot = await service.GetSnapshotAsync(_now);

        Assert.True(await service.IsEnabledAsync());
        Assert.False(snapshot.IsActiveAt(_timeProvider.GetUtcNow()));

        _timeProvider.Advance(TimeSpan.FromMinutes(10));

        Assert.True(snapshot.IsActiveAt(_timeProvider.GetUtcNow()));
    }

    [Fact]
    public async Task GetSnapshotAsync_WhenTheStoreReturnsTheSameState_ReusesTheSnapshot()
    {
        PersistedMaintenanceState state = new() { IsEnabled = true, AllowedPaths = ["/health"] };
        FakeMaintenanceStore store = FakeMaintenanceStore.Loaded(state);
        MaintenanceService service = Service(store, new MaintenanceOptions());

        MaintenanceSnapshot first = await service.GetSnapshotAsync(_now);

        Assert.Same(first, await service.GetSnapshotAsync(_now));
    }

    [Fact]
    public async Task GetSnapshotAsync_WhenTheStoreReturnsAnotherState_ResolvesANewSnapshot()
    {
        FakeMaintenanceStore store = FakeMaintenanceStore.Loaded(new PersistedMaintenanceState { IsEnabled = true, Message = "First" });
        MaintenanceService service = Service(store, new MaintenanceOptions());
        MaintenanceSnapshot first = await service.GetSnapshotAsync(_now);

        store.Read = new DiskRead(DiskReadOutcome.Loaded, new PersistedMaintenanceState { IsEnabled = true, Message = "Second" });

        MaintenanceSnapshot second = await service.GetSnapshotAsync(_now);

        Assert.NotSame(first, second);
        Assert.Equal("Second", second.Message);
    }

    [Fact]
    public async Task GetSnapshotAsync_WhenTheStateHasLists_NormalizesThem()
    {
        FakeMaintenanceStore store = FakeMaintenanceStore.Loaded(new PersistedMaintenanceState
        {
            IsEnabled = true,
            AllowedPaths = ["health/", "/HEALTH", " ", "/status/"],
            AllowedPathPrefixes = ["api/", "/API"]
        });

        MaintenanceSnapshot snapshot = await Service(store, new MaintenanceOptions { AllowedPaths = ["/ignored"] }).GetSnapshotAsync(_now);

        Assert.Equal([new PathString("/health"), new PathString("/status")], snapshot.AllowedPaths);
        Assert.Equal([new PathString("/api")], snapshot.AllowedPathPrefixes);
    }

    [Fact]
    public async Task GetSnapshotAsync_WhenTheStateHasNoLists_UsesTheConfiguredLists()
    {
        FakeMaintenanceStore store = FakeMaintenanceStore.Loaded(new PersistedMaintenanceState { IsEnabled = true });
        MaintenanceOptions options = new()
        {
            AllowedPaths = ["/health"],
            AllowedPathPrefixes = ["/api"],
            AllowedIpAddresses = ["10.0.0.1"]
        };

        MaintenanceSnapshot snapshot = await Service(store, options).GetSnapshotAsync(_now);

        Assert.Equal([new PathString("/health")], snapshot.AllowedPaths);
        Assert.Equal([new PathString("/api")], snapshot.AllowedPathPrefixes);
        Assert.True(snapshot.AllowedIpAddresses.Contains(System.Net.IPAddress.Parse("10.0.0.1")));
    }

    [Fact]
    public async Task EnableAsync_WhenTheRequestIsEmpty_WritesTheConfiguredDefaults()
    {
        FakeMaintenanceStore store = new();
        MaintenanceOptions options = new()
        {
            DefaultMessage = "Default",
            AutoDisableWhenExpired = true,
            RedirectBlockedRequests = false,
            AllowedPaths = ["health/", "/HEALTH"],
            AllowedPathPrefixes = ["/api/"],
            AllowedIpAddresses = ["10.0.0.1", "10.0.0.1", "::1"]
        };

        await Service(store, options).EnableAsync(new MaintenanceRequest());

        PersistedMaintenanceState? written = store.Written;

        Assert.NotNull(written);
        Assert.True(written.IsEnabled);
        Assert.Equal("Default", written.Message);
        Assert.Equal(_now, written.EnabledAt);
        Assert.Null(written.StartsAt);
        Assert.Null(written.EndsAt);
        Assert.True(written.AutoDisableWhenExpired);
        Assert.False(written.RedirectBlockedRequests);
        Assert.Equal(["/health"], written.AllowedPaths);
        Assert.Equal(["/api"], written.AllowedPathPrefixes);
        Assert.Equal(["10.0.0.1", "::1"], written.AllowedIpAddresses);
    }

    [Fact]
    public async Task EnableAsync_WhenTheRequestHasValues_WritesThemInsteadOfTheDefaults()
    {
        FakeMaintenanceStore store = new();
        MaintenanceOptions options = new() { DefaultMessage = "Default", AllowedPaths = ["/health"], AllowedIpAddresses = ["10.0.0.1"] };
        MaintenanceRequest request = new()
        {
            Message = "Requested",
            StartsAt = _now.AddMinutes(5),
            EndsAt = _now.AddMinutes(30),
            AutoDisableWhenExpired = true,
            RedirectBlockedRequests = false,
            AllowedPaths = [],
            AllowedPathPrefixes = ["/hooks"],
            AllowedIpAddresses = ["::1"]
        };

        await Service(store, options).EnableAsync(request);

        PersistedMaintenanceState? written = store.Written;

        Assert.NotNull(written);
        Assert.Equal("Requested", written.Message);
        Assert.Equal(_now.AddMinutes(5), written.StartsAt);
        Assert.Equal(_now.AddMinutes(30), written.EndsAt);
        Assert.True(written.AutoDisableWhenExpired);
        Assert.False(written.RedirectBlockedRequests);
        Assert.Empty(written.AllowedPaths!);
        Assert.Equal(["/hooks"], written.AllowedPathPrefixes);
        Assert.Equal(["::1"], written.AllowedIpAddresses);
    }

    [Fact]
    public async Task EnableAsync_WhenTheRequestIsNull_ThrowsArgumentNullException()
    {
        FakeMaintenanceStore store = new();

        await Assert.ThrowsAsync<ArgumentNullException>(() => Service(store, new MaintenanceOptions()).EnableAsync(null!));
        Assert.Null(store.Written);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task EnableAsync_WhenTheWindowDoesNotEndAfterItStarts_ThrowsArgumentException(int endsAfterStartInSeconds)
    {
        FakeMaintenanceStore store = new();
        MaintenanceRequest request = new() { StartsAt = _now, EndsAt = _now.AddSeconds(endsAfterStartInSeconds) };

        MaintenanceService service = Service(store, new MaintenanceOptions());

        ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => service.EnableAsync(request));

        Assert.Equal("request", exception.ParamName);
        Assert.Null(store.Written);
    }

    [Theory]
    [InlineData("10.1")]
    [InlineData("192.168.1")]
    [InlineData("010.0.0.1")]
    [InlineData("10.0.0.0/8")]
    [InlineData("not-an-address")]
    [InlineData("::1%")]
    [InlineData("fe80::1%no-such-interface")]
    public async Task EnableAsync_WhenAnAddressIsNotASingleAddress_ThrowsArgumentExceptionNamingIt(string entry)
    {
        FakeMaintenanceStore store = new();
        MaintenanceRequest request = new() { AllowedIpAddresses = ["10.0.0.1", entry] };

        MaintenanceService service = Service(store, new MaintenanceOptions());

        ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => service.EnableAsync(request));

        Assert.Equal("request", exception.ParamName);
        Assert.Contains($"'{entry}'", exception.Message);
        Assert.Null(store.Written);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("//")]
    [InlineData(" / ")]
    public async Task EnableAsync_WhenAPrefixIsTheRoot_ThrowsArgumentException(string prefix)
    {
        FakeMaintenanceStore store = new();
        MaintenanceRequest request = new() { AllowedPathPrefixes = ["/api", prefix] };

        MaintenanceService service = Service(store, new MaintenanceOptions());

        ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => service.EnableAsync(request));

        Assert.Equal("request", exception.ParamName);
        Assert.Null(store.Written);
    }

    [Fact]
    public async Task EnableAsync_WhenCalled_IsVisibleToTheNextRead()
    {
        MaintenanceService service = Service(new FakeMaintenanceStore(), new MaintenanceOptions());

        await service.EnableAsync(new MaintenanceRequest { Message = "Now" });

        Assert.Equal(new MaintenanceState { IsEnabled = true, Message = "Now", EnabledAt = _now }, await service.GetAsync());
    }

    [Fact]
    public async Task DisableAsync_WhenCalled_ClearsTheStore()
    {
        FakeMaintenanceStore store = FakeMaintenanceStore.Loaded(new PersistedMaintenanceState { IsEnabled = true });
        MaintenanceService service = Service(store, new MaintenanceOptions());

        await service.DisableAsync();

        Assert.Equal(1, store.ClearCount);
        Assert.False(await service.IsEnabledAsync());
    }

    private MaintenanceService Service(IMaintenanceStore store, MaintenanceOptions options)
        => new(Options.Create(options), store, _timeProvider);
}
