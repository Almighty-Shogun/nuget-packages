# Console Commands

Turns a class into a command an operator can type at a running .NET application. Assemblies are scanned for command classes, names and aliases are mapped, string input is converted into `ExecuteAsync` parameters, and each line is dispatched from an input loop. A command can group related actions as sub-commands, typed as `<command> <sub-command> <...args>`.

Commands are ordinary DI-created classes: one that needs application services declares its own constructor, and one that needs none declares no constructor at all. A malformed command, such as one whose parameters cannot be bound from text, stops the application at startup instead of failing when it is typed.

## Categories

- [Extensions](./extensions/add-console-commands) &mdash; startup methods that register the input loop and discover command classes.
- [Attributes](./attributes/console-command-attribute) &mdash; class and method metadata for command and sub-command names, aliases, descriptions, argument parsing, and examples.
- [Services](./services/console-command-handler) &mdash; the input loop application code starts and stops.
- [Utilities](./utilities/console-command-discovery) &mdash; command metadata read by reflection, for building a help listing.
- [Types](./types/console-command-base) &mdash; the base class commands inherit, the argument parsing modes, the metadata a command and its sub-commands are described by, and the failure raised when one throws.

## Quick Example

::: code-group

```csharp [Program.cs]
using Microsoft.Extensions.Hosting;
using AlmightyShogun.ConsoleCommands;
using Microsoft.Extensions.DependencyInjection;

HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);

builder.Services
    .AddConsoleCommands()
    .RegisterConsoleCommands()
    .AddHostedService<ConsoleCommandWorker>();

await builder.Build().RunAsync();
```

```csharp [ConsoleCommandWorker.cs]
using Microsoft.Extensions.Hosting;
using AlmightyShogun.ConsoleCommands;

public sealed class ConsoleCommandWorker(IConsoleCommandHandler commandHandler) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken cancellationToken) => commandHandler.StartAsync(cancellationToken);
}
```

```csharp [PingCommand.cs]
using AlmightyShogun.ConsoleCommands;

[Alias("p")]
[Example("production")]
[ConsoleCommand("ping", "Writes a pong response.")]
public sealed class PingCommand : ConsoleCommandBase
{
    public Task ExecuteAsync(string environment)
    {
        Console.WriteLine($"pong from {environment}");

        return Task.CompletedTask;
    }
}
```

:::
