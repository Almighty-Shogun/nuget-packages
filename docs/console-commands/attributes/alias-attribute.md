---
params:
    - name: aliases
      description: Alternative names that resolve to the same command class or sub-command method, matched case-insensitively like the name they stand for. The constructor throws `ArgumentNullException` for a `null` array, and `ArgumentException` for a blank alias, an alias containing whitespace, or an alias declared twice (case-insensitive).
      type: string[]
      default: '[]'
---

# AliasAttribute

Adds one or more aliases to a command class or to a [`ConsoleSubCommandAttribute`](./console-sub-command-attribute) method, so a short form or a retired name keeps working without a second class or method. [`ConsoleCommandHandler`](../services/console-command-handler) maps each alias to the same command type as the name on [`ConsoleCommandAttribute`](./console-command-attribute), or to the same sub-command as its name, matching case-insensitively. An alias equal to its own name, a command alias already claimed by another command's name or alias, a sub-command alias already claimed by another sub-command of the same command, and the attribute on a method without `[ConsoleSubCommand]` all make [`RegisterConsoleCommands`](../extensions/register-console-commands) throw `InvalidOperationException`.

## Usage

::: code-group

```csharp [ShutdownCommand.cs]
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

```csharp [CacheCommand.cs]
using AlmightyShogun.ConsoleCommands;

[ConsoleCommand("cache", "Manages the application cache")]
internal sealed class CacheCommand : ConsoleCommandBase
{
    [Alias("flush")]
    [ConsoleSubCommand("clear", "Clears one cache region")]
    public Task ClearAsync(string region)
    {
        Console.WriteLine($"Cleared the cache region {region}");

        return Task.CompletedTask;
    }
}
```

:::

<FrontmatterDocs/>

## Type signature

```csharp
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = false)]
public sealed class AliasAttribute : Attribute
{
    public AliasAttribute(params string[] aliases);

    public IReadOnlyList<string> Aliases { get; }
}
```
