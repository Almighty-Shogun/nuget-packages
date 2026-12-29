---
params:
    - name: configuration
      description: Application configuration. The optional `Localization` section is bound to [`LocalizationOptions`](../configuration) and validated at startup.
      type: IConfiguration

returns: The same `IServiceCollection` instance with message localization registered.
---

# AddMessageLocalization

Registers message resolution: the [language provider](../services/language-provider) that negotiates a language from the request, the message provider that reads the `messages/` directories, and the [resolver](../services/message-resolver) that turns a message key into localized text. An `ILanguageProvider` or `IMessageResolver` registered before this call is kept, so registering a custom implementation first replaces the default. The ASP.NET Core, Auth, Auth Credentials, and Request Validation packages resolve their messages through it but never register it, so an application using any of them calls this once itself.

## Usage

```csharp
using AlmightyShogun.AspNet.Localization;

builder.Services.AddMessageLocalization(builder.Configuration);

WebApplication app = builder.Build();

app.UseMessageLocalization();
```

<FrontmatterDocs/>

## Type signature

```csharp
public IServiceCollection AddMessageLocalization(IConfiguration configuration);
```
