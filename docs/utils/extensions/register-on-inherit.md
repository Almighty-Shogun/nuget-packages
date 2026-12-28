---
params:
    - name: assemblies
      description: The assemblies to scan, in the order they should be searched. An empty array registers nothing. Only on the second overload; the first scans the calling assembly, and no overload takes a single `Assembly`.
      type: 'Assembly[]'
    - name: serviceLifetime
      description: Lifetime used for each discovered service registration.
      type: ServiceLifetime
      default: ServiceLifetime.Singleton
    - name: registerAsBaseType
      description: Registers each discovered implementation under service type `T` when `true`, which is what a consumer resolving `IEnumerable<T>` needs, and under its own concrete type when `false`.
      type: bool
      default: 'true'
    - name: filter
      description: Predicate applied to each discovered type. Only types it accepts are registered.
      type: 'Func<Type, bool>?'
      default: 'null'

returns: The same `IServiceCollection` instance with matching discovered types registered.
---

# RegisterOnInherit

Scans assemblies for concrete types assignable to `T` and registers each one, for command handlers, recurring jobs, validation rules, and anything else better discovered than listed by hand. Interfaces, abstract classes and open generic types such as `Handler<T>` are never registered, and neither is a type carrying [`SkipAutoRegistrationAttribute`](../attributes/skip-auto-registration-attribute). A type is skipped when a matching registration already exists, so scanning the same assembly twice registers each type once.

## Usage

::: code-group

```csharp [CallingAssembly.cs]
using AlmightyShogun.Utils;
using Microsoft.Extensions.DependencyInjection;

builder.Services.RegisterOnInherit<ICommandHandler>(ServiceLifetime.Transient);
```

```csharp [Filtered.cs]
using AlmightyShogun.Utils;
using Microsoft.Extensions.DependencyInjection;

builder.Services.RegisterOnInherit<ICommandHandler>(ServiceLifetime.Transient, filter: type => type.Name.EndsWith("CommandHandler"));
```

```csharp [OtherAssembly.cs]
using AlmightyShogun.Utils;
using Microsoft.Extensions.DependencyInjection;

builder.Services.RegisterOnInherit<ICommandHandler>([typeof(ImportCommandHandler).Assembly], ServiceLifetime.Transient);
```

:::

## Duplicate registrations

With `registerAsBaseType` set to `true`, each type is added under `T` through `TryAddEnumerable`, which skips it when `T` already has a registration with that implementation type. With `registerAsBaseType` set to `false`, each type is added under its own type through `TryAdd`, which skips it when that type already has a registration, so an earlier registration wins.

When `T` is itself a concrete class in a scanned assembly, it is added under `T` once, unless a non-keyed registration of `T` with implementation `T` already exists: by type, by an instance of `T`, or by a factory whose declared return type is `T`. A factory declared as returning `object` is not recognized and neither is a keyed registration, so `T` is then added beside it.

<FrontmatterDocs/>

## Type signature

```csharp
public IServiceCollection RegisterOnInherit<T>(
    ServiceLifetime serviceLifetime = ServiceLifetime.Singleton,
    bool registerAsBaseType = true,
    Func<Type, bool>? filter = null
) where T : class;

public IServiceCollection RegisterOnInherit<T>(
    Assembly[] assemblies,
    ServiceLifetime serviceLifetime = ServiceLifetime.Singleton,
    bool registerAsBaseType = true,
    Func<Type, bool>? filter = null
) where T : class;
```
