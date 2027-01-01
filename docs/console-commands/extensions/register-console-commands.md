---
params:
    - name: assemblies
      description: The assemblies to scan, in the order they should be searched. An empty array registers nothing; the overload taking no assembly is the one that falls back to the calling assembly.
      type: Assembly[]

returns: The `IServiceCollection` instance with the discovered command classes registered.
---

# RegisterConsoleCommands

Registers each discovered command class for the handler [`AddConsoleCommands`](./add-console-commands) adds, as a transient service under its own concrete type, so [`ConsoleCommandHandler`](../services/console-command-handler) builds a fresh one from a new scope per invocation and a command may depend on scoped application services. With no argument it scans the calling assembly; pass assemblies when the commands live in another project. A class marked [`SkipAutoRegistrationAttribute`](/utils/attributes/skip-auto-registration-attribute) is skipped, and a repeat call skips classes an earlier call already registered.

## Usage

::: code-group

```csharp [Program.cs]
using AlmightyShogun.ConsoleCommands;

builder.Services
    .AddConsoleCommands()
    .RegisterConsoleCommands();
```

```csharp [DeployCommand.cs]
using AlmightyShogun.ConsoleCommands;

[Alias("ship")]
[Example("production", true)]
[ConsoleCommand("deploy", "Deploys a named environment.")]
public sealed class DeployCommand : ConsoleCommandBase
{
    public Task ExecuteAsync(string environment, bool force = false)
    {
        Console.WriteLine($"Deploying {environment}. Force: {force}");

        return Task.CompletedTask;
    }
}
```

:::

## Malformed commands

Registration throws `InvalidOperationException` and registers nothing when a discovered class:

- carries no [`ConsoleCommandAttribute`](../attributes/console-command-attribute);
- sets `ArgumentParsing` to a value that is no [`ArgumentParsingMode`](../types/argument-parsing-mode) member, with the message `DeployCommand declares the unknown argument parsing mode '99'.`;
- declares an [alias](../attributes/alias-attribute) equal to its own command name;
- claims a name or alias, compared case-insensitively, that another command already claims, including one registered by an earlier call;
- declares anything other than exactly one public instance `ExecuteAsync`, or one that returns something other than `Task` or `ValueTask`, is generic, declares a `ref`, `out`, or `in` parameter, declares a `CancellationToken` anywhere but last, or declares an array parameter without `params`;
- declares an `ExecuteAsync` parameter whose type cannot be converted from text, such as `Stream`, `Span<T>`, or `params IEnumerable<string>`, with the message `DeployCommand.ExecuteAsync cannot declare the parameter 'payload' of type Stream, because a console argument cannot be converted to it.`;
- declares an [`ExampleAttribute`](../attributes/example-attribute) that its parsing mode cannot represent.

A command name or alias that is blank or contains whitespace, or an alias declared twice, is rejected earlier: the attribute's constructor throws `ArgumentException` when registration reads it. `[Example(null)]` is rejected the same way, with `ArgumentNullException`.

::: warning
Discovery only finds non-abstract classes inheriting [`ConsoleCommandBase`](../types/console-command-base). A class carrying the attribute without it is never registered and never reachable at the prompt.
:::

<FrontmatterDocs/>

## Type signature

```csharp
public IServiceCollection RegisterConsoleCommands();

public IServiceCollection RegisterConsoleCommands(Assembly[] assemblies);
```
