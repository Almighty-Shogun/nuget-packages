# AlmightyShogun.AspNet.Core

Writes one JSON error body for exceptions and error status codes, and adds request helpers for client context,
User-Agent parsing, Cloudflare forwarded headers, CORS and cookies.

## Rules

- **Every HTTP error reaches the client in the same format.** That is the point of the package: exceptions, bare
  error status codes and the errors of the packages built on this one all write an `HttpErrorResponse`, normally
  through `IHttpErrorResponseWriter`. A package that adds information writes a record derived from it, as
  RequestValidation's `ValidationErrorResponse` adds `errors`, so the base fields stay the same. Never write an error
  body of another shape.
- **The error body is a wire contract.** `HttpErrorResponse` serializes as `code`, `error` and `errorDescription`, and
  `error` is the snake-case reason phrase from `HttpErrorCodes` (`http_error_{code}` when none is known). API clients
  and the packages that reference this one depend on both.
- **Descriptions use the message key `http-error.{statusCode}`, and fall back to the key.** Consumers' message files
  use the key. When resolving fails, for example without `AddMessageLocalization`, the description is the key itself;
  the docs promise that, so keep the `catch`.
- **The exception handlers resolve `IMessageResolver` and `IHttpErrorResponseWriter` per exception, never in their
  constructor.** `AddExceptionHandler` registers them as singletons and a consumer may register either one as scoped.
  The resolver comes from a scope the handler creates, inside the `try`, so a failure there still writes the key; the
  writer comes from `HttpContext.RequestServices`.
- **`AddExceptionHandling` registers the default writer with `TryAdd`.** The writer is then always registered, and a
  consumer's writer, registered before or after, still wins.
- **`UnhandledExceptionHandler` claims every exception, so it stays the last handler.** Handlers run in registration
  order; one added after it never runs.
- **Do not handle aborted requests.** ASP.NET Core answers them with 499 itself before any `IExceptionHandler` runs.

## How it works

- `UseHttpErrorResponses` adds `UseExceptionHandler` with a no-op `ExceptionHandler`, only because the middleware needs
  a handler; the registered `IExceptionHandler`s write the body. `UseStatusCodePages` then writes the same body for an
  error status code without a body, such as an unmatched route's 404.
- `CloudflareDefaults.Networks` is a static copy of the ranges published at `https://www.cloudflare.com/ips/`. Update
  it by hand when Cloudflare changes them.
