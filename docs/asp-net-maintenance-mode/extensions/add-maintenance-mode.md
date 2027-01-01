---
params:
    - name: configuration
      description: Application configuration that may contain the `Maintenance` section.
      type: IConfiguration

returns: The same `IServiceCollection` instance with maintenance options and services registered.
---

# AddMaintenanceMode

Binds [`MaintenanceOptions`](../configuration) from the `Maintenance` configuration section and registers the file-backed store behind [`IMaintenanceService`](../services/maintenance-service), plus the shared [`IHttpErrorResponseWriter`](/asp-net-core/services/http-error-response-writer) and `TimeProvider.System` when none is registered yet.

The `Maintenance` section is optional, and it is validated when the host starts, so an invalid `MaintenancePath`, an `AllowedIpAddresses` entry that is not a single address or whose IPv6 scope does not resolve, or a `/` entry in `AllowedPathPrefixes` fails startup.

## Usage

```csharp
using AlmightyShogun.AspNet.MaintenanceMode;

builder.Services.AddMaintenanceMode(builder.Configuration);
```

<FrontmatterDocs/>

## Type signature

```csharp
public IServiceCollection AddMaintenanceMode(IConfiguration configuration);
```
