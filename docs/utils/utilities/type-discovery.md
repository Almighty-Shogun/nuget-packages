# TypeDiscovery

Finds concrete implementations across assemblies by reflection, which [`RegisterOnInherit`](../extensions/register-on-inherit) is built on. It applies no dependency-injection rules, so it also returns a type carrying [`SkipAutoRegistration`](../attributes/skip-auto-registration-attribute).

## FindAssignableTypes

Returns the concrete types assignable to `T`, including `T` itself when it is a concrete class. Interfaces, abstract classes and open generic types such as `Handler<T>` are filtered out, while a closed subclass such as `IntHandler : Handler<int>` is returned.

No argument scans the calling assembly, a single assembly scans that one, and an array scans each in the order given. The sequence is lazy, so the reflection work happens as it is enumerated rather than when the method returns.

```csharp
using System.Reflection;
using AlmightyShogun.Utils;

IEnumerable<Type> local = TypeDiscovery.FindAssignableTypes<IImportStep>();

IEnumerable<Type> contracts = TypeDiscovery.FindAssignableTypes<IImportStep>(typeof(IImportStep).Assembly);

IEnumerable<Type> all = TypeDiscovery.FindAssignableTypes<IImportStep>([Assembly.GetExecutingAssembly(), typeof(IImportStep).Assembly]);
```

::: warning
An assembly whose types cannot all be loaded throws `ReflectionTypeLoadException` when enumeration reaches it, instead of returning the types that did load.
:::

### Type signature

```csharp
public static IEnumerable<Type> FindAssignableTypes<T>();

public static IEnumerable<Type> FindAssignableTypes<T>(Assembly assembly);

public static IEnumerable<Type> FindAssignableTypes<T>(Assembly[] assemblies);
```
