---
params:
    - name: args
      description: Example arguments appended after the command name, one value per argument. Each is formatted with the invariant culture, and a `null` element becomes an empty argument. `[Example(null)]` passes a `null` array, for which the constructor throws `ArgumentNullException`.
      type: object[]
      default: '[]'
---

# ExampleAttribute

Adds example input for a command class. [`ConsoleCommandDiscovery.GetAllCommands`](../utilities/console-command-discovery#getallcommands) combines the command name with the formatted values to produce the `Example` value on [`ConsoleCommand`](../types/console-command). The command's [`ArgumentParsingMode`](../types/argument-parsing-mode) decides how the values are joined: `Spaces` rejects an empty argument or one containing whitespace, `Quotes` wraps an empty or whitespace-containing argument in double quotes and rejects one containing `"`, and a rejected example throws `InvalidOperationException` from both `GetAllCommands` and [`RegisterConsoleCommands`](../extensions/register-console-commands).

## Usage

```csharp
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

<FrontmatterDocs/>

## Type signature

```csharp
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class ExampleAttribute : Attribute
{
    public ExampleAttribute(params object[] args);

    public string Example { get; }
}
```
