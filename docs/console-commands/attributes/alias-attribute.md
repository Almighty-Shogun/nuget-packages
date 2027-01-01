---
params:
    - name: aliases
      description: Alternative command names that resolve to the same command class, matched case-insensitively like the command name. The constructor throws `ArgumentNullException` for a `null` array, and `ArgumentException` for a blank alias, an alias containing whitespace, or an alias declared twice (case-insensitive).
      type: string[]
      default: '[]'
---

# AliasAttribute

Adds one or more aliases to a command class, so a short form or a retired name keeps working without a second class. [`ConsoleCommandHandler`](../services/console-command-handler) maps each alias to the same command type as the name on [`ConsoleCommandAttribute`](./console-command-attribute), matching case-insensitively. An alias equal to the class's own command name, or already claimed by another command's name or alias, makes [`RegisterConsoleCommands`](../extensions/register-console-commands) throw `InvalidOperationException`.

## Usage

```csharp
using AlmightyShogun.ConsoleCommands;

[Alias("stop", "quit")]
[ConsoleCommand("shutdown", "Stops the application.")]
public sealed class ShutdownCommand : ConsoleCommandBase
{
    public Task ExecuteAsync()
    {
        Console.WriteLine("Stopping...");

        return Task.CompletedTask;
    }
}
```

<FrontmatterDocs/>

## Type signature

```csharp
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class AliasAttribute : Attribute
{
    public AliasAttribute(params string[] aliases);

    public IReadOnlyList<string> Aliases { get; }
}
```
