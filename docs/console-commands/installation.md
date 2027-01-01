# Installation

Install `AlmightyShogun.ConsoleCommands` in the .NET console or hosted application that should discover and run command classes from dependency injection. The package targets `net11.0` and expects command implementations to be registered from one or more assemblies.

```sh
dotnet add package AlmightyShogun.ConsoleCommands
```

## Dependencies

### Project references

- [`AlmightyShogun.Utils`](/utils/) &mdash; scans assemblies for command classes, provides the [`SkipAutoRegistrationAttribute`](/utils/attributes/skip-auto-registration-attribute) that keeps one out of registration, and erases the typed line before a command runs.

## Startup Registration

[`AddConsoleCommands`](./extensions/add-console-commands) registers the input loop, and [`RegisterConsoleCommands`](./extensions/register-console-commands) discovers the command classes it dispatches to. Nothing reads the console until [`IConsoleCommandHandler`](./services/console-command-handler) is resolved and started.

```csharp
using AlmightyShogun.ConsoleCommands;

builder.Services
    .AddConsoleCommands()
    .RegisterConsoleCommands();
```
