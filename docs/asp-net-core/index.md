# ASP.NET Core

Provides the shared ASP.NET Core layer the other web packages build on: one standardized error response shape, exception mapping, request metadata capture, CORS setup, and forwarded-header configuration for a Cloudflare-proxied application.

Every error body shares one shape, whether [`HttpErrorResponseWriter`](./services/http-error-response-writer) writes it from middleware and exception handlers or an action returns it as an [`HttpErrorResult`](./types/http-error-result), so a client sees the same envelope wherever the failure came from.

Adopting it is a set of independent registrations followed by one middleware call, so an application can take the error response shape for bare status codes without the exception handlers, while the exception handlers always need the response writer. Everything beyond that is a helper reached from `HttpContext` or `HttpResponse`.

## Categories

- [Configuration](./configuration) &mdash; the `AllowedOrigins`, `AllowedHeaders`, and `AllowedMethods` sections the CORS policy is built from.
- [HTTP Error Messages](./http-error-messages) &mdash; the `http-error.json` files every status description is resolved from.
- [Extensions](./extensions/add-cloudflare-headers) &mdash; registration, middleware, and request helpers.
- [Services](./services/http-error-response-writer) &mdash; error response writing.
- [Utilities](./utilities/cloudflare-defaults) &mdash; the Cloudflare edge ranges and the client address header.
- [Types](./types/http-error-result) &mdash; the MVC result that returns the standardized error body, and the `IExceptionMapper` contract your own exception handler is built on.
- [Records](./records/client-context) &mdash; the request client information, the exception mapping, the error response body, and the parsed User-Agent.

## Quick Example

::: code-group

```csharp [Program.cs]
using AlmightyShogun.AspNet.Core;
using AlmightyShogun.AspNet.Localization;

builder.Services.AddControllers();

builder.Services
    .AddMessageLocalization(builder.Configuration)
    .AddCloudflareHeaders()
    .AddCorsPolicy("frontend", builder.Configuration)
    .AddExceptionHandling();

WebApplication app = builder.Build();

app.UseForwardedHeaders();
app.UseHttpErrorResponses();
app.UseCors("frontend");
app.MapControllers();

app.Run();
```

```csharp [OrdersController.cs]
using Microsoft.AspNetCore.Mvc;
using AlmightyShogun.AspNet.Core;

[ApiController]
[Route("orders")]
public sealed class OrdersController(OrderStore orderStore) : ControllerBase
{
    [HttpGet("{id:int}")]
    public IActionResult Get(int id) => orderStore.Find(id) is { } order ? Ok(order) : NotFound();

    [HttpDelete("{id:int}")]
    public IActionResult Cancel(int id)
    {
        ClientContext clientContext = HttpContext.GetClientContext();

        orderStore.Cancel(id, clientContext.IpAddress);

        return NoContent();
    }
}
```

```json [appsettings.json]
{
    "AllowedOrigins": ["https://app.example.com"]
}
```

```json [messages/en/http-error.json]
{
    "404": "The requested resource was not found.",
    "500": "An unexpected error occurred."
}
```

:::
