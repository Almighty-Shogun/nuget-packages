# ConsoleCommandHandler

Starts and stops the console command input loop. Application code depends on `IConsoleCommandHandler` and resolves it from a hosted service or entry point when it is ready to read commands. Command classes are discovered separately, by [`RegisterConsoleCommands`](../extensions/register-console-commands).

## StartAsync

Reads lines from `Console.In`, treats the first whitespace-separated token as the command name, and forwards the rest to the matching command class, split according to its [`ArgumentParsingMode`](../types/argument-parsing-mode). Names and aliases match case-insensitively. A token matching neither is logged, with the closest registered name as a suggestion when one is within an edit distance of `Math.Max(1, name.Length / 3)`, and without one otherwise. The loop ends when the token is cancelled, [`Stop`](#stop) is called, or the input stream reaches its end.

On a command declaring [sub-commands](../attributes/console-sub-command-attribute), a next word matching a sub-command name or alias, case-insensitively and as typed before the arguments are split, runs that sub-command with the words after it; any other line goes to `ExecuteAsync`. A command without `ExecuteAsync` typed alone logs `Sub-commands of {command}:` at Information level, then one entry per sub-command, `{name}: {description}` or just `{name}` without a description. Followed by an unknown word, it logs a Warning `{word} is not a sub-command of {command}`, with `. Did you mean {name}?` when a sub-command name or alias is within the same edit distance as for an unknown command. An unknown command name or word longer than 64 characters is cut to 64 followed by `...` in the log.

Lines are read on a background thread, so cancelling the token ends the loop without waiting for one to be typed. The thread reads a single line each time the loop asks for one, so a command that reads `Console.In` for itself receives what is typed while it runs, and a redirected input is consumed no faster than the loop dispatches it. A read already under way cannot be cancelled, only left behind: stopping while the loop is waiting for a line takes that line off standard input and drops it rather than leaving it for whatever reads next, and a stop that arrives while a command is running leaves the input untouched. On an interactive console the typed line is erased before its command runs; with redirected input the echoed line stays.

An exception escaping a command is logged and the prompt keeps reading, so one failing command does not take the console down. Subscribe to [`CommandFailed`](#commandfailed) to report it elsewhere. A command that ends in an `OperationCanceledException` while the loop is stopping, such as during host shutdown, stops quietly whichever token it observed: it is not logged as a failure and raises no event. Input that cannot be parsed or bound, such as an unclosed quote, a wrong argument count, or a value that does not convert, is logged as a warning and raises no event; a failed conversion names the parameter and its expected type, never the typed value. Any other failure on one line is logged and the loop reads the next; only a fault reading the input ends the loop, logged as an error, and this method then returns rather than faulting.

Only one loop may run at a time. Calling this while one is already running, or while the previous loop's reader thread is still finishing its read, logs an error and returns.

::: code-group

```csharp [ConsoleCommandWorker.cs]
using Microsoft.Extensions.Hosting;
using AlmightyShogun.ConsoleCommands;

public sealed class ConsoleCommandWorker(IConsoleCommandHandler commandHandler) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken cancellationToken) => commandHandler.StartAsync(cancellationToken);
}
```

```csharp [Program.cs]
using AlmightyShogun.ConsoleCommands;
using Microsoft.Extensions.DependencyInjection;

builder.Services
    .AddConsoleCommands()
    .RegisterConsoleCommands()
    .AddHostedService<ConsoleCommandWorker>();
```

:::

### Type signature

```csharp
public Task StartAsync(CancellationToken cancellationToken = default);
```

## Stop

Cancels the running loop. A command such as `exit` calls it to shut the prompt down from inside itself.

Calling it when no loop is running logs an error and returns. A command already executing is not interrupted unless it accepts a `CancellationToken` of its own.

```csharp
using AlmightyShogun.ConsoleCommands;

[Alias("quit")]
[ConsoleCommand("exit", "Stops reading console commands.")]
public sealed class ExitCommand(IConsoleCommandHandler commandHandler) : ConsoleCommandBase
{
    public Task ExecuteAsync()
    {
        commandHandler.Stop();

        return Task.CompletedTask;
    }
}
```

### Type signature

```csharp
public void Stop();
```

## CommandFailed

Raised with a [`ConsoleCommandErrorEvent`](../types/console-command-error-event) after a command threw and the failure was logged, for reporting it somewhere the dispatcher knows nothing about, such as telemetry or a non-zero exit code. `CommandName` is the command name or alias as typed, also when a sub-command fails, so `cache clear sessions` reports `cache` and an alias comes through as the alias.

Handlers run on the loop's thread before the next line is read, so a slow one delays the prompt. Each subscriber is invoked in isolation: an exception from one is logged, the remaining subscribers still run, and the loop keeps reading.

```csharp
using Microsoft.Extensions.Logging;
using AlmightyShogun.ConsoleCommands;

public sealed class CommandFailureReporter(IConsoleCommandHandler commandHandler, ILogger<CommandFailureReporter> logger)
{
    public void Subscribe()
    {
        commandHandler.CommandFailed += (_, args) => logger.LogCritical(args.Exception, "Command {CommandName} failed", args.CommandName);
    }
}
```

### Type signature

```csharp
public event EventHandler<ConsoleCommandErrorEvent>? CommandFailed;
```
