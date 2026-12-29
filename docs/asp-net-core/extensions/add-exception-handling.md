---
params:
    - name: suppressMapClientErrors
      description: Whether MVC's client-error mapping is turned off. Left on, an `[ApiController]` rewrites a bodiless error result into `ProblemDetails`, which [`UseHttpErrorResponses`](./use-http-error-responses) then leaves alone.
      type: bool
      default: 'true'

returns: The same `IServiceCollection` instance with the exception handlers registered.
---

# AddExceptionHandling

Registers the two exception handlers this package owns, in the order they run: the framework handler answers a `BadHttpRequestException` with its own status code, then the fallback logs every other exception at `Error` and answers it with `500`. Because the fallback answers every exception, your own handler has to be registered before this call or the failures you throw deliberately all become a `500` too. It also calls [`AddHttpErrorResponseWriter`](./add-http-error-response-writer), and the handlers resolve the writer per request, so an `IHttpErrorResponseWriter` registered before or after this call replaces the default.

## Usage

```csharp
using AlmightyShogun.AspNet.Core;
using AlmightyShogun.AspNet.Localization;

builder.Services
    .AddMessageLocalization(builder.Configuration)
    .AddExceptionHandling();

WebApplication app = builder.Build();

app.UseHttpErrorResponses();
```

::: warning
Registering the handlers is not enough on its own. [`UseHttpErrorResponses`](./use-http-error-responses) adds the middleware that runs the chain, without which every exception escapes unhandled. This call does not register [`AddMessageLocalization`](/asp-net-localization/extensions/add-message-localization) either, and without it every description is written as its message key, such as `http-error.500`, rather than failing.
:::

## Client error mapping

This call sets `SuppressMapClientErrors` on `ApiBehaviorOptions`. A controller marked `[ApiController]` otherwise rewrites a bodiless error result, such as a bare `NotFound()`, into a `ProblemDetails` body of its own, and [`UseHttpErrorResponses`](./use-http-error-responses) leaves that alone because it only fills in a response that has no body.

Pass `false` to keep `ProblemDetails` for the bodiless client-error results of `[ApiController]` controllers. Exceptions, including those thrown in a controller, still get the standardized body from the handlers.

```csharp
using AlmightyShogun.AspNet.Core;

builder.Services.AddExceptionHandling(false);
```

<FrontmatterDocs/>

## Type signature

```csharp
public IServiceCollection AddExceptionHandling(bool suppressMapClientErrors = true);
```
