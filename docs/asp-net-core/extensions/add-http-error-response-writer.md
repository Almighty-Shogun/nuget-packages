---
returns: The same `IServiceCollection` instance with the response writer registered.
---

# AddHttpErrorResponseWriter

Registers [`IHttpErrorResponseWriter`](../services/http-error-response-writer), which formats the standardized error body for [`UseHttpErrorResponses`](./use-http-error-responses), the exception handlers, and the auth and maintenance packages. [`AddExceptionHandling`](./add-exception-handling) calls it, so call it directly only to use the writer without the exception handlers, and an `IHttpErrorResponseWriter` registered before or after either call replaces the default. [`HttpErrorResult`](../types/http-error-result) carries the same body through MVC's formatters and never reaches the writer.

## Usage

```csharp
using AlmightyShogun.AspNet.Core;

builder.Services.AddHttpErrorResponseWriter();
```

<FrontmatterDocs/>

## Type signature

```csharp
public IServiceCollection AddHttpErrorResponseWriter();
```
