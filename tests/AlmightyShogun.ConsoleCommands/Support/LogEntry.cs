using Microsoft.Extensions.Logging;

namespace AlmightyShogun.ConsoleCommands.Tests;

public sealed record LogEntry(LogLevel Level, string Message, Exception? Exception);
