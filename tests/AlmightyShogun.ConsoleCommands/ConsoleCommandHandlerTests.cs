using Microsoft.Extensions.Logging;

namespace AlmightyShogun.ConsoleCommands.Tests;

// Console.In is process-wide, and xunit runs the tests of one class one at a time, so only this class replaces it.
public sealed class ConsoleCommandHandlerTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task StartAsync_WhenTheInputEnds_RunsEveryLineAndStops()
    {
        using CommandHost host = new(typeof(EchoCommand));
        using FakeConsoleInput input = FakeConsoleInput.EndingAfter("echo a", "e b c");

        await host.Handler.StartAsync(Token).WaitAsync(_timeout, Token);

        Assert.Equal(2, host.Probe.Calls.Count);
        Assert.Equal(new object?[] { "a" }, host.Probe.Calls[0]);
        Assert.Equal(new object?[] { "b", "c" }, host.Probe.Calls[1]);
        Assert.Empty(host.Logger.Entries);
    }

    [Fact]
    public async Task StartAsync_WhenALineIsEmptyOrWhitespace_SkipsItSilently()
    {
        using CommandHost host = new(typeof(EchoCommand));
        using FakeConsoleInput input = FakeConsoleInput.EndingAfter("", "   ", "\t", " \t ", "echo after");

        await host.Handler.StartAsync(Token).WaitAsync(_timeout, Token);

        Assert.Equal(new object?[] { "after" }, Assert.Single(host.Probe.Calls));
        Assert.Empty(host.Logger.Entries);
    }

    [Fact]
    public async Task StartAsync_WhenACommandThrows_RaisesCommandFailedAndKeepsReading()
    {
        using CommandHost host = new(typeof(ThrowingCommand), typeof(EchoCommand));
        using FakeConsoleInput input = FakeConsoleInput.EndingAfter("boom", "echo after");

        IConsoleCommandHandler handler = host.Handler;
        List<ConsoleCommandErrorEvent> failures = [];
        List<object?> senders = [];

        handler.CommandFailed += (sender, failure) =>
        {
            senders.Add(sender);
            failures.Add(failure);
        };

        await handler.StartAsync(Token).WaitAsync(_timeout, Token);

        ConsoleCommandErrorEvent raised = Assert.Single(failures);

        Assert.Equal("boom", raised.CommandName);
        Assert.Equal("Boom", Assert.IsType<InvalidOperationException>(raised.Exception).Message);
        Assert.Same(handler, Assert.Single(senders));
        Assert.Equal(new object?[] { "after" }, Assert.Single(host.Probe.Calls));

        LogEntry entry = Assert.Single(host.Logger.Entries);

        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal("The boom console command failed", entry.Message);
    }

    [Fact]
    public async Task StartAsync_WhenALineCannotBeHandled_LogsItAndKeepsReading()
    {
        // Registration refuses an undefined mode, so only a hand-made descriptor makes the dispatcher itself throw.
        ConsoleCommandDescriptor broken = CommandMetadata.Describe(typeof(QuotedEchoCommand)) with
        {
            Name = "broken",
            ArgumentParsing = (ArgumentParsingMode)99
        };
        using CommandHost host = new(broken, CommandMetadata.Describe(typeof(EchoCommand)));
        using FakeConsoleInput input = FakeConsoleInput.EndingAfter("broken x", "echo after");

        IConsoleCommandHandler handler = host.Handler;
        var raised = false;

        handler.CommandFailed += (_, _) => raised = true;

        await handler.StartAsync(Token).WaitAsync(_timeout, Token);

        Assert.False(raised);
        Assert.Equal(new object?[] { "after" }, Assert.Single(host.Probe.Calls));

        LogEntry entry = Assert.Single(host.Logger.Entries);

        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal("A console command input line could not be handled", entry.Message);
        Assert.IsType<InvalidOperationException>(entry.Exception);
    }

    [Fact]
    public async Task StartAsync_WhenAQuoteIsNotClosed_LogsAWarningAndKeepsReading()
    {
        using CommandHost host = new(typeof(QuotedEchoCommand), typeof(EchoCommand));
        using FakeConsoleInput input = FakeConsoleInput.EndingAfter("quote \"a b", "echo after");

        await host.Handler.StartAsync(Token).WaitAsync(_timeout, Token);

        Assert.Equal(new object?[] { "after" }, Assert.Single(host.Probe.Calls));
        Assert.Equal(LogLevel.Warning, Assert.Single(host.Logger.Entries).Level);
    }

    [Fact]
    public async Task StartAsync_WhenTheArgumentsAreInvalid_DoesNotConstructTheCommandAndKeepsReading()
    {
        using CommandHost host = new(typeof(TypedCommand), typeof(EchoCommand));
        using FakeConsoleInput input = FakeConsoleInput.EndingAfter("typed many Red", "typed 1", "echo after");

        await host.Handler.StartAsync(Token).WaitAsync(_timeout, Token);

        Assert.Equal(new object?[] { "after" }, Assert.Single(host.Probe.Calls));
        // Only the echo command was constructed: both typed lines failed before construction.
        Assert.Equal(1, host.Probe.Constructions);
        Assert.Equal(2, host.Logger.Entries.Count(entry => entry.Level is LogLevel.Warning));
    }

    [Fact]
    public async Task StartAsync_WhenACommandFailedSubscriberThrows_IsolatesItFromTheOtherSubscribersAndTheLoop()
    {
        using CommandHost host = new(typeof(ThrowingCommand), typeof(EchoCommand));
        using FakeConsoleInput input = FakeConsoleInput.EndingAfter("boom", "echo after");

        IConsoleCommandHandler handler = host.Handler;
        InvalidOperationException subscriberFailure = new("Subscriber failed");
        var laterSubscriberCalls = 0;

        handler.CommandFailed += (_, _) => throw subscriberFailure;
        handler.CommandFailed += (_, _) => laterSubscriberCalls++;

        await handler.StartAsync(Token).WaitAsync(_timeout, Token);

        Assert.Equal(1, laterSubscriberCalls);
        Assert.Equal(new object?[] { "after" }, Assert.Single(host.Probe.Calls));

        LogEntry entry = Assert.Single(host.Logger.Entries, entry => entry.Exception == subscriberFailure);

        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal("A console command failure handler threw an exception", entry.Message);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task StartAsync_WhenACommandStopsBecauseOfShutdown_StopsQuietly(bool linked, bool byStartToken)
    {
        using CommandHost host = new(typeof(WaitingCommand));
        using FakeConsoleInput input = FakeConsoleInput.BlockingAfter($"wait {linked}");
        using CancellationTokenSource shutdown = new();

        IConsoleCommandHandler handler = host.Handler;
        var raised = false;

        handler.CommandFailed += (_, _) => raised = true;

        Task run = handler.StartAsync(shutdown.Token);

        await host.Probe.Started.WaitAsync(_timeout, Token);

        if (byStartToken)
        {
            await shutdown.CancelAsync();
        }
        else
        {
            handler.Stop();
        }

        await run.WaitAsync(_timeout, Token);

        Assert.False(raised);
        Assert.Empty(host.Logger.Entries);
    }

    [Fact]
    public async Task Stop_WhenTheLoopWaitsForInput_EndsStartAsync()
    {
        using CommandHost host = new(typeof(EchoCommand));
        using FakeConsoleInput input = FakeConsoleInput.BlockingAfter("echo a");

        IConsoleCommandHandler handler = host.Handler;
        Task run = handler.StartAsync(Token);

        await input.WaitingForInput.WaitAsync(_timeout, Token);

        handler.Stop();

        await run.WaitAsync(_timeout, Token);

        Assert.Equal(new object?[] { "a" }, Assert.Single(host.Probe.Calls));
        Assert.Empty(host.Logger.Entries);
    }

    [Fact]
    public async Task Stop_WhenACancellationCallbackThrows_LogsTheFailureAndStillStops()
    {
        using CommandHost host = new(typeof(ThrowingCallbackCommand));
        using FakeConsoleInput input = FakeConsoleInput.BlockingAfter("callback");

        IConsoleCommandHandler handler = host.Handler;
        Task run = handler.StartAsync(Token);

        await host.Probe.Started.WaitAsync(_timeout, Token);

        handler.Stop();

        await run.WaitAsync(_timeout, Token);

        LogEntry entry = Assert.Single(host.Logger.Entries);

        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal("Failed to stop the console command handler.", entry.Message);
        Assert.IsType<AggregateException>(entry.Exception);
    }

    [Fact]
    public async Task StartAsync_WhenTheTokenIsAlreadyCanceled_ReturnsWithoutRunningALine()
    {
        using CommandHost host = new(typeof(EchoCommand));
        using FakeConsoleInput input = FakeConsoleInput.EndingAfter("echo a");

        await host.Handler.StartAsync(new CancellationToken(true)).WaitAsync(_timeout, Token);

        Assert.Empty(host.Probe.Calls);
        Assert.Empty(host.Logger.Entries);
    }

    [Fact]
    public void Stop_WhenTheHandlerIsNotRunning_LogsAnError()
    {
        using CommandHost host = new(typeof(EchoCommand));

        host.Handler.Stop();

        LogEntry entry = Assert.Single(host.Logger.Entries);

        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal("Cannot stop the console command handler because it is not running.", entry.Message);
    }

    [Fact]
    public async Task StartAsync_WhenTheHandlerIsAlreadyRunning_LogsAnErrorAndReturns()
    {
        using CommandHost host = new(typeof(EchoCommand));
        using FakeConsoleInput input = FakeConsoleInput.BlockingAfter();

        IConsoleCommandHandler handler = host.Handler;
        Task run = handler.StartAsync(Token);

        await input.WaitingForInput.WaitAsync(_timeout, Token);
        await handler.StartAsync(Token).WaitAsync(_timeout, Token);

        LogEntry entry = Assert.Single(host.Logger.Entries);

        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal("Cannot start the console command handler because it is already running.", entry.Message);
        Assert.False(run.IsCompleted);

        handler.Stop();

        await run.WaitAsync(_timeout, Token);
    }

    [Fact]
    public async Task StartAsync_WhenThePreviousReaderIsStillBlocked_LogsAnErrorAndReturns()
    {
        using CommandHost host = new(typeof(EchoCommand));
        using FakeConsoleInput input = FakeConsoleInput.BlockingAfter();

        IConsoleCommandHandler handler = host.Handler;
        Task run = handler.StartAsync(Token);

        await input.WaitingForInput.WaitAsync(_timeout, Token);

        handler.Stop();

        await run.WaitAsync(_timeout, Token);
        await handler.StartAsync(Token).WaitAsync(_timeout, Token);

        LogEntry entry = Assert.Single(host.Logger.Entries);

        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal("Cannot start the console command handler because the previous console reader is still stopping.", entry.Message);
    }

    [Fact]
    public async Task StartAsync_WhenTheReaderFails_LogsThatTheHandlerStoppedUnexpectedly()
    {
        using CommandHost host = new(typeof(EchoCommand));
        IOException fault = new("Input broke");
        using FakeConsoleInput input = FakeConsoleInput.FaultingAfter(fault, "echo a");

        await host.Handler.StartAsync(Token).WaitAsync(_timeout, Token);

        Assert.Equal(new object?[] { "a" }, Assert.Single(host.Probe.Calls));

        LogEntry entry = Assert.Single(host.Logger.Entries);

        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal("The console command handler stopped unexpectedly.", entry.Message);
        Assert.Same(fault, entry.Exception?.InnerException);
    }

    [Fact]
    public async Task StartAsync_WhenCommandsRun_DisposesTheScopeOfEach()
    {
        using CommandHost host = new(typeof(ScopedCommand));
        using FakeConsoleInput input = FakeConsoleInput.EndingAfter("scoped", "scoped");

        await host.Handler.StartAsync(Token).WaitAsync(_timeout, Token);

        ScopedDependency[] dependencies = [.. host.Probe.Calls.Select(call => Assert.IsType<ScopedDependency>(call[0]))];

        Assert.Equal(2, dependencies.Length);
        Assert.NotSame(dependencies[0], dependencies[1]);
        Assert.All(dependencies, dependency => Assert.True(dependency.IsDisposed));
    }

    [Fact]
    public async Task StartAsync_WhenASubCommandThrows_RaisesCommandFailedWithTheTypedNameAndKeepsReading()
    {
        using CommandHost host = new(typeof(VaultCommand), typeof(EchoCommand));
        using FakeConsoleInput input = FakeConsoleInput.EndingAfter("VAULT break", "echo after");

        IConsoleCommandHandler handler = host.Handler;
        List<ConsoleCommandErrorEvent> failures = [];

        handler.CommandFailed += (_, failure) => failures.Add(failure);

        await handler.StartAsync(Token).WaitAsync(_timeout, Token);

        ConsoleCommandErrorEvent raised = Assert.Single(failures);

        Assert.Equal("VAULT", raised.CommandName);
        Assert.Equal("Broken", Assert.IsType<InvalidOperationException>(raised.Exception).Message);
        Assert.Equal(new object?[] { "after" }, Assert.Single(host.Probe.Calls));

        LogEntry entry = Assert.Single(host.Logger.Entries);

        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal("The VAULT console command failed", entry.Message);
    }

    [Fact]
    public async Task StartAsync_WhenASubCommandLineIsInvalid_LogsItAndKeepsReading()
    {
        using CommandHost host = new(typeof(DoorCommand), typeof(UnlockCommand), typeof(EchoCommand));
        using FakeConsoleInput input = FakeConsoleInput.EndingAfter("door zzzz", "unlock map", "echo after");

        await host.Handler.StartAsync(Token).WaitAsync(_timeout, Token);

        Assert.Equal(new object?[] { "after" }, Assert.Single(host.Probe.Calls));
        Assert.Equal(2, host.Logger.Entries.Count(entry => entry.Level is LogLevel.Warning));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task StartAsync_WhenASubCommandStopsBecauseOfShutdown_StopsQuietly(bool linked, bool byStartToken)
    {
        using CommandHost host = new(typeof(VaultCommand));
        using FakeConsoleInput input = FakeConsoleInput.BlockingAfter($"vault wait {linked}");
        using CancellationTokenSource shutdown = new();

        IConsoleCommandHandler handler = host.Handler;
        var raised = false;

        handler.CommandFailed += (_, _) => raised = true;

        Task run = handler.StartAsync(shutdown.Token);

        await host.Probe.Started.WaitAsync(_timeout, Token);

        if (byStartToken)
        {
            await shutdown.CancelAsync();
        }
        else
        {
            handler.Stop();
        }

        await run.WaitAsync(_timeout, Token);

        Assert.False(raised);
        Assert.Empty(host.Logger.Entries);
    }
}
