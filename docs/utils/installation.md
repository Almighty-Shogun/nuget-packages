# Installation

Install `AlmightyShogun.Utils` in applications or packages that need the shared helper APIs directly. The package targets `net11.0` and depends on the Microsoft configuration, options, and dependency-injection abstractions.

```sh
dotnet add package AlmightyShogun.Utils
```

## Dependencies

### Package references

- `Microsoft.Extensions.Configuration.Binder` `11.0.1` &mdash; binds configuration sections to strongly typed options.
- `Microsoft.Extensions.Options.ConfigurationExtensions` `11.0.1` &mdash; connects options to configuration binding.
- `Microsoft.Extensions.Options.DataAnnotations` `11.0.1` &mdash; enables data-annotation validation for configured options.

## Usage

The package registers nothing at startup. Its `IServiceCollection` extensions are called from startup code once the namespace is imported, its [`TryDeserialize`](./extensions/try-deserialize) and [`DeserializeAsync`](./extensions/deserialize-async) extensions hang off `string` and `Stream` instead, and the [`ConsoleUtils`](./utilities/console-utils) and [`TypeDiscovery`](./utilities/type-discovery) helpers are static and called wherever they are needed:

```csharp
using AlmightyShogun.Utils;
using Microsoft.Extensions.DependencyInjection;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddConfiguration<ImportOptions>(builder.Configuration.GetSection("Import"))
    .RegisterOnInherit<IImportStep>(ServiceLifetime.Transient)
    .AddService<NotificationsRegistry>();
```
