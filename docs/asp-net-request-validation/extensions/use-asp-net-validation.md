---
returns: The same builder instance, with validation applied.
---

# UseAspNetValidation

Adds validation to the request pipeline, with the receiver deciding what is added: the application builder gets the middleware for a request the framework could not read or bind, and a route handler or route group gets the endpoint filter that validates a minimal API endpoint's bound arguments. MVC controllers need neither endpoint overload, because [`AddAspNetValidation`](./add-asp-net-validation) registers the controller filters globally.

## IApplicationBuilder

Adds the middleware that turns a request the framework could not read or bind into the standard error shape, matching what the controller filters answer. A JSON body that fails at a property, because its value does not convert to the property's type or the JSON breaks off inside it, is answered with `422` and a `validation.invalid` field error under that property's JSON path as the request wrote it, such as `count` or `items[0].name`, where a controller with MVC's `JsonOptions.AllowInputFormatterExceptionMessages` set to `false` reports `validation.json` instead; any other unreadable body, such as one that is not JSON, a missing body on an endpoint that requires one, or a missing or empty body on any form endpoint, is answered with `422`, the `validation.invalid-body` message key, and an empty `errors` object; a body of an unsupported content type, or one whose declared `Content-Length` is over the size limit, keeps its `415` or `413` and resolves `http-error.{status}`; any other minimal API binding failure, such as a query, route, header, or form field value that cannot be parsed, keeps its `400` and resolves `http-error.400`, as does a literal `null` JSON body on a minimal API endpoint. A `413` or `415` the application returns itself is left as it is. Call it once, early, before routing.

```csharp
using AlmightyShogun.AspNet.RequestValidation;

WebApplication app = builder.Build();

app.UseAspNetValidation();
```

::: warning
A body over the size limit is recognized only from its declared `Content-Length`; the request body is never read to find out. Without that header, a JSON body sent to a controller over HTTP/1.1 still answers `413` with `http-error.413`, but every other oversized body gets the framework's response: a `413` without this package's response body on a minimal API endpoint, a `500` for JSON over HTTP/2, and `422` with `validation.invalid-body` for a form sent to a controller. A multipart form body that ends before its closing boundary also gets the framework's response on a minimal API endpoint, a `400` without this package's response body, while a controller answers it with `422` and `validation.invalid-body`.
:::

### Type signature

```csharp
public IApplicationBuilder UseAspNetValidation();
```

## RouteHandlerBuilder

Adds an endpoint filter that validates the bound arguments of a single minimal API endpoint before its handler runs.

```csharp
using AlmightyShogun.AspNet.RequestValidation;

app.MapPost("/signup", (SignupRequest request) => Results.Ok())
    .UseAspNetValidation();
```

### Type signature

```csharp
public RouteHandlerBuilder UseAspNetValidation();
```

## RouteGroupBuilder

Adds the same endpoint filter to every endpoint in a group, which is usually what you want rather than repeating the call per endpoint.

```csharp
using AlmightyShogun.AspNet.RequestValidation;

RouteGroupBuilder accounts = app.MapGroup("/accounts")
    .UseAspNetValidation();

accounts.MapPost("/signup", (SignupRequest request) => Results.Ok());
accounts.MapPost("/reset", (ResetRequest request) => Results.Ok());
```

### Type signature

```csharp
public RouteGroupBuilder UseAspNetValidation();
```

<FrontmatterDocs/>
