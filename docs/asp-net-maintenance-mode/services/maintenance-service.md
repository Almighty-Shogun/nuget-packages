# MaintenanceService

Reads and changes maintenance mode. Application code depends on `IMaintenanceService`.

State is held in `maintenance.json` in the application content root. The file is read and its content compared once per second, so any change to it, by another instance or by hand, is seen within about a second, also one that keeps the file's length and timestamp.

::: warning
Each instance reads the `maintenance.json` in its own content root. In a multi-instance deployment, either give every instance the same content root or call `EnableAsync` on each one, or some instances stay online while others do not.
:::

## GetAsync

Returns the current [`MaintenanceState`](../records/maintenance-state). With no state file, it returns a disabled state built from the configured defaults.

When `AutoDisableWhenExpired` is on and `EndsAt` has passed, the window counts as disabled, and a disabled state with the configured `DefaultMessage` and no dates is returned. The state file is not deleted on expiry: it stays until `DisableAsync` deletes it or the next `EnableAsync` overwrites it.

A state file that cannot be parsed counts as enabled with the configured defaults: visitors see `DefaultMessage` and the configured redirect setting, `EnabledAt` is `null`, and the detail goes to the log. A state file that exists but cannot be read, because another process holds it or storage is unavailable, keeps maintenance enabled: the last enabled state this instance loaded is returned until it expires, and the configured defaults after that. The file is tried again after about a second, not on every read. An `AllowedIpAddresses` entry in the file that is not a single address in the form [`AllowedIpAddresses`](../configuration) accepts, including an IPv6 entry whose scope does not resolve, and a `/` entry in `AllowedPathPrefixes`, are skipped with a logged warning.

```csharp
using AlmightyShogun.AspNet.MaintenanceMode;

public sealed class MaintenanceStatus(IMaintenanceService maintenanceService)
{
    public Task<MaintenanceState> GetStatusAsync()
        => maintenanceService.GetAsync();
}
```

### Type signature

```csharp
public Task<MaintenanceState> GetAsync();
```

## IsEnabledAsync

Whether a maintenance window is recorded as enabled. Reads the same state as `GetAsync`, including the expiry and read-failure handling.

This reports whether maintenance mode is enabled, not whether traffic is currently blocked. A window with a future `StartsAt` is enabled while requests are still served normally.

```csharp
using AlmightyShogun.AspNet.MaintenanceMode;

public sealed class MaintenanceBanner(IMaintenanceService maintenanceService)
{
    public Task<bool> ShouldShowAsync()
        => maintenanceService.IsEnabledAsync();
}
```

### Type signature

```csharp
public Task<bool> IsEnabledAsync();
```

## EnableAsync

Turns maintenance mode on and writes the state file. Values on [`MaintenanceRequest`](../records/maintenance-request) apply to this window; omitted values fall back to [`MaintenanceOptions`](../configuration).

Calling it while a window is already active, or after one has expired, replaces that window rather than merging with it. It throws `ArgumentNullException` when `request` is `null`, and `ArgumentException` before anything is written when `EndsAt` is at or before `StartsAt`, when `AllowedIpAddresses` contains an entry that is not a single address in the form [`AllowedIpAddresses`](../configuration) accepts, including an IPv6 entry whose scope does not resolve to a non-zero scope ID, the message naming the invalid entries, or when `AllowedPathPrefixes` contains `/`. A state file that another process holds open is retried for about 200 milliseconds, after which the `IOException` or `UnauthorizedAccessException` is thrown.

```csharp
using AlmightyShogun.AspNet.MaintenanceMode;

public sealed class DeploymentMaintenance(IMaintenanceService maintenanceService)
{
    public Task StartAsync()
        => maintenanceService.EnableAsync(new MaintenanceRequest
        {
            Message = "Deployment in progress.",
            EndsAt = DateTimeOffset.UtcNow.AddMinutes(15),
            AutoDisableWhenExpired = true,
            RedirectBlockedRequests = false
        });
}
```

### Type signature

```csharp
public Task EnableAsync(MaintenanceRequest request);
```

## DisableAsync

Turns maintenance mode off by deleting the state file. Configuration defaults are untouched, so the next `EnableAsync` starts from them again. A state file that another process holds open is retried for about 200 milliseconds, after which the `IOException` or `UnauthorizedAccessException` is thrown.

```csharp
using AlmightyShogun.AspNet.MaintenanceMode;

public sealed class DeploymentMaintenance(IMaintenanceService maintenanceService)
{
    public Task FinishAsync()
        => maintenanceService.DisableAsync();
}
```

### Type signature

```csharp
public Task DisableAsync();
```
