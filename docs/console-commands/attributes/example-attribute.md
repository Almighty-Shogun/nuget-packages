---
params:
    - name: args
      description: Example arguments appended after the command name, or after the sub-command name on a sub-command method, one value per argument. Each is formatted with the invariant culture, and a `null` element becomes an empty argument. The values are checked only against the parsing mode, never against the parameter count or types. `[Example(null)]` passes a `null` array, for which the constructor throws `ArgumentNullException`.
      type: object[]
      default: '[]'
---

# ExampleAttribute

Adds example input for a command class that defines `ExecuteAsync` or for a [`ConsoleSubCommandAttribute`](./console-sub-command-attribute) method. [`ConsoleCommandDiscovery.GetAllCommands`](../utilities/console-command-discovery#getallcommands) combines the command name, and on a method the sub-command name, with the formatted values to produce the `Example` value on [`ConsoleCommand`](../types/console-command) or [`ConsoleSubCommand`](../types/console-sub-command). The command's [`ArgumentParsingMode`](../types/argument-parsing-mode) decides how the values are joined: `Spaces` rejects an empty argument or one containing whitespace, `Quotes` wraps an empty or whitespace-containing argument in double quotes and rejects one containing `"`, and a rejected example, the attribute on a method without `[ConsoleSubCommand]`, or the attribute on a class without `ExecuteAsync` throws `InvalidOperationException` from both `GetAllCommands` and [`RegisterConsoleCommands`](../extensions/register-console-commands).

## Usage

::: code-group

```csharp [UserCommand.cs]
using AlmightyShogun.ConsoleCommands;

[Example(42, "Ada")]
[ConsoleCommand("user", "Prints user information.")]
public sealed class UserCommand : ConsoleCommandBase
{
    public Task ExecuteAsync(int userId, string name)
    {
        Console.WriteLine($"Loading user {userId} ({name})");

        return Task.CompletedTask;
    }
}
```

```csharp [CacheCommand.cs]
using AlmightyShogun.ConsoleCommands;

[ConsoleCommand("cache", "Manages the application cache")]
internal sealed class CacheCommand : ConsoleCommandBase
{
    [Example("sessions")]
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
public sealed class ExampleAttribute : Attribute
{
    public ExampleAttribute(params object[] args);

    public string Example { get; }
}
```
