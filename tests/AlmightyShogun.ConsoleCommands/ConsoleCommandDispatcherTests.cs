using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.ConsoleCommands.Tests;

public sealed class ConsoleCommandDispatcherTests
{
    private const string _secret = "s3cr3t-value";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("echo a b")]
    [InlineData("echo\ta\tb")]
    [InlineData("echo  a \t b  ")]
    [InlineData("   echo a b")]
    [InlineData("\t echo\t\ta b")]
    public async Task DispatchAsync_WhenSpacesArgumentsAreSeparatedByAnyWhitespace_SplitsThem(string input)
    {
        using CommandHost host = new(typeof(EchoCommand));

        Assert.Null(await host.Dispatcher.DispatchAsync(input, Token));

        Assert.Equal(new object?[] { "a", "b" }, Assert.Single(host.Probe.Calls));
        Assert.Empty(host.Logger.Entries);
    }

    [Theory]
    [InlineData("echo")]
    [InlineData("echo   ")]
    [InlineData("  echo\t")]
    public async Task DispatchAsync_WhenTheLineHasOnlyTheName_PassesNoArguments(string input)
    {
        using CommandHost host = new(typeof(EchoCommand));

        await host.Dispatcher.DispatchAsync(input, Token);

        Assert.Empty(Assert.Single(host.Probe.Calls));
    }

    [Theory]
    [InlineData("quote \"a b\" c", new[] { "a b", "c" })]
    [InlineData("quote a\"b c\"d", new[] { "ab cd" })]
    [InlineData("quote \"\"", new[] { "" })]
    [InlineData("quote \"\" x", new[] { "", "x" })]
    [InlineData("quote\t\"x\ty\"", new[] { "x\ty" })]
    [InlineData("quote  a \t b ", new[] { "a", "b" })]
    [InlineData("quote", new string[0])]
    public async Task DispatchAsync_WhenQuotesArgumentsAreGiven_KeepsQuotedWhitespace(string input, string[] expected)
    {
        using CommandHost host = new(typeof(QuotedEchoCommand));

        await host.Dispatcher.DispatchAsync(input, Token);

        Assert.Equal(expected, Assert.Single(host.Probe.Calls).Cast<string>());
    }

    [Theory]
    [InlineData("quote \"a b")]
    [InlineData("quote a\"")]
    [InlineData("quote \"a\" \"b")]
    public async Task DispatchAsync_WhenAQuoteIsNotClosed_LogsAWarningAndDoesNotRunTheCommand(string input)
    {
        using CommandHost host = new(typeof(QuotedEchoCommand));

        Assert.Null(await host.Dispatcher.DispatchAsync(input, Token));

        Assert.Empty(host.Probe.Calls);

        LogEntry entry = Assert.Single(host.Logger.Entries);

        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal("Invalid arguments on command quote. Unterminated quoted argument.", entry.Message);
    }

    [Fact]
    public async Task DispatchAsync_WhenSpacesArgumentsContainQuotes_KeepsThemAsTyped()
    {
        using CommandHost host = new(typeof(EchoCommand));

        await host.Dispatcher.DispatchAsync("echo \"a b\"", Token);

        Assert.Equal(new object?[] { "\"a", "b\"" }, Assert.Single(host.Probe.Calls));
    }

    [Theory]
    [InlineData("echo x")]
    [InlineData("ECHO x")]
    [InlineData("Echo x")]
    [InlineData("e x")]
    [InlineData("E x")]
    public async Task DispatchAsync_WhenTheNameOrAnAliasIsTypedInAnyCase_RunsTheCommand(string input)
    {
        using CommandHost host = new(typeof(EchoCommand), typeof(StrictCommand));

        await host.Dispatcher.DispatchAsync(input, Token);

        Assert.Equal(new object?[] { "x" }, Assert.Single(host.Probe.Calls));
    }

    [Theory]
    [InlineData("echx", "echo")]
    [InlineData("ECHX", "echo")]
    [InlineData("x", "e")]
    [InlineData("strixx", "strict")]
    [InlineData("strictx", "strict")]
    [InlineData("strct", "strict")]
    [InlineData("strictxyz", "strict")]
    public async Task DispatchAsync_WhenAnUnknownNameIsCloseToACommand_SuggestsIt(string name, string suggestion)
    {
        using CommandHost host = new(typeof(EchoCommand), typeof(StrictCommand));

        Assert.Null(await host.Dispatcher.DispatchAsync($"{name} argument", Token));

        LogEntry entry = Assert.Single(host.Logger.Entries);

        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal($"{name} is not registered as a console command. Did you mean {suggestion}?", entry.Message);
        Assert.Empty(host.Probe.Calls);
    }

    [Theory]
    [InlineData("zzzz")]
    [InlineData("stxxxt")]
    [InlineData("xy")]
    [InlineData("strictwxyz")]
    public async Task DispatchAsync_WhenAnUnknownNameIsFartherThanAThirdOfItsLength_SuggestsNothing(string name)
    {
        using CommandHost host = new(typeof(StrictCommand), typeof(TailCommand));

        await host.Dispatcher.DispatchAsync(name, Token);

        LogEntry entry = Assert.Single(host.Logger.Entries);

        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal($"{name} is not registered as a console command", entry.Message);
    }

    [Fact]
    public async Task DispatchAsync_WhenSeveralCommandsAreClose_SuggestsTheClosest()
    {
        using CommandHost host = new(typeof(StrictCommand), typeof(ScopedCommand));

        await host.Dispatcher.DispatchAsync("scopet", Token);

        Assert.Equal("scopet is not registered as a console command. Did you mean scoped?", Assert.Single(host.Logger.Entries).Message);
    }

    [Theory]
    [InlineData(64, false)]
    [InlineData(65, true)]
    [InlineData(1_000_000, true)]
    public async Task DispatchAsync_WhenAnUnknownNameIsLong_LogsAtMost64CharactersOfIt(int length, bool cut)
    {
        using CommandHost host = new(typeof(EchoCommand));
        string name = new('q', length);

        await host.Dispatcher.DispatchAsync(name, Token);

        string expectedName = cut ? $"{new string('q', 64)}..." : name;

        Assert.Equal($"{expectedName} is not registered as a console command", Assert.Single(host.Logger.Entries).Message);
    }

    [Fact]
    public async Task DispatchAsync_WhenTheUnknownNameIsOneMegabyte_CompletesWellUnderASecond()
    {
        using CommandHost host = new(typeof(EchoCommand), typeof(StrictCommand), typeof(TailCommand));
        string name = new('a', 1_000_000);

        Stopwatch stopwatch = Stopwatch.StartNew();

        await host.Dispatcher.DispatchAsync($"{name} {name}", Token);

        stopwatch.Stop();

        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(1), $"Dispatching took {stopwatch.Elapsed}.");
    }

    [Fact]
    public async Task DispatchAsync_WhenACandidateIsFarLongerOrShorterThanTheName_DoesNotCompareIt()
    {
        // Comparing a 200,000 character name with this alias would take seconds; the length filter makes it instant.
        ConsoleCommandDescriptor descriptor = CommandMetadata.Describe(typeof(EchoCommand)) with { Aliases = [new string('b', 20_000)] };
        using CommandHost host = new(descriptor);

        Stopwatch stopwatch = Stopwatch.StartNew();

        await host.Dispatcher.DispatchAsync(new string('a', 200_000), Token);

        stopwatch.Stop();

        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(1), $"Dispatching took {stopwatch.Elapsed}.");
        Assert.EndsWith("... is not registered as a console command", Assert.Single(host.Logger.Entries).Message);
    }

    [Theory]
    [InlineData("strict", "Invalid number of parameters on command strict. Expected 2, got 0")]
    [InlineData("strict 1", "Invalid number of parameters on command strict. Expected 2, got 1")]
    [InlineData("strict 1 a b", "Invalid number of parameters on command strict. Expected 2, got 3")]
    [InlineData("tail", "Invalid number of parameters on command tail. Expected at least 1, got 0")]
    public async Task DispatchAsync_WhenTheArgumentCountIsWrong_LogsItAndDoesNotConstructTheCommand(string input, string expected)
    {
        using CommandHost host = new(typeof(StrictCommand), typeof(TailCommand));

        Assert.Null(await host.Dispatcher.DispatchAsync(input, Token));

        LogEntry entry = Assert.Single(host.Logger.Entries);

        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal(expected, entry.Message);
        Assert.Equal(0, host.Probe.Constructions);
    }

    [Fact]
    public async Task DispatchAsync_WhenExtraArgumentsAreIgnored_RunsWithTheDeclaredOnes()
    {
        using CommandHost host = new(typeof(LenientCommand));

        await host.Dispatcher.DispatchAsync("lenient 4 extra more", Token);

        Assert.Equal(new object?[] { 4 }, Assert.Single(host.Probe.Calls));
        Assert.Empty(host.Logger.Entries);
    }

    [Theory]
    [InlineData($"typed {_secret} Red", "Cannot convert the value for parameter count to type Int32")]
    [InlineData("typed 1,000 Red", "Cannot convert the value for parameter count to type Int32")]
    [InlineData($"tail a 1 {_secret}", "Cannot convert the value for parameter rest to type Int32")]
    [InlineData($"typed 1 {_secret}", "Invalid enum value for parameter color. Valid values are: Red, Green")]
    public async Task DispatchAsync_WhenAnArgumentCannotBeBound_LogsTheParameterAndTypeButNotTheValue(string input, string expected)
    {
        using CommandHost host = new(typeof(TypedCommand), typeof(TailCommand));

        Assert.Null(await host.Dispatcher.DispatchAsync(input, Token));

        LogEntry entry = Assert.Single(host.Logger.Entries);

        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal(expected, entry.Message);
        Assert.DoesNotContain(_secret, entry.Message);
        Assert.Equal(0, host.Probe.Constructions);
    }

    [Fact]
    public async Task DispatchAsync_WhenTheArgumentsBind_RunsTheCommandWithTheConvertedValues()
    {
        using CommandHost host = new(typeof(TypedCommand), typeof(TailCommand));

        await host.Dispatcher.DispatchAsync("typed 3 green", Token);
        await host.Dispatcher.DispatchAsync("tail first 1 2", Token);

        Assert.Equal(new object?[] { 3, Color.Green }, host.Probe.Calls[0]);
        Assert.Equal("first", host.Probe.Calls[1][0]);
        Assert.Equal([1, 2], Assert.IsType<int[]>(host.Probe.Calls[1][1]));
    }

    [Fact]
    public async Task DispatchAsync_WhenTheHandlerTakesAToken_PassesTheDispatchToken()
    {
        using CommandHost host = new(typeof(TokenCommand));
        using CancellationTokenSource source = new();

        await host.Dispatcher.DispatchAsync("token hello", source.Token);

        Assert.Equal(new object?[] { "hello", source.Token }, Assert.Single(host.Probe.Calls));
    }

    [Fact]
    public async Task DispatchAsync_WhenTheHandlerReturnsValueTask_AwaitsIt()
    {
        using CommandHost host = new(typeof(ValueTaskCommand));

        Assert.Null(await host.Dispatcher.DispatchAsync("value 5", Token));

        Assert.Equal(new object?[] { 5 }, Assert.Single(host.Probe.Calls));
    }

    [Theory]
    [InlineData("boom", "Boom")]
    [InlineData("crash", "Crash")]
    [InlineData("BOOM", "Boom")]
    public async Task DispatchAsync_WhenTheCommandThrows_LogsTheErrorAndReturnsTheFailure(string input, string message)
    {
        using CommandHost host = new(typeof(ThrowingCommand), typeof(SyncThrowingCommand));

        ConsoleCommandErrorEvent? failure = await host.Dispatcher.DispatchAsync(input, Token);

        Assert.NotNull(failure);
        Assert.Equal(input, failure.CommandName);
        Assert.Equal(message, Assert.IsType<InvalidOperationException>(failure.Exception).Message);

        LogEntry entry = Assert.Single(host.Logger.Entries);

        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal($"The {input} console command failed", entry.Message);
        Assert.Same(failure.Exception, entry.Exception);
    }

    [Fact]
    public async Task DispatchAsync_WhenTheHandlerReturnsNull_ReturnsTheFailure()
    {
        using CommandHost host = new(typeof(NullTaskCommand));

        ConsoleCommandErrorEvent? failure = await host.Dispatcher.DispatchAsync("hollow", Token);

        Assert.NotNull(failure);
        Assert.Equal("hollow", failure.CommandName);
        Assert.Equal($"{nameof(NullTaskCommand)}.ExecuteAsync returned null.", Assert.IsType<InvalidOperationException>(failure.Exception).Message);

        LogEntry entry = Assert.Single(host.Logger.Entries);

        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Same(failure.Exception, entry.Exception);
    }

    [Fact]
    public async Task DispatchAsync_WhenTheCommandCancelsItselfOutsideShutdown_ReturnsTheFailure()
    {
        using CommandHost host = new(typeof(SelfCancelingCommand));

        ConsoleCommandErrorEvent? failure = await host.Dispatcher.DispatchAsync("cancel", Token);

        Assert.NotNull(failure);
        Assert.IsType<OperationCanceledException>(failure.Exception);
        Assert.Equal(LogLevel.Error, Assert.Single(host.Logger.Entries).Level);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DispatchAsync_WhenTheCommandStopsBecauseOfShutdown_ThrowsCancellationWithoutLogging(bool linked)
    {
        using CommandHost host = new(typeof(WaitingCommand));
        using CancellationTokenSource shutdown = new();

        Task<ConsoleCommandErrorEvent?> dispatch = host.Dispatcher.DispatchAsync($"wait {linked}", shutdown.Token);

        await host.Probe.Started.WaitAsync(TimeSpan.FromSeconds(10), Token);
        await shutdown.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => dispatch.WaitAsync(TimeSpan.FromSeconds(10), Token));

        Assert.Empty(host.Logger.Entries);
    }

    [Fact]
    public async Task DispatchAsync_WhenCommandsRun_GivesEachItsOwnScopeAndDisposesIt()
    {
        using CommandHost host = new(typeof(ScopedCommand));

        await host.Dispatcher.DispatchAsync("scoped", Token);
        await host.Dispatcher.DispatchAsync("scoped", Token);

        ScopedDependency first = Assert.IsType<ScopedDependency>(host.Probe.Calls[0][0]);
        ScopedDependency second = Assert.IsType<ScopedDependency>(host.Probe.Calls[1][0]);

        Assert.NotSame(first, second);
        Assert.Equal(false, host.Probe.Calls[0][1]);
        Assert.True(first.IsDisposed);
        Assert.True(second.IsDisposed);
    }

    [Fact]
    public async Task DispatchAsync_WhenTheCommandCannotBeResolved_ReturnsTheFailure()
    {
        RecordingLogger<ConsoleCommandHandler> logger = new();
        await using ServiceProvider provider = new ServiceCollection().BuildServiceProvider();

        ConsoleCommandDispatcher dispatcher = new(logger, provider.GetRequiredService<IServiceScopeFactory>(), [CommandMetadata.Describe(typeof(ThrowingCommand))]);

        ConsoleCommandErrorEvent? failure = await dispatcher.DispatchAsync("boom", Token);

        Assert.NotNull(failure);
        Assert.IsType<InvalidOperationException>(failure.Exception);
        Assert.Equal(LogLevel.Error, Assert.Single(logger.Entries).Level);
    }

    [Fact]
    public async Task Constructor_WhenTwoTypesClaimOneName_WarnsAndKeepsTheFirst()
    {
        ConsoleCommandDescriptor echo = CommandMetadata.Describe(typeof(EchoCommand));
        ConsoleCommandDescriptor quote = CommandMetadata.Describe(typeof(QuotedEchoCommand)) with { Name = "ECHO" };
        using CommandHost host = new(echo, quote);

        ConsoleCommandDispatcher dispatcher = host.Dispatcher;

        LogEntry entry = Assert.Single(host.Logger.Entries);

        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal("ECHO is already registered by EchoCommand, so QuotedEchoCommand will never be invocable under that name", entry.Message);

        await dispatcher.DispatchAsync("echo \"a b\"", Token);

        Assert.Equal(new object?[] { "\"a", "b\"" }, Assert.Single(host.Probe.Calls));
    }

    [Fact]
    public void Constructor_WhenOneTypeIsRegisteredTwice_DoesNotWarn()
    {
        ConsoleCommandDescriptor echo = CommandMetadata.Describe(typeof(EchoCommand));
        using CommandHost host = new(echo, echo);

        _ = host.Dispatcher;

        Assert.Empty(host.Logger.Entries);
    }

    [Theory]
    [InlineData("unlock map 5")]
    [InlineData("UNLOCK MAP 5")]
    [InlineData("unlock Map 5")]
    [InlineData("unlock m 5")]
    [InlineData("unlock M 5")]
    [InlineData("  unlock \t map\t 5  ")]
    public async Task DispatchAsync_WhenTheNextWordIsASubCommandOrAliasInAnyCase_RunsItWithTheRemainingWords(string input)
    {
        using CommandHost host = new(typeof(UnlockCommand));

        Assert.Null(await host.Dispatcher.DispatchAsync(input, Token));

        Assert.Equal(new object?[] { "map", 5u }, Assert.Single(host.Probe.Calls));
        Assert.Empty(host.Logger.Entries);
    }

    [Theory]
    [InlineData("unlock all")]
    [InlineData("unlock ALL")]
    public async Task DispatchAsync_WhenExecuteAsyncCouldTakeTheSubCommandName_RunsTheSubCommand(string input)
    {
        using CommandHost host = new(typeof(UnlockCommand));

        await host.Dispatcher.DispatchAsync(input, Token);

        Assert.Equal(new object?[] { "all" }, Assert.Single(host.Probe.Calls));
    }

    [Theory]
    [InlineData("unlock", new string[0])]
    [InlineData("unlock   ", new string[0])]
    [InlineData("unlock 5 map", new[] { "5", "map" })]
    [InlineData("unlock maps 5", new[] { "maps", "5" })]
    [InlineData("unlock mx", new[] { "mx" })]
    public async Task DispatchAsync_WhenNoSubCommandMatchesTheNextWord_RunsExecuteAsyncWithAllWords(string input, string[] words)
    {
        using CommandHost host = new(typeof(UnlockCommand));

        Assert.Null(await host.Dispatcher.DispatchAsync(input, Token));

        object?[] expected = ["unlock", .. words];

        Assert.Equal(expected, Assert.Single(host.Probe.Calls));
        Assert.Empty(host.Logger.Entries);
    }

    [Theory]
    [InlineData("hero level 7")]
    [InlineData("hero L 7")]
    public async Task DispatchAsync_WhenTheSubCommandOverridesABaseSubCommand_RunsTheOverride(string input)
    {
        using CommandHost host = new(typeof(HeroCommand));

        Assert.Null(await host.Dispatcher.DispatchAsync(input, Token));

        Assert.Equal(new object?[] { "level", 7 }, Assert.Single(host.Probe.Calls));
        Assert.Empty(host.Logger.Entries);
    }

    [Theory]
    [InlineData("self self")]
    [InlineData("SELF Self")]
    public async Task DispatchAsync_WhenTheSubCommandIsNamedLikeItsCommand_RunsTheSubCommand(string input)
    {
        using CommandHost host = new(typeof(SelfNamedCommand));

        Assert.Null(await host.Dispatcher.DispatchAsync(input, Token));

        Assert.Equal(new object?[] { "self" }, Assert.Single(host.Probe.Calls));
    }

    [Fact]
    public async Task DispatchAsync_WhenTheSubCommandEndsInParams_CollectsTheRemainingWords()
    {
        using CommandHost host = new(typeof(ProfileCommand));

        await host.Dispatcher.DispatchAsync("profile tag x 1 2", Token);
        await host.Dispatcher.DispatchAsync("profile tag y", Token);

        Assert.Equal("x", host.Probe.Calls[0][1]);
        Assert.Equal([1, 2], Assert.IsType<int[]>(host.Probe.Calls[0][2]));
        Assert.Equal("y", host.Probe.Calls[1][1]);
        Assert.Empty(Assert.IsType<int[]>(host.Probe.Calls[1][2]));
        Assert.Empty(host.Logger.Entries);
    }

    [Theory]
    [InlineData("profile level 3", 3, 5)]
    [InlineData("profile level 3 7", 3, 7)]
    public async Task DispatchAsync_WhenTheSubCommandHasAnOptionalParameter_UsesItsDefaultWhenLeftOut(string input, int level, int bonus)
    {
        using CommandHost host = new(typeof(ProfileCommand));

        await host.Dispatcher.DispatchAsync(input, Token);

        Assert.Equal(new object?[] { "level", level, bonus }, Assert.Single(host.Probe.Calls));
    }

    [Fact]
    public async Task DispatchAsync_WhenTheSubCommandTakesAToken_PassesTheDispatchToken()
    {
        using CommandHost host = new(typeof(ProfileCommand));
        using CancellationTokenSource source = new();

        await host.Dispatcher.DispatchAsync("profile token hello", source.Token);

        Assert.Equal(new object?[] { "token", "hello", source.Token }, Assert.Single(host.Probe.Calls));
    }

    [Fact]
    public async Task DispatchAsync_WhenTheSubCommandIgnoresExtraArguments_RunsWithTheDeclaredOnes()
    {
        using CommandHost host = new(typeof(ProfileCommand));

        await host.Dispatcher.DispatchAsync("profile loose 4 extra more", Token);

        Assert.Equal(new object?[] { "loose", 4 }, Assert.Single(host.Probe.Calls));
        Assert.Empty(host.Logger.Entries);
    }

    [Fact]
    public async Task DispatchAsync_WhenOnlyTheCommandIgnoresExtraArguments_RejectsThemForTheSubCommand()
    {
        using CommandHost host = new(typeof(ProfileCommand));

        Assert.Null(await host.Dispatcher.DispatchAsync("profile exact 4 extra", Token));

        LogEntry entry = Assert.Single(host.Logger.Entries);

        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal("Invalid number of parameters on command profile exact. Expected 1, got 2", entry.Message);
        Assert.Empty(host.Probe.Calls);
    }

    [Theory]
    [InlineData("unlock map", "Invalid number of parameters on command unlock map. Expected 1, got 0")]
    [InlineData("unlock M 1 2", "Invalid number of parameters on command unlock map. Expected 1, got 2")]
    [InlineData("UNLOCK Map 1 2", "Invalid number of parameters on command unlock map. Expected 1, got 2")]
    [InlineData("profile tag", "Invalid number of parameters on command profile tag. Expected at least 1, got 0")]
    public async Task DispatchAsync_WhenTheSubCommandArgumentCountIsWrong_LogsTheSubCommandAndDoesNotConstructTheCommand(
        string input,
        string expected
    )
    {
        using CommandHost host = new(typeof(UnlockCommand), typeof(ProfileCommand));

        Assert.Null(await host.Dispatcher.DispatchAsync(input, Token));

        LogEntry entry = Assert.Single(host.Logger.Entries);

        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal(expected, entry.Message);
        Assert.Equal(0, host.Probe.Constructions);
    }

    [Theory]
    [InlineData($"unlock map {_secret}", "Cannot convert the value for parameter uid to type UInt32")]
    [InlineData("unlock map -1", "Cannot convert the value for parameter uid to type UInt32")]
    [InlineData($"profile tag x 1 {_secret}", "Cannot convert the value for parameter values to type Int32")]
    [InlineData($"profile paint {_secret}", "Invalid enum value for parameter color. Valid values are: Red, Green")]
    [InlineData($"unlock map 1 {_secret}", "Invalid number of parameters on command unlock map. Expected 1, got 2")]
    public async Task DispatchAsync_WhenASubCommandArgumentCannotBeBound_LogsTheParameterAndTypeButNotTheValue(string input, string expected)
    {
        using CommandHost host = new(typeof(UnlockCommand), typeof(ProfileCommand));

        Assert.Null(await host.Dispatcher.DispatchAsync(input, Token));

        LogEntry entry = Assert.Single(host.Logger.Entries);

        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal(expected, entry.Message);
        Assert.DoesNotContain(_secret, entry.Message);
        Assert.Equal(0, host.Probe.Constructions);
    }

    [Theory]
    [InlineData("profile paint green", Color.Green)]
    [InlineData("profile paint Red", Color.Red)]
    public async Task DispatchAsync_WhenTheSubCommandArgumentsBind_RunsItWithTheConvertedValues(string input, Color expected)
    {
        using CommandHost host = new(typeof(ProfileCommand));

        await host.Dispatcher.DispatchAsync(input, Token);

        Assert.Equal(new object?[] { "paint", expected }, Assert.Single(host.Probe.Calls));
    }

    [Fact]
    public async Task DispatchAsync_WhenTheSubCommandReturnsValueTask_AwaitsIt()
    {
        using CommandHost host = new(typeof(ProfileCommand));

        Assert.Null(await host.Dispatcher.DispatchAsync("profile value 5", Token));

        Assert.Equal(new object?[] { "value", 5 }, Assert.Single(host.Probe.Calls));
    }

    [Theory]
    [InlineData("say map \"a b\" c", new[] { "map", "a b", "c" })]
    [InlineData("say MAP \"\"", new[] { "map", "" })]
    [InlineData("say \"map\" x", new[] { "say", "map", "x" })]
    [InlineData("say \"a b\"", new[] { "say", "a b" })]
    public async Task DispatchAsync_WhenTheCommandUsesQuotes_MatchesOnlyAnUnquotedSubCommandName(string input, string[] expected)
    {
        using CommandHost host = new(typeof(SayCommand));

        await host.Dispatcher.DispatchAsync(input, Token);

        Assert.Equal(expected, Assert.Single(host.Probe.Calls).Cast<string>());
    }

    [Fact]
    public async Task DispatchAsync_WhenASubCommandQuoteIsNotClosed_LogsTheSubCommandAndDoesNotRunIt()
    {
        using CommandHost host = new(typeof(SayCommand));

        Assert.Null(await host.Dispatcher.DispatchAsync("say map \"a b", Token));

        LogEntry entry = Assert.Single(host.Logger.Entries);

        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal("Invalid arguments on command say map. Unterminated quoted argument.", entry.Message);
        Assert.Empty(host.Probe.Calls);
    }

    [Fact]
    public async Task DispatchAsync_WhenSubCommandsRun_GivesEachItsOwnScopeAndDisposesIt()
    {
        using CommandHost host = new(typeof(LedgerCommand));

        await host.Dispatcher.DispatchAsync("ledger show", Token);
        await host.Dispatcher.DispatchAsync("ledger show", Token);

        ScopedDependency first = Assert.IsType<ScopedDependency>(host.Probe.Calls[0][0]);
        ScopedDependency second = Assert.IsType<ScopedDependency>(host.Probe.Calls[1][0]);

        Assert.NotSame(first, second);
        Assert.Equal(false, host.Probe.Calls[0][1]);
        Assert.True(first.IsDisposed);
        Assert.True(second.IsDisposed);
    }

    [Theory]
    [InlineData("door")]
    [InlineData("DOOR")]
    [InlineData("  door \t ")]
    public async Task DispatchAsync_WhenACommandWithoutExecuteAsyncIsTypedAlone_LogsItsSubCommands(string input)
    {
        using CommandHost host = new(typeof(DoorCommand));

        Assert.Null(await host.Dispatcher.DispatchAsync(input, Token));

        IReadOnlyList<LogEntry> entries = host.Logger.Entries;

        Assert.All(entries, entry => Assert.Equal(LogLevel.Information, entry.Level));
        Assert.Equal(["Sub-commands of door:", "close", "open: Opens the door"], entries.Select(entry => entry.Message));
        Assert.Equal(0, host.Probe.Constructions);
    }

    [Theory]
    [InlineData("opn", "open")]
    [InlineData("OPN", "open")]
    [InlineData("clos", "close")]
    [InlineData("x", "o")]
    public async Task DispatchAsync_WhenAnUnknownSubCommandIsCloseToOne_LogsAWarningThatSuggestsIt(string word, string suggestion)
    {
        using CommandHost host = new(typeof(DoorCommand));

        Assert.Null(await host.Dispatcher.DispatchAsync($"door {word} {_secret}", Token));

        LogEntry entry = Assert.Single(host.Logger.Entries);

        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal($"{word} is not a sub-command of door. Did you mean {suggestion}?", entry.Message);
        Assert.DoesNotContain(_secret, entry.Message);
        Assert.Equal(0, host.Probe.Constructions);
    }

    [Theory]
    [InlineData("zzzz")]
    [InlineData("xy")]
    [InlineData("shut")]
    public async Task DispatchAsync_WhenAnUnknownSubCommandIsFarFromEveryOne_LogsAWarningWithoutASuggestion(string word)
    {
        using CommandHost host = new(typeof(DoorCommand));

        Assert.Null(await host.Dispatcher.DispatchAsync($"door {word} {_secret}", Token));

        LogEntry entry = Assert.Single(host.Logger.Entries);

        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal($"{word} is not a sub-command of door", entry.Message);
        Assert.DoesNotContain(_secret, entry.Message);
        Assert.Equal(0, host.Probe.Constructions);
    }

    [Theory]
    [InlineData(64, false)]
    [InlineData(65, true)]
    [InlineData(1_000_000, true)]
    public async Task DispatchAsync_WhenAnUnknownSubCommandIsLong_LogsAtMost64CharactersOfIt(int length, bool cut)
    {
        using CommandHost host = new(typeof(DoorCommand));
        string word = new('q', length);

        await host.Dispatcher.DispatchAsync($"door {word}", Token);

        string expectedWord = cut ? $"{new string('q', 64)}..." : word;

        Assert.Equal($"{expectedWord} is not a sub-command of door", Assert.Single(host.Logger.Entries).Message);
    }

    [Theory]
    [InlineData("vault break", "vault")]
    [InlineData("VAULT Break", "VAULT")]
    [InlineData("Vault b", "Vault")]
    public async Task DispatchAsync_WhenTheSubCommandThrows_LogsTheErrorAndReturnsTheFailureWithTheTypedName(string input, string commandName)
    {
        using CommandHost host = new(typeof(VaultCommand));

        ConsoleCommandErrorEvent? failure = await host.Dispatcher.DispatchAsync(input, Token);

        Assert.NotNull(failure);
        Assert.Equal(commandName, failure.CommandName);
        Assert.Equal("Broken", Assert.IsType<InvalidOperationException>(failure.Exception).Message);

        LogEntry entry = Assert.Single(host.Logger.Entries);

        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Equal($"The {commandName} console command failed", entry.Message);
        Assert.Same(failure.Exception, entry.Exception);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DispatchAsync_WhenTheSubCommandStopsBecauseOfShutdown_ThrowsCancellationWithoutLogging(bool linked)
    {
        using CommandHost host = new(typeof(VaultCommand));
        using CancellationTokenSource shutdown = new();

        Task<ConsoleCommandErrorEvent?> dispatch = host.Dispatcher.DispatchAsync($"vault wait {linked}", shutdown.Token);

        await host.Probe.Started.WaitAsync(TimeSpan.FromSeconds(10), Token);
        await shutdown.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => dispatch.WaitAsync(TimeSpan.FromSeconds(10), Token));

        Assert.Empty(host.Logger.Entries);
    }
}
