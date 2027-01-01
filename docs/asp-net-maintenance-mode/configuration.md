---
fields:
    - name: MaintenanceOptions
      description: The optional `Maintenance` section, bound by [`AddMaintenanceMode`](./extensions/add-maintenance-mode) and validated when the host starts. Its values are the defaults for every maintenance window, and any field a [`MaintenanceRequest`](./records/maintenance-request) sets wins for that window.
      fields:
          - name: DefaultMessage
            description: Fallback message used when a maintenance request does not provide its own message, and the message visitors see while the state file cannot be parsed.
            type: string?
            default: 'null'

          - name: AutoDisableWhenExpired
            description: Whether a window counts as disabled once its `EndsAt` has passed. The state file stays on disk until [`DisableAsync`](./services/maintenance-service#disableasync) deletes it or the next [`EnableAsync`](./services/maintenance-service#enableasync) overwrites it.
            type: bool
            default: 'false'

          - name: RedirectBlockedRequests
            description: Allows blocked requests that accept `text/html` to be redirected to `MaintenancePath`. Requests that do not accept HTML always receive the error body instead.
            type: bool
            default: 'true'

          - name: MaintenancePath
            description: Request path that returns maintenance details while a window is active, matched case-insensitively and with or without a trailing slash. Matched and emitted relative to the path base, so an application mounted under one keeps this value as written. A value carrying whitespace, a query string, or a fragment fails startup.
            type: string
            default: /maintenance

          - name: AllowedPaths
            description: Exact request paths that remain available while a window is active, matched case-insensitively and with or without a trailing slash, so `/health` also matches `/health/`. Each entry gets a leading slash and loses a trailing one, blank entries are dropped, and duplicates are removed case-insensitively.
            type: 'IReadOnlyList<string>'
            default: '[]'

          - name: AllowedIpAddresses
            description: Single client IP addresses, without CIDR ranges, that remain able to reach the application while a window is active, compared with the connection address and never a request header. An IPv4 entry is written in the dotted form with four parts, such as `10.0.0.1`, and never as `10.1`, `010.0.0.1`, or `0x0A.0.0.1`. An IPv6 entry without a scope matches the address in every scope, so `fe80::1` matches `fe80::1%3`, while an entry with a scope matches only that scope; a `%` whose scope does not resolve to a non-zero scope ID, such as `::1%`, `fe80::1%0`, or an unknown interface name, makes the entry invalid. An IPv4-mapped IPv6 address matches its IPv4 form. An entry that breaks these rules fails startup with a validation error naming it.
            type: 'IReadOnlyList<string>'
            default: '[]'

          - name: AllowedPathPrefixes
            description: Request path prefixes that remain available while a window is active, matched case-insensitively on segment boundaries, so `/api` does not match `/apixyz`. Entries are normalized the same way as `AllowedPaths`. A `/` entry, which would allow every request, fails startup.
            type: 'IReadOnlyList<string>'
            default: '[]'
---

# Configuration

The `Maintenance` section holds the defaults every maintenance window starts from. It is optional, and each value below has a default of its own, so an application can register the services without adding the section.

```json
{
    "Maintenance": {
        "DefaultMessage": "The application is temporarily unavailable.",
        "AutoDisableWhenExpired": false,
        "RedirectBlockedRequests": true,
        "MaintenancePath": "/maintenance",
        "AllowedPaths": [
            "/health"
        ],
        "AllowedIpAddresses": [
            "203.0.113.10"
        ],
        "AllowedPathPrefixes": [
            "/admin"
        ]
    }
}
```

::: warning
An allow list supplied on a [`MaintenanceRequest`](./records/maintenance-request) replaces the configured one for that window rather than adding to it. Repeat every configured entry the window still needs, including the route that disables maintenance mode, or only deleting the state file by hand closes the window.
:::

<FrontmatterDocs/>
