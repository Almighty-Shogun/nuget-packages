---
params:
    - name: assemblies
      description: Assemblies to scan for [`Validator<TRequest>`](../fluent-validation) subclasses, in search order. An empty array finds no validators; the overload taking no assembly falls back to the calling assembly.
      type: 'Assembly[]'

returns: The same `IServiceCollection` instance with validation services configured.
---

# AddAspNetValidation

Registers the validation services and controller filters, and scans the assemblies for validators. Only two validators for one request type, or a validator without a public parameterless constructor, throw an `InvalidOperationException` here. Rules are built on the first validation of each request type and then cached, so any other rule error, such as an empty value list, a blank date format, a field name matching no property, or a custom rule of the wrong type, throws on the first request for that type.

## Usage

::: warning
[`AddMessageLocalization`](/asp-net-localization/extensions/add-message-localization) must also be called. The validation filters take `IMessageResolver` as a dependency, so without it resolving them throws.
:::

```csharp
using AlmightyShogun.AspNet.Localization;
using AlmightyShogun.AspNet.RequestValidation;

builder.Services
    .AddMessageLocalization(builder.Configuration)
    .AddAspNetValidation();
```

## MVC and minimal API integration

The body and request validation filters are added to `MvcOptions` rather than registering MVC, so they apply whenever the application registers controllers, in either call order, and a minimal API application does not acquire the controller stack. `SuppressImplicitRequiredAttributeForNonNullableReferenceTypes` is turned on, so a non-nullable property is required only when it carries [`[Required]`](../validation-rules/presence#required).

MVC's default `ApiBehaviorOptions.InvalidModelStateResponseFactory` is replaced, also in either call order, so model-binding failures return the same shape as rule failures; a factory the application configures itself, such as through `ConfigureApiBehaviorOptions`, is kept. `RouteHandlerOptions.ThrowOnBadRequest` is enabled so a minimal API body that cannot be read reaches the [`UseAspNetValidation`](./use-asp-net-validation) middleware instead of returning a bare `400`.

<FrontmatterDocs/>

## Type signature

```csharp
public IServiceCollection AddAspNetValidation();

public IServiceCollection AddAspNetValidation(Assembly[] assemblies);
```
