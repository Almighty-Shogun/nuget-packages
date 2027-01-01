---
fields:
    - name: Name
      description: The name from [`ConsoleSubCommandAttribute`](../attributes/console-sub-command-attribute), typed as the word after the command name.
      type: string

    - name: Description
      description: The explanation for a listing, or `null` when the sub-command was declared without one.
      type: string?

    - name: Aliases
      description: The extra names the sub-command answers to, from [`AliasAttribute`](../attributes/alias-attribute) on its method. Empty when it declares none.
      type: 'IReadOnlyList<string>'

    - name: Usage
      description: The full line to type, as the command name, the sub-command name, and one `<name:Type>` placeholder per method parameter in the form of [`ConsoleCommand.Usage`](./console-command), such as `cache clear <region:String>`. A sub-command with no parameters to show yields the two names alone.
      type: string

    - name: Example
      description: A complete sample invocation from [`ExampleAttribute`](../attributes/example-attribute) on the method, including the command and sub-command names, such as `cache clear sessions`, formatted for the command's [`ArgumentParsingMode`](./argument-parsing-mode), or `null` when the sub-command declares none.
      type: string?
---

# ConsoleSubCommand

The metadata describing one sub-command of a discovered command, read from `SubCommands` on [`ConsoleCommand`](./console-command) and built from a [`ConsoleSubCommandAttribute`](../attributes/console-sub-command-attribute) method's attributes and parameters. It is a read model, so holding one never constructs the command class. Instances come only from [`ConsoleCommandDiscovery.GetAllCommands`](../utilities/console-command-discovery#getallcommands).

## Usage

```csharp
using AlmightyShogun.ConsoleCommands;

foreach (ConsoleCommand command in ConsoleCommandDiscovery.GetAllCommands())
{
    foreach (ConsoleSubCommand subCommand in command.SubCommands)
    {
        Console.WriteLine($"{subCommand.Usage} - {subCommand.Description ?? string.Empty}");

        if (subCommand.Example is not null)
        {
            Console.WriteLine($"    Example: {subCommand.Example}");
        }
    }
}
```

<FrontmatterDocs/>

## Type signature

```csharp
public sealed class ConsoleSubCommand
{
    public string Name { get; }
    public string? Description { get; }
    public IReadOnlyList<string> Aliases { get; }
    public string Usage { get; }
    public string? Example { get; }
}
```
