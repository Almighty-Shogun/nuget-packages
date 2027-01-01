---
fields:
    - name: Message
      description: Message shown for this window. Falls back to `DefaultMessage` from configuration.
      type: string?
      default: 'null'

    - name: EndsAt
      description: When the window should end. Required for the middleware to send a `Retry-After` header, and for `AutoDisableWhenExpired` to have anything to act on. Must be after `StartsAt` when both are set.
      type: DateTimeOffset?
      default: 'null'

    - name: StartsAt
      description: When the window should begin. Until it passes, maintenance mode is enabled but traffic is served normally. Omit to start immediately.
      type: DateTimeOffset?
      default: 'null'

    - name: AutoDisableWhenExpired
      description: Whether the window counts as disabled once `EndsAt` has passed. The state file stays until `DisableAsync` or the next `EnableAsync`. Falls back to configuration.
      type: bool?
      default: 'null'

    - name: RedirectBlockedRequests
      description: Whether blocked requests that accept `text/html` are redirected to the maintenance path. Falls back to configuration.
      type: bool?
      default: 'null'

    - name: AllowedPaths
      description: Exact paths that stay reachable for this window, normalized and matched like the configured `AllowedPaths`. Replaces the configured list rather than adding to it.
      type: 'IReadOnlyList<string>?'
      default: 'null'

    - name: AllowedIpAddresses
      description: Single client IP addresses, without CIDR ranges, that stay able to reach the application. An IPv4 entry is written in the dotted form with four parts, such as `10.0.0.1`, and never as `10.1`, `010.0.0.1`, or `0x0A.0.0.1`; an IPv6 entry without a scope matches the address in every scope, so `fe80::1` matches `fe80::1%3`, and an entry with a scope matches only that scope. A `%` whose scope does not resolve to a non-zero scope ID, such as `::1%`, `fe80::1%0`, or an unknown interface name, makes the entry invalid. An invalid entry makes `EnableAsync` throw `ArgumentException` before anything is persisted. Replaces the configured list rather than adding to it.
      type: 'IReadOnlyList<string>?'
      default: 'null'

    - name: AllowedPathPrefixes
      description: Path prefixes that stay reachable for this window, normalized like the configured `AllowedPathPrefixes`. A `/` entry, which would allow every request, makes `EnableAsync` throw `ArgumentException`. Replaces the configured list rather than adding to it.
      type: 'IReadOnlyList<string>?'
      default: 'null'
---

# MaintenanceRequest

Describes a maintenance window, passed to [`IMaintenanceService.EnableAsync`](../services/maintenance-service#enableasync).

Every field is nullable, and every omitted field other than `StartsAt` and `EndsAt` falls back to [`MaintenanceOptions`](../configuration), so a caller sends only what differs from the configured defaults. A supplied list replaces the configured one for the duration of the window; it is not merged with it.

<FrontmatterDocs/>

## Type signature

```csharp
public sealed record MaintenanceRequest
{
    public string? Message { get; init; }
    public DateTimeOffset? EndsAt { get; init; }
    public DateTimeOffset? StartsAt { get; init; }
    public bool? AutoDisableWhenExpired { get; init; }
    public bool? RedirectBlockedRequests { get; init; }
    public IReadOnlyList<string>? AllowedPaths { get; init; }
    public IReadOnlyList<string>? AllowedIpAddresses { get; init; }
    public IReadOnlyList<string>? AllowedPathPrefixes { get; init; }
}
```
