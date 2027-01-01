# ConsoleCommandBase

Base class for application-defined console commands. A command class inherits from it, carries [`ConsoleCommandAttribute`](../attributes/console-command-attribute), and defines a public instance `ExecuteAsync`, one or more [`ConsoleSubCommandAttribute`](../attributes/console-sub-command-attribute) methods, or both, whose parameters the dispatcher binds from the typed arguments. The base validates the derived class and exposes its name, description, and aliases; its constructor throws `InvalidOperationException` naming the class when it breaks a rule below or one listed under [malformed commands](../extensions/register-console-commands#malformed-commands), except a name or alias that another command already claims, which only registration checks.

## ExecuteAsync

The derived class defines at most one public instance `ExecuteAsync` returning `Task` or `ValueTask`, and may leave it out when it declares at least one sub-command. A method named `ExecuteAsync`, in the class or a base class, that is not a public instance method is rejected. It must not be generic and must not declare `ref`, `out`, or `in` parameters. Its parameters become positional command arguments: non-optional ones are required, optional ones take their C# default when the user omits them, and an argument count outside those bounds is logged as a warning instead of invoking the command.

A `params` array in the last position collects every remaining argument, so it accepts zero or more and arrives empty when the line stops short of it, or as its declared default when it has one. Any other array parameter is rejected. Arguments are split on any whitespace unless the command uses [`ArgumentParsingMode.Quotes`](./argument-parsing-mode), which lets a double-quoted argument carry whitespace.

Each argument is converted with the invariant culture, a nullable type as its underlying type. An enum takes a case-insensitive name or number that must be a defined value; a `[Flags]` enum also takes a combination such as `Read,Write` whose bits are all defined, and `0` only when the enum declares a zero member. A number is parsed with `TryParse`, in the `Integer` number style for integral types and the `Float` style for `float`, `double`, and `decimal`: no thousands separator, so `1,000` and `1,5` are refused, while `1.5` and an exponent such as `1e3` bind to any of the three. A number outside the type's range is refused, `1e39` for `float` and `1e309` for `double` included, while an explicit `Infinity`, `-Infinity`, or `NaN` binds to either. Any other type goes through `Convert.ChangeType`, then the type's `TypeConverter`. A parameter type none of these converts from text, such as `Stream`, `Span<T>`, or `params IEnumerable<string>`, makes [`RegisterConsoleCommands`](../extensions/register-console-commands) throw `InvalidOperationException` at startup. A failed conversion is logged as a warning naming the parameter and its expected type, never the typed value, and the command does not run.

A `CancellationToken` is allowed only as the last parameter; the dispatcher supplies it rather than the user, and it is signalled when the command loop is stopping.

A [`ConsoleSubCommandAttribute`](../attributes/console-sub-command-attribute) method follows the same parameter rules and the class's parsing mode, and binds the words after its sub-command name. It must be a public instance method returning `Task` or `ValueTask`, and must not be named `ExecuteAsync`.

::: code-group

```csharp [PromoteCommand.cs]
using AlmightyShogun.ConsoleCommands;

[ConsoleCommand("promote", "Promotes a release to an environment.")]
public sealed class PromoteCommand(IReleaseService releaseService) : ConsoleCommandBase
{
    public async Task ExecuteAsync(string version, string environment = "staging", CancellationToken cancellationToken = default)
    {
        await releaseService.PromoteAsync(version, environment, cancellationToken);

        Console.WriteLine($"Promoted {version} to {environment}");
    }
}
```

```csharp [IReleaseService.cs]
public interface IReleaseService
{
    Task PromoteAsync(string version, string environment, CancellationToken cancellationToken = default);
}
```

:::

::: tip
The base takes no constructor arguments, so a command needing nothing declares no constructor at all. One that needs application services declares its own, and the dispatcher resolves them from a fresh scope per invocation.
:::

## Name

The command name from [`ConsoleCommandAttribute`](../attributes/console-command-attribute), available to the derived class.

### Type signature

```csharp
protected string Name { get; }
```

## Description

The command description from [`ConsoleCommandAttribute`](../attributes/console-command-attribute), or `null` when none is declared.

### Type signature

```csharp
protected string? Description { get; }
```

## Aliases

The aliases from [`AliasAttribute`](../attributes/alias-attribute), or an empty list when the class declares none.

### Type signature

```csharp
protected IReadOnlyList<string> Aliases { get; }
```
