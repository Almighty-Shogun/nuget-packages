---
params:
    - name: name
      description: Sub-command name typed after the command name, matched case-insensitively. The constructor throws `ArgumentException` when it is blank or contains whitespace, since input is split on whitespace before the word is matched.
      type: string

    - name: description
      description: The one-line explanation surfaced as `Description` on [`ConsoleSubCommand`](../types/console-sub-command), and listed when a command without `ExecuteAsync` is typed alone.
      type: string?
      default: 'null'

    - name: ignoreExtraArgs
      description: Whether extra input arguments after the sub-command name are discarded instead of treated as an invalid argument count. It relaxes only the upper bound, so a sub-command still refuses to run when too few arguments are supplied to fill its required parameters.
      type: bool
      default: 'false'
---

# ConsoleSubCommandAttribute

Marks a public instance method returning `Task` or `ValueTask` on a [`ConsoleCommandAttribute`](./console-command-attribute) class as a sub-command, typed as `<command> <sub-command> <...args>`, one level deep. The method's parameters become its arguments under the same rules as [`ExecuteAsync`](../types/console-command-base#executeasync), split by the class's [`ArgumentParsingMode`](../types/argument-parsing-mode). [`AliasAttribute`](./alias-attribute) and [`ExampleAttribute`](./example-attribute) work on the method as they do on the class. A sub-command method may be declared in a base class, and an override of it stays the same sub-command, with the attributes of the method it overrides unless it declares its own.

## Usage

```csharp
using AlmightyShogun.ConsoleCommands;

[ConsoleCommand("cache", "Manages the application cache")]
internal sealed class CacheCommand : ConsoleCommandBase
{
    [Alias("flush")]
    [Example("sessions")]
    [ConsoleSubCommand("clear", "Clears one cache region")]
    public Task ClearAsync(string region)
    {
        Console.WriteLine($"Cleared the cache region {region}");

        return Task.CompletedTask;
    }

    [ConsoleSubCommand("stats", "Shows the cache statistics")]
    public Task StatsAsync()
    {
        Console.WriteLine("Showing the cache statistics");

        return Task.CompletedTask;
    }
}
```

## Sub-command dispatch

When the word after the command name matches a sub-command name or alias, compared case-insensitively, that method runs with the remaining words, so `cache clear sessions` calls `ClearAsync("sessions")`. The word is matched as typed, before the arguments are split, so in `Quotes` mode a quoted `"clear"` does not match. Otherwise `ExecuteAsync` receives all the words after the command name. `ExecuteAsync` is optional on a class with at least one sub-command: without it, the command typed alone logs `Sub-commands of cache:` at Information level, then one entry per sub-command, `clear: Clears one cache region` or just `clear` without a description. An unknown word logs a Warning such as `cleer is not a sub-command of cache. Did you mean clear?`, the hint being the closest sub-command name or alias within the edit distance an unknown command name allows.

::: warning
A sub-command always wins over `ExecuteAsync`. On a class declaring both, an unquoted word equal to a sub-command name or alias can never be passed to `ExecuteAsync` as its first argument. In `Quotes` mode, quoting it, as in `cache "clear"`, passes it to `ExecuteAsync`.
:::

<FrontmatterDocs/>

## Type signature

```csharp
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class ConsoleSubCommandAttribute : Attribute
{
    public ConsoleSubCommandAttribute(string name, string? description = null, bool ignoreExtraArgs = false);

    public string Name { get; }
    public string? Description { get; }
    public bool IgnoreExtraArgs { get; }
}
```
