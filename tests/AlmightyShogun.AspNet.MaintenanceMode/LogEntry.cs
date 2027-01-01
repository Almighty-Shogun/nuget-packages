using Microsoft.Extensions.Logging;

namespace AlmightyShogun.AspNet.MaintenanceMode.Tests;

public sealed record LogEntry(LogLevel Level, string Message, Exception? Exception);
