# Installation

Install `AlmightyShogun.AspNet.Localization` in the ASP.NET Core application that serves localized text. The package targets `net11.0` and references the ASP.NET Core shared framework. `AlmightyShogun.AspNet.Core` depends on it, so an application already using standardized error responses has it transitively.

```sh
dotnet add package AlmightyShogun.AspNet.Localization
```

## Dependencies

### Framework references

- `Microsoft.AspNetCore.App` &mdash; the ASP.NET Core shared framework.

### Project references

- `AlmightyShogun.Utils` &mdash; supplies the configuration binding helper the `Localization` section is bound through, so a malformed value fails at startup.

## Startup Registration

[`AddMessageLocalization`](./extensions/add-message-localization) registers the language provider, the message provider, and the resolver together, along with the HTTP context accessor the provider reads the request through. [`UseMessageLocalization`](./extensions/use-message-localization) is optional and only adds the middleware that reports the negotiated language on the response.

::: warning
The package ships no message files. Add them under `messages/{language}/` as described on the [localization](./localization) page.
:::

```csharp
using AlmightyShogun.AspNet.Localization;

builder.Services.AddMessageLocalization(builder.Configuration);

WebApplication app = builder.Build();

app.UseMessageLocalization();
```
