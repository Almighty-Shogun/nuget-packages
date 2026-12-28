# SkipAutoRegistrationAttribute

Excludes a class from the assembly scanning performed by [`RegisterOnInherit`](../extensions/register-on-inherit), even when a `filter` predicate would accept it, so it can be registered by hand. The attribute is not inherited: a subclass of a skipped class is still registered unless it carries the attribute too. [`TypeDiscovery.FindAssignableTypes`](../utilities/type-discovery#findassignabletypes) ignores it.

## Usage

::: code-group

```csharp [Program.cs]
using AlmightyShogun.Utils;
using Microsoft.Extensions.DependencyInjection;

builder.Services
    .RegisterOnInherit<IImportStep>(ServiceLifetime.Scoped)
    .AddScoped<IImportStep>(_ => new LegacyImportStep("legacy"));
```

```csharp [LegacyImportStep.cs]
using AlmightyShogun.Utils;

[SkipAutoRegistration]
public sealed class LegacyImportStep(string profile) : IImportStep
{
    public Task RunAsync() => Task.CompletedTask;
}
```

:::

## Type signature

```csharp
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class SkipAutoRegistrationAttribute : Attribute;
```
