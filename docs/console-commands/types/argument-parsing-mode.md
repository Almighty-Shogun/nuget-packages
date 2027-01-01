# ArgumentParsingMode

Chooses how the text after the command name is split into arguments, set per command through `ArgumentParsing` on [`ConsoleCommandAttribute`](../attributes/console-command-attribute) for `ExecuteAsync` and every [sub-command](../attributes/console-sub-command-attribute), and how [`ExampleAttribute`](../attributes/example-attribute) values are formatted. The default is `Spaces`. A value that is no member makes [`RegisterConsoleCommands`](../extensions/register-console-commands) throw `InvalidOperationException` at startup.

## Usage

```csharp
using AlmightyShogun.ConsoleCommands;

[Example("ops", "Deploy starts at 18:00")]
[ConsoleCommand("announce", "Posts a message to a channel.", ArgumentParsing = ArgumentParsingMode.Quotes)]
public sealed class AnnounceCommand : ConsoleCommandBase
{
    public Task ExecuteAsync(string channel, string message)
    {
        Console.WriteLine($"#{channel}: {message}");

        return Task.CompletedTask;
    }
}
```

## Members

| Member | Description |
|---|---|
| `Spaces` | Splits the arguments on any whitespace, including tabs, and drops empty entries, so no argument can contain whitespace and `"` is an ordinary character. |
| `Quotes` | Splits the arguments on whitespace outside double quotes, so `announce ops "Deploy starts at 18:00"` passes the message as one argument. Each `"` toggles quoting and is removed, `""` yields an empty argument, and there is no escape for a literal `"`. A line with an unclosed quote is logged as an invalid-arguments warning under the command's declared name, followed by the sub-command name on a sub-command, the command does not run, and [`CommandFailed`](../services/console-command-handler#commandfailed) is not raised. |

## Type signature

```csharp
public enum ArgumentParsingMode
{
    Spaces,
    Quotes
}
```
