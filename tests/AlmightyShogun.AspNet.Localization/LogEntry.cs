using Microsoft.Extensions.Logging;

namespace AlmightyShogun.AspNet.Localization.Tests;

public sealed record LogEntry(LogLevel Level, string Message, Exception? Exception);
