# Installation

Install `AlmightyShogun.AspNet.RequestValidation` in the ASP.NET Core application that validates incoming requests. The package targets `net11.0` and requires the ASP.NET Core shared framework.

```sh
dotnet add package AlmightyShogun.AspNet.RequestValidation
```

## Dependencies

### Framework references

- `Microsoft.AspNetCore.App` &mdash; MVC filters, minimal API endpoint filters, and middleware.

### Project references

- `AlmightyShogun.AspNet.Core` &mdash; provides the shared error response shape and `HttpErrorResult`, which every validation response uses.
- `AlmightyShogun.AspNet.Localization` &mdash; provides the `IMessageResolver` that turns validation message keys into localized text.
- `AlmightyShogun.Utils` &mdash; provides the assembly scanning that finds your `Validator<TRequest>` types.

## Startup Registration

[`AddAspNetValidation`](./extensions/add-asp-net-validation) registers the validation services and the controller filters, and finds your validators. [`UseAspNetValidation`](./extensions/use-asp-net-validation) adds the middleware for unreadable request bodies, and has overloads for minimal API endpoints and route groups.

::: warning
[`AddMessageLocalization`](/asp-net-localization/extensions/add-message-localization) must also be called. The validation filters and middleware take `IMessageResolver` as a dependency, so without it resolving them throws.
:::

```csharp
using AlmightyShogun.AspNet.Localization;
using AlmightyShogun.AspNet.RequestValidation;

builder.Services
    .AddMessageLocalization(builder.Configuration)
    .AddAspNetValidation();

WebApplication app = builder.Build();

app.UseAspNetValidation();
```
