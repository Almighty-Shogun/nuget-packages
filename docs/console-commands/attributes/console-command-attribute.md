---
params:
    - name: name
      description: Command name typed by the user in the console input, matched case-insensitively. The constructor throws `ArgumentException` when it is blank or contains whitespace, since input is split on whitespace before the first token is matched.
      type: string

    - name: description
      description: The one-line explanation surfaced as `Description` on [`ConsoleCommand`](../types/console-command) for a help listing.
      type: string?
      default: 'null'

    - name: ignoreExtraArgs
      description: Whether extra input arguments to `ExecuteAsync` are discarded instead of treated as an invalid argument count; a sub-command sets its own on [`ConsoleSubCommandAttribute`](./console-sub-command-attribute). It relaxes only the upper bound, so a command still refuses to run when too few arguments are supplied to fill its required parameters.
      type: bool
      default: 'false'

    - name: ArgumentParsing
      description: A named property choosing how the text after the command name is split into arguments, for `ExecuteAsync` and every sub-command of the class. [`ArgumentParsingMode.Quotes`](../types/argument-parsing-mode) lets a double-quoted argument carry whitespace. A value that is no `ArgumentParsingMode` member makes [`RegisterConsoleCommands`](../extensions/register-console-commands) throw `InvalidOperationException` at startup.
      type: ArgumentParsingMode
      default: ArgumentParsingMode.Spaces
---

# ConsoleCommandAttribute

Marks a command class with its name, optional description, argument-count behavior, and argument parsing mode. Required on every class inheriting [`ConsoleCommandBase`](../types/console-command-base). Parameters on the class's public `ExecuteAsync` become command arguments, as do those of each [`ConsoleSubCommandAttribute`](./console-sub-command-attribute) method after its sub-command name; optional ones may be omitted, and `ignoreExtraArgs` decides whether trailing arguments are accepted.

## Usage

::: code-group

```csharp [StatusCommand.cs]
using AlmightyShogun.ConsoleCommands;

[ConsoleCommand("status", "Writes the current worker status.")]
public sealed class StatusCommand : ConsoleCommandBase
{
    public Task ExecuteAsync()
    {
        Console.WriteLine("Worker is running.");

        return Task.CompletedTask;
    }
}
```

```csharp [DeployCommand.cs]
using AlmightyShogun.ConsoleCommands;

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

<FrontmatterDocs/>

## Type signature

```csharp
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class ConsoleCommandAttribute : Attribute
{
    public ConsoleCommandAttribute(string name, string? description = null, bool ignoreExtraArgs = false);

    public string Name { get; }
    public string? Description { get; }
    public bool IgnoreExtraArgs { get; }
    public ArgumentParsingMode ArgumentParsing { get; set; } = ArgumentParsingMode.Spaces;
}
```
