# AlmightyShogun.ConsoleCommands

Reads console input on a background thread and dispatches each line to an attribute-declared command class.

## Rules

- **DI exception: the dispatcher resolves the command type from a scope it creates.** `ConsoleCommandDispatcher`
  calls `scope.ServiceProvider.GetRequiredService(commandType)` once per invocation, because the command type is only
  known from the typed line. Keep it to that one lookup.
- **Logs keep the `ConsoleCommandHandler` category**, also those the dispatcher writes. Consumers filter on it.
- **Never log what the user typed as an argument value.** Binding failures log the parameter name and expected type;
  an unknown command name is cut to a fixed length.
- **Every check on a command's shape goes in `CommandMetadata.TryDescribe`.** Registration, `GetAllCommands` and the
  `ConsoleCommandBase` constructor all run it, so an invalid command stops startup. `CommandArgumentBinder.CanBind`
  must accept exactly the types `TryBind` can convert.
- **One failing line never ends the loop.** Only a reader or channel fault does; cancellation during shutdown stops
  it quietly, whichever token the command awaited.

## How it works

- A console read cannot be cancelled, so a dedicated reader thread reads one line per request and can outlive
  `StartAsync` until that read returns. Only the thread disposes its semaphore and token source; never dispose
  them in `StartAsync`, or the running thread can use them after disposal. `_readerThread` blocks a new start until the old reader ends.
- Registration stores one `ConsoleCommandDescriptor` singleton per command, with the validated handler method (`null`
  when the class has only sub-commands), its sub-commands, its formatted example and parsing mode; the dispatcher binds
  and invokes from it.
- The word after the command name is matched raw, before argument parsing, against the sub-command names and aliases.
  A match always wins over `ExecuteAsync`, so an unquoted word equal to a sub-command name or alias can never reach
  `ExecuteAsync` as its first argument; quoting it in `Quotes` mode passes it to `ExecuteAsync`.
