# Installation

Install `AlmightyShogun.AspNet.MaintenanceMode` in the ASP.NET Core application that needs to block traffic during maintenance windows. The package targets `net11.0` and requires the ASP.NET Core shared framework.

```sh
dotnet add package AlmightyShogun.AspNet.MaintenanceMode
```

## Dependencies

### Framework references

- `Microsoft.AspNetCore.App` &mdash; middleware, HTTP, and hosting APIs.

### Project references

- `AlmightyShogun.AspNet.Core` &mdash; supplies the shared [`IHttpErrorResponseWriter`](/asp-net-core/services/http-error-response-writer), so a blocked request returns the same error body as every other error in the stack.
- `AlmightyShogun.Utils` &mdash; binds and validates the `Maintenance` section at startup.

## Startup Registration

[`AddMaintenanceMode`](./extensions/add-maintenance-mode) binds the optional `Maintenance` section and registers [`IMaintenanceService`](./services/maintenance-service), which application code uses to turn maintenance on and off. [`UseMaintenanceMode`](./extensions/use-maintenance-mode) adds the middleware that blocks traffic while a window is active.

```csharp
using AlmightyShogun.AspNet.MaintenanceMode;

builder.Services.AddMaintenanceMode(builder.Configuration);

WebApplication app = builder.Build();

app.UseMaintenanceMode();
```

## Publishing

The state file `maintenance.json` is written to the application content root, which is the project folder when the application runs locally. The Web SDK publishes every `.json` file in the project folder by default, so a `maintenance.json` left behind by local testing is published with the application and the deployment starts in maintenance. Disable maintenance mode, or delete the file, before publishing.
