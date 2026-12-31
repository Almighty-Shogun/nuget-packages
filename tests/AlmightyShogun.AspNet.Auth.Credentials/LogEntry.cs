using Microsoft.Extensions.Logging;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed record LogEntry(LogLevel Level, string Message, Exception? Exception);
