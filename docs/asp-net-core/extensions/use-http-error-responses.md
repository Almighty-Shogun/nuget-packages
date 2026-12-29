---
returns: The same `IApplicationBuilder` instance with HTTP error responses configured.
---

# UseHttpErrorResponses

Completes the standardized error handling by adding two middleware, in order: the exception handler middleware that runs the registered `IExceptionHandler` chain, such as the handlers of [`AddExceptionHandling`](./add-exception-handling), and a status code pages handler that writes the standardized body for any error response that has a status code but no content. The second is what turns a bare `return NotFound();` into a full error body without the endpoint doing anything, whether MVC produced the response or something below MVC did. It requires [`AddExceptionHandling`](./add-exception-handling), which also registers the response writer that both middleware write through.

## Usage

::: code-group

```csharp [Program.cs]
using AlmightyShogun.AspNet.Core;
using AlmightyShogun.AspNet.Localization;

builder.Services
    .AddMessageLocalization(builder.Configuration)
    .AddExceptionHandling();

WebApplication app = builder.Build();

app.UseHttpErrorResponses();
```

```csharp [OrdersController.cs]
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("orders")]
public sealed class OrdersController : ControllerBase
{
    [HttpGet("{id:int}")]
    public IActionResult Get(int id) => NotFound();
}
```

:::

::: tip
`errorDescription` is resolved from the [`http-error.{status}`](../http-error-messages) message key in the language the caller negotiated. A status with no entry in that language falls back to the key itself, so the client sees `http-error.404`, and a `500` whose description cannot be resolved at all falls back the same way.
:::

## Pipeline order

Call it early, before routing and before endpoints, so it wraps the rest of the pipeline. An exception thrown by middleware registered *before* this call is not handled by it.

```csharp
using AlmightyShogun.AspNet.Core;
using AlmightyShogun.AspNet.Localization;

WebApplication app = builder.Build();

app.UseForwardedHeaders();
app.UseMessageLocalization();
app.UseHttpErrorResponses();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
```

<FrontmatterDocs/>

## Type signature

```csharp
public IApplicationBuilder UseHttpErrorResponses();
```
