---
returns: The same `IApplicationBuilder` instance with the maintenance middleware added to the pipeline.
---

# UseMaintenanceMode

Adds the maintenance mode middleware to the request pipeline.

Its position decides what maintenance mode can take offline. Place it after middleware that must run even while the application is offline, after `UsePathBase` where the application is mounted under a base, and before endpoint routing so application routes are covered.

## Usage

```csharp
using AlmightyShogun.AspNet.MaintenanceMode;

WebApplication app = builder.Build();

app.UseForwardedHeaders();
app.UsePathBase("/app");
app.UseMaintenanceMode();

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
```

## Request handling

A window is active when maintenance mode is enabled and `StartsAt` has passed or was not set. While no window is active every request is served normally. The file is read and its content compared once per second, so any change to it, by another instance or by hand, takes effect within about a second, also one that keeps the file's length and timestamp. A state file that cannot be parsed counts as an active window with the configured `DefaultMessage` and `RedirectBlockedRequests`. While the file cannot be read, the last known enabled window applies until it expires and the configured defaults apply after that, so maintenance stays on; the file is tried again after about a second, not on every request.

While a window is active, each request is handled in this order:

1. A request for `MaintenancePath`, with or without a trailing `/`, returns [`MaintenanceResponse`](../records/maintenance-response) with `503`. Outside an active window that path returns `404`.
2. A request matching `AllowedPaths` exactly, with or without a trailing `/`, or `AllowedPathPrefixes` on a segment boundary, or coming from an address in `AllowedIpAddresses`, is passed through to the application. Addresses are compared as single IP addresses: an IPv4-mapped IPv6 address matches its IPv4 form, an IPv6 entry without a scope matches the address in every scope, so `fe80::1` matches `fe80::1%3`, and an entry with a scope matches only that scope.
3. Every other request is blocked.

Blocked requests and the `MaintenancePath` response receive `Retry-After` with the seconds remaining until `EndsAt`. The header is omitted when the window has no `EndsAt` or that time has passed. Every maintenance response, whether redirect, `503`, or details, carries `Cache-Control: no-store`. A response that has already started is left unchanged.

A blocked request that accepts `text/html` is redirected to `MaintenancePath` when `RedirectBlockedRequests` is on. Under a path base, whether it comes from `UsePathBase` or from forwarded headers, the redirect carries that base, so `/app/orders` is sent to `/app/maintenance`, provided the middleware runs after whichever of the two establishes it. Any other blocked request, including every API client, receives `503` with the shared error body, carrying the window's message unlocalized as `errorDescription`:

```json
{
    "code": 503,
    "error": "service_unavailable",
    "errorDescription": "Upgrading the database. Back shortly."
}
```

::: warning
`AllowedIpAddresses` is matched against the connection address, never against a request header. Behind a proxy or CDN, configure forwarded headers so the connection address is the real client; otherwise the allow list sees the proxy.
:::

<FrontmatterDocs/>

## Type signature

```csharp
public IApplicationBuilder UseMaintenanceMode();
```
