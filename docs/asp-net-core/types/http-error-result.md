# HttpErrorResult

An MVC action result that returns a standardized [`HttpErrorResponse`](../records/http-error-response) through MVC's formatters, with the status code read from the response's `Code` when the result executes. Use it in a controller or filter that returns the standard error body as an action result. In middleware or a minimal API endpoint, use [`IHttpErrorResponseWriter`](../services/http-error-response-writer) instead, which writes directly to the response.

::: tip
This result is serialized by MVC's formatters, so its property casing comes from `AddJsonOptions`, while [`IHttpErrorResponseWriter`](../services/http-error-response-writer) uses `ConfigureHttpJsonOptions`. Move both together, or the same error reaches clients spelled two ways.
:::

## HttpErrorResult

Creates the result from the response to return. Throws `ArgumentNullException` when `response` is `null`.

```csharp
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using AlmightyShogun.AspNet.Core;
using AlmightyShogun.AspNet.Localization;

[ApiController]
[Route("orders")]
public sealed class OrdersController(IMessageResolver messageResolver) : ControllerBase
{
    [HttpGet("{id:int}")]
    public IActionResult Get(int id) => new HttpErrorResult(new HttpErrorResponse
    {
        Code = StatusCodes.Status404NotFound,
        Error = "order_not_found",
        ErrorDescription = messageResolver.Resolve("orders.not-found", [id])
    });
}
```

### Type signature

```csharp
public HttpErrorResult(HttpErrorResponse response);
```

## ExecuteResultAsync

Writes the response as the body, with `Code` as the status code, by executing an `ObjectResult` against the action context. MVC calls it when the action returns; call it directly only from another result that wraps this one.

```csharp
using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using AlmightyShogun.AspNet.Core;

public sealed class RetryLaterResult(HttpErrorResult errorResult, TimeSpan retryAfter) : IActionResult
{
    public Task ExecuteResultAsync(ActionContext context)
    {
        context.HttpContext.Response.Headers.RetryAfter = ((int)retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);

        return errorResult.ExecuteResultAsync(context);
    }
}
```

### Type signature

```csharp
public Task ExecuteResultAsync(ActionContext context);
```
