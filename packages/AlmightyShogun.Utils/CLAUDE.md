# AlmightyShogun.Utils

Shared helpers for the other packages and for applications: assembly-scanning service registration, validated
configuration binding, JSON deserialization and console helpers.

## Rules

- **Keep the calling-assembly overloads thin.** `RegisterOnInherit<T>(ServiceLifetime, …)` and
  `TypeDiscovery.FindAssignableTypes<T>()` call `Assembly.GetCallingAssembly()` themselves and carry
  `[MethodImpl(MethodImplOptions.NoInlining)]`. Without the attribute, or behind a helper, the "calling assembly" becomes
  this package or the caller's caller.
- **Keep `FindAssignableTypes<T>(Assembly)`.** It is the 4.1.0 signature, which consumers still compile and bind against.
- **`SkipAutoRegistration` is `Inherited = false`.** A subclass of a skipped class is registered unless it carries the
  attribute too; `TypeDiscovery` ignores the attribute.
- **Never add a duplicate registration in `RegisterOnInherit`.** Every path checks what is already registered first.

## How it works

- With `registerAsBaseType`, an implementation is added under `T` through `TryAddEnumerable`. That call refuses a
  descriptor whose implementation is its service type, so `T` itself, when it is concrete, is added by hand once
  unless a non-keyed registration of `T` whose implementation is `T` (type, instance, or the factory's declared return
  type) exists.
- Without `registerAsBaseType`, each implementation is added under its own type through `TryAdd`, so an earlier
  registration of that type wins.
