using Microsoft.Extensions.Logging;

namespace AlmightyShogun.AspNet.Core.Tests;

public sealed record LogEntry(LogLevel Level, string Message, Exception? Exception);
