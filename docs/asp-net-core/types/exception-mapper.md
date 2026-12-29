# IExceptionMapper

Turns one exception into the status code, error code, and message it should produce, as an [`ErrorMapping`](../records/error-mapping), so a domain exception stays plain and never names an HTTP status or a message file key. Nothing in the package resolves a mapper: the `IExceptionHandler` that calls it is the application's own, as each package in this repository writes one for its own exceptions.

## Map

Called by the application's handler with the exception that was thrown. Return an [`ErrorMapping`](../records/error-mapping) to answer, or `null` to decline, which is what lets the handler return `false` and pass the exception to the ones behind it.

A mapper registered as a singleton, as below, is shared by concurrent failing requests, so it has to be thread-safe. Keep it a pattern match, without configuration reads or database access.

::: warning
Register your handler before [`AddExceptionHandling`](../extensions/add-exception-handling). Handlers run in registration order and the fallback there answers every exception, so a handler registered after it never runs.
:::

::: code-group

```csharp [Program.cs]
using AlmightyShogun.AspNet.Core;
using AlmightyShogun.AspNet.Localization;

builder.Services
    .AddMessageLocalization(builder.Configuration)
    .AddSingleton<AppExceptionMapper>()
    .AddExceptionHandler<AppExceptionHandler>()
    .AddExceptionHandling();
```

```csharp [AccountLockedException.cs]
public sealed class AccountLockedException(DateTimeOffset lockoutEnd) : Exception
{
    public DateTimeOffset LockoutEnd { get; } = lockoutEnd;
}
```

```csharp [AppExceptionMapper.cs]
using Microsoft.AspNetCore.Http;
using AlmightyShogun.AspNet.Core;

public sealed class AppExceptionMapper : IExceptionMapper
{
    public ErrorMapping? Map(Exception exception) => exception switch
    {
        AccountLockedException lockedOut => new ErrorMapping
        {
            StatusCode = StatusCodes.Status423Locked,
            Code = "account_locked_out",
            MessageKey = "auth.locked-out",
            MessageParameters = [lockedOut.LockoutEnd]
        },

        _ => null
    };
}
```

```csharp [AppExceptionHandler.cs]
using Microsoft.AspNetCore.Http;
using AlmightyShogun.AspNet.Core;
using Microsoft.AspNetCore.Diagnostics;
using AlmightyShogun.AspNet.Localization;

public sealed class AppExceptionHandler(
    AppExceptionMapper exceptionMapper,
    IMessageResolver messageResolver,
    IHttpErrorResponseWriter responseWriter
) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (httpContext.Response.HasStarted || exceptionMapper.Map(exception) is not { } mapping)
            return false;

        string description = messageResolver.Resolve(mapping.MessageKey, mapping.MessageParameters);

        await responseWriter.WriteAsync(httpContext, mapping.StatusCode, mapping.Code, description, cancellationToken);

        return true;
    }
}
```

:::

### Type signature

```csharp
public ErrorMapping? Map(Exception exception);
```
