using System.Reflection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace AlmightyShogun.AspNet.Localization.Tests;

[Collection(nameof(MessageRootCollection))]
public sealed class JsonMessageProviderTests
{
    // A null character fails the root lookup, which both the watcher setup and the message load run.
    private const string _invalidRoot = "invalid\0root";

    private static readonly MethodInfo _onErrorMethod = typeof(FileSystemWatcher).GetMethod("OnError", BindingFlags.NonPublic | BindingFlags.Instance)!;

    private static readonly FieldInfo? _watchersField = typeof(JsonMessageProvider).GetField("_watchers", BindingFlags.NonPublic | BindingFlags.Instance);

    [Fact]
    public void GetMessages_WhenAFileHasNestedObjects_FlattensThemIntoKeysPrefixedWithTheFileName()
    {
        using MessageDirectory directory = new();

        directory.Write("en", "auth.json", """{ "failed": "Failed", "login": { "locked": { "until": "Locked until {0}" } } }""");

        using JsonMessageProvider provider = Provider(directory);

        Assert.Equal(
            new Dictionary<string, string> { ["auth.failed"] = "Failed", ["auth.login.locked.until"] = "Locked until {0}" },
            provider.GetMessages("en")
        );
    }

    [Theory]
    [InlineData("auth")]
    [InlineData("AUTH")]
    public void GetMessages_WhenATopLevelPropertyIsNamedLikeTheFile_CollapsesItIntoTheFileKey(string propertyName)
    {
        using MessageDirectory directory = new();

        directory.Write("en", "auth.json", $$"""{ "{{propertyName}}": "Required", "{{propertyName}}x": "Other" }""");

        using JsonMessageProvider provider = Provider(directory);

        IReadOnlyDictionary<string, string> messages = provider.GetMessages("en");

        Assert.Equal(("Required", "Other", 2), (messages["auth"], messages[$"auth.{propertyName}x"], messages.Count));
    }

    [Fact]
    public void GetMessages_WhenAPropertyNamedLikeTheFileIsNested_DoesNotCollapseIt()
    {
        using MessageDirectory directory = new();

        directory.Write("en", "auth.json", """{ "login": { "auth": "Nested" } }""");

        using JsonMessageProvider provider = Provider(directory);

        Assert.Equal(["auth.login.auth"], provider.GetMessages("en").Keys);
    }

    [Fact]
    public void GetMessages_WhenAKeyEndsWithDefault_RemovesThatSegment()
    {
        using MessageDirectory directory = new();

        directory.Write(
            "en",
            "auth.json",
            """{ "default": "Auth", "locked": { "Default": "Locked", "until": "Until {0}" }, "default.x": "Kept" }"""
        );

        using JsonMessageProvider provider = Provider(directory);

        Assert.Equal(
            new Dictionary<string, string>
            {
                ["auth"] = "Auth",
                ["auth.locked"] = "Locked",
                ["auth.locked.until"] = "Until {0}",
                ["auth.default.x"] = "Kept"
            },
            provider.GetMessages("en")
        );
    }

    [Fact]
    public void GetMessages_WhenAValueIsNotAStringOrObject_IgnoresIt()
    {
        using MessageDirectory directory = new();

        directory.Write("en", "app.json", """{ "number": 1, "flag": true, "list": ["a"], "none": null, "text": "Text" }""");

        using JsonMessageProvider provider = Provider(directory);

        Assert.Equal(["app.text"], provider.GetMessages("en").Keys);
    }

    [Theory]
    [InlineData("""["a", "b"]""")]
    [InlineData("\"text\"")]
    [InlineData("42")]
    public void GetMessages_WhenTheRootOfAFileIsNotAnObject_IgnoresThatFile(string content)
    {
        using MessageDirectory directory = new();

        directory.Write("en", "list.json", content);
        directory.Write("en", "app.json", """{ "text": "Text" }""");

        using JsonMessageProvider provider = Provider(directory);

        Assert.Equal(["app.text"], provider.GetMessages("en").Keys);
    }

    [Fact]
    public void GetMessages_WhenAFileIsMalformed_SkipsItWithAWarningAndLoadsTheOtherFiles()
    {
        using MessageDirectory directory = new();
        RecordingLogger<JsonMessageProvider> logger = new();

        string brokenFile = directory.Write("en", "broken.json", """{ "text": """);
        directory.Write("en", "app.json", """{ "text": "Text" }""");

        using JsonMessageProvider provider = Provider(directory, logger: logger);

        IReadOnlyDictionary<string, string> messages = provider.GetMessages("en");

        LogEntry entry = Assert.Single(logger.Entries);

        Assert.Equal(["app.text"], messages.Keys);
        Assert.Equal((LogLevel.Warning, $"Skipped unreadable message file {brokenFile}"), (entry.Level, entry.Message));
        Assert.IsAssignableFrom<System.Text.Json.JsonException>(entry.Exception);
    }

    [Fact]
    public void GetMessages_WhenADirectoryHoldsOtherFiles_LoadsOnlyTheJsonFiles()
    {
        using MessageDirectory directory = new();

        directory.Write("en", "app.json", """{ "text": "Text" }""");
        directory.Write("en", "notes.txt", """{ "text": "Not loaded" }""");
        directory.Write(Path.Combine("en", "nested"), "deep.json", """{ "text": "Not loaded" }""");

        using JsonMessageProvider provider = Provider(directory);

        Assert.Equal(["app.text"], provider.GetMessages("en").Keys);
    }

    [Fact]
    public void GetMessages_WhenLookingUpAKeyOrLanguage_IgnoresCase()
    {
        using MessageDirectory directory = new();

        directory.Write("nl-BE", "App.json", """{ "Greeting": "Hallo" }""");

        using JsonMessageProvider provider = Provider(directory);

        IReadOnlyDictionary<string, string> messages = provider.GetMessages("NL-be");

        Assert.Equal("Hallo", messages["app.greeting"]);
        Assert.Same(messages, provider.GetMessages("nl-BE"));
    }

    [Fact]
    public void GetMessages_WhenTwoFilesDefineTheSameKey_TheAlphabeticallyLaterFileWins()
    {
        using MessageDirectory directory = new();

        // "app.a.json" < "app.json" < "app.x.json"; each pair defines one key twice.
        directory.Write("en", "app.a.json", """{ "first": "From app.a.json" }""");
        directory.Write("en", "app.json", """{ "a": { "first": "From app.json" }, "x": { "last": "From app.json" } }""");
        directory.Write("en", "app.x.json", """{ "last": "From app.x.json" }""");

        using JsonMessageProvider provider = Provider(directory);

        IReadOnlyDictionary<string, string> messages = provider.GetMessages("en");

        Assert.Equal(("From app.json", "From app.x.json"), (messages["app.a.first"], messages["app.x.last"]));
    }

    [Fact]
    public void GetMessages_WhenSeveralRootsDefineAKey_TheFirstRootWinsAndTheOthersFillTheGaps()
    {
        using MessageDirectory directory = new();

        directory.Write("qx", "app.json", """{ "shared": "Content root" }""");

        string outputLanguageDirectory = Path.Combine(AppContext.BaseDirectory, "messages", "qx");

        // A run that was stopped before its cleanup can leave the directory behind.
        DeleteOutputMessages(outputLanguageDirectory);

        try
        {
            Directory.CreateDirectory(outputLanguageDirectory);
            File.WriteAllText(Path.Combine(outputLanguageDirectory, "app.json"), """{ "shared": "Output", "extra": "Output only" }""");

            using JsonMessageProvider provider = Provider(directory);

            IReadOnlyDictionary<string, string> messages = provider.GetMessages("qx");

            Assert.Equal(("Content root", "Output only"), (messages["app.shared"], messages["app.extra"]));
        }
        finally
        {
            DeleteOutputMessages(outputLanguageDirectory);
        }
    }

    [Theory]
    [InlineData("../en")]
    [InlineData("en/../en")]
    [InlineData("*")]
    [InlineData("")]
    public void GetMessages_WhenTheLanguageTagIsMalformed_ReturnsNothingAndLogsAWarning(string language)
    {
        using MessageDirectory directory = new();
        RecordingLogger<JsonMessageProvider> logger = new();

        directory.Write("en", "app.json", """{ "text": "Text" }""");

        using JsonMessageProvider provider = Provider(directory, logger: logger);

        IReadOnlyDictionary<string, string> messages = provider.GetMessages(language);

        Assert.Empty(messages);
        Assert.Equal($"Ignored malformed language tag {language}", Assert.Single(logger.Entries).Message);
    }

    [Fact]
    public void GetMessages_WhenTheLanguageHasNoMessages_ReturnsAnEmptyDictionary()
    {
        using MessageDirectory directory = new();

        directory.Write("en", "app.json", """{ "text": "Text" }""");
        directory.Write("fr", "app.json", "{}");

        using JsonMessageProvider provider = Provider(directory);

        Assert.Equal((0, 0), (provider.GetMessages("fr").Count, provider.GetMessages("de").Count));
    }

    [Fact]
    public void GetMessages_WhenALanguageWasMissing_DoesNotSearchForItAgain()
    {
        using MessageDirectory directory = new();

        using JsonMessageProvider provider = Provider(directory);

        Assert.Empty(provider.GetMessages("fr"));

        directory.Write("fr", "app.json", """{ "text": "Texte" }""");

        Assert.Empty(provider.GetMessages("FR"));
    }

    [Fact]
    public void GetMessages_WhenMessagesWereLoadedAndAutomaticReloadIsOff_KeepsServingThemAfterAChange()
    {
        using MessageDirectory directory = new();

        string filePath = directory.Write("en", "app.json", """{ "text": "Old" }""");

        using JsonMessageProvider provider = Provider(directory);

        IReadOnlyDictionary<string, string> messages = provider.GetMessages("en");

        File.WriteAllText(filePath, """{ "text": "New" }""");

        Assert.Same(messages, provider.GetMessages("en"));
        Assert.Equal("Old", provider.GetMessages("en")["app.text"]);
        Assert.Empty(Watchers(provider));
    }

    [Fact]
    public async Task GetMessages_WhenAutomaticReloadIsOnAndAFileChanges_ServesTheNewMessages()
    {
        using MessageDirectory directory = new();

        string filePath = directory.Write("en", "app.json", """{ "text": "Old" }""");

        using JsonMessageProvider provider = Provider(directory, true);

        Assert.Equal("Old", provider.GetMessages("en")["app.text"]);

        File.WriteAllText(filePath, """{ "text": "New" }""");

        bool reloaded = await Eventually.Holds(
            () => provider.GetMessages("en").GetValueOrDefault("app.text") is "New",
            () => File.WriteAllText(filePath, """{ "text": "New" }""")
        );

        Assert.True(reloaded, "The changed message file was not reloaded.");
    }

    [Fact]
    public async Task GetMessages_WhenAutomaticReloadIsOnAndALanguageDirectoryIsAdded_ServesItsMessages()
    {
        using MessageDirectory directory = new();

        directory.Write("en", "app.json", """{ "text": "Text" }""");

        using JsonMessageProvider provider = Provider(directory, true);

        Assert.Empty(provider.GetMessages("fr"));

        directory.Write("fr", "app.json", """{ "text": "Texte" }""");

        bool loaded = await Eventually.Holds(
            () => provider.GetMessages("fr").Count is 1,
            () => directory.Write("fr", "app.json", """{ "text": "Texte" }""")
        );

        Assert.True(loaded, "The added language directory was not loaded.");
    }

    [Fact]
    public async Task GetMessages_WhenAutomaticReloadIsOnAndAFileIsDeleted_StopsServingItsMessages()
    {
        using MessageDirectory directory = new();

        directory.Write("en", "app.json", """{ "text": "Text" }""");
        string filePath = directory.Write("en", "extra.json", """{ "text": "Extra" }""");

        using JsonMessageProvider provider = Provider(directory, true);

        Assert.Equal("Extra", provider.GetMessages("en")["extra.text"]);

        File.Delete(filePath);

        // Repeating the delete means creating the file first, which raises an event of its own, so it is not retried.
        bool reloaded = await Eventually.Holds(() => !provider.GetMessages("en").ContainsKey("extra.text"));

        Assert.True(reloaded, "The messages of the deleted message file were still served.");
    }

    [Fact]
    public async Task GetMessages_WhenAutomaticReloadIsOnAndAFileIsRenamedIntoPlace_ServesItsMessages()
    {
        using MessageDirectory directory = new();

        directory.Write("en", "app.json", """{ "text": "Text" }""");
        string temporaryPath = directory.Write("en", "extra.tmp", """{ "text": "Extra" }""");
        string filePath = Path.ChangeExtension(temporaryPath, ".json");

        using JsonMessageProvider provider = Provider(directory, true);

        Assert.False(provider.GetMessages("en").ContainsKey("extra.text"));

        File.Move(temporaryPath, filePath);

        // Moving the file back and forth also raises Changed, which would hide a missed rename, so it is not retried.
        bool reloaded = await Eventually.Holds(() => provider.GetMessages("en").GetValueOrDefault("extra.text") is "Extra");

        Assert.True(reloaded, "The message file renamed into place was not loaded.");
    }

    [Fact]
    public void GetMessages_WhenAutomaticReloadIsOnAndTheMessagesDirectoryIsCreatedLater_DoesNotWatchIt()
    {
        using MessageDirectory directory = new();

        using JsonMessageProvider provider = Provider(directory, true);

        Assert.Empty(provider.GetMessages("en"));

        directory.Write("en", "app.json", """{ "text": "Text" }""");

        Assert.Empty(Watchers(provider));
        Assert.Empty(provider.GetMessages("en"));
    }

    [Fact]
    public void GetMessages_WhenAWatcherReportsAnError_LogsAWarningAndReloadsTheMessages()
    {
        using MessageDirectory directory = new();
        RecordingLogger<JsonMessageProvider> logger = new();

        string filePath = directory.Write("en", "app.json", """{ "text": "Old" }""");

        using JsonMessageProvider provider = Provider(directory, true, logger);

        Assert.Equal("Old", provider.GetMessages("en")["app.text"]);

        FileSystemWatcher watcher = Assert.Single(Watchers(provider));

        // Without events only the error can invalidate the cache.
        watcher.EnableRaisingEvents = false;
        File.WriteAllText(filePath, """{ "text": "New" }""");

        Assert.Equal("Old", provider.GetMessages("en")["app.text"]);

        IOException error = new("Too many changes at once.");

        _onErrorMethod.Invoke(watcher, [new ErrorEventArgs(error)]);

        LogEntry entry = Assert.Single(logger.Entries);

        Assert.Equal("New", provider.GetMessages("en")["app.text"]);
        Assert.Equal((LogLevel.Warning, "Message file watcher encountered an error", error), (entry.Level, entry.Message, entry.Exception));
    }

    [Fact]
    public void GetMessages_WhenWatcherSetupFails_LogsAWarningAndServesTheCachedMessages()
    {
        using MessageDirectory directory = new();
        FakeTimeProvider time = new();
        RecordingLogger<JsonMessageProvider> logger = new();
        TestWebHostEnvironment environment = new() { ContentRootPath = _invalidRoot };

        directory.Write("en", "app.json", """{ "text": "Text" }""");

        using JsonMessageProvider provider = Provider(environment, true, logger, time);

        // The invalid root fails the load as well, so this lookup throws; no root fails the watcher setup alone.
        Assert.Throws<ArgumentException>(() => provider.GetMessages("en"));

        environment.ContentRootPath = directory.Root;

        Assert.Equal("Text", provider.GetMessages("en")["app.text"]);

        environment.ContentRootPath = _invalidRoot;
        time.Advance(TimeSpan.FromMinutes(1));

        // Only the retried setup reads the invalid root: the messages come from the cache.
        Assert.Equal("Text", provider.GetMessages("en")["app.text"]);
        Assert.Empty(Watchers(provider));
        Assert.Equal(2, logger.Entries.Count);
        Assert.All(logger.Entries, entry =>
        {
            Assert.Equal(LogLevel.Warning, entry.Level);
            Assert.Equal("Could not watch the message files; automatic reload is retried after 00:01:00", entry.Message);
            Assert.IsType<ArgumentException>(entry.Exception);
        });
    }

    [Fact]
    public void GetMessages_WhenWatcherSetupFailedLessThanAMinuteAgo_DoesNotRetryIt()
    {
        using MessageDirectory directory = new();
        FakeTimeProvider time = new();
        RecordingLogger<JsonMessageProvider> logger = new();
        TestWebHostEnvironment environment = new() { ContentRootPath = _invalidRoot };

        directory.Write("en", "app.json", """{ "text": "Text" }""");

        using JsonMessageProvider provider = Provider(environment, true, logger, time);

        Assert.Throws<ArgumentException>(() => provider.GetMessages("en"));

        environment.ContentRootPath = directory.Root;
        time.Advance(TimeSpan.FromSeconds(59));

        Assert.Equal("Text", provider.GetMessages("en")["app.text"]);
        Assert.Empty(Watchers(provider));
        Assert.Single(logger.Entries);
    }

    [Fact]
    public void GetMessages_WhenTheSystemClockMovesBackAfterAFailedWatcherSetup_RetriesItAfterAMinute()
    {
        using MessageDirectory directory = new();
        ManualTimeProvider time = new();
        TestWebHostEnvironment environment = new() { ContentRootPath = _invalidRoot };

        directory.Write("en", "app.json", """{ "text": "Text" }""");

        using JsonMessageProvider provider = Provider(environment, true, timeProvider: time);

        Assert.Throws<ArgumentException>(() => provider.GetMessages("en"));

        environment.ContentRootPath = directory.Root;
        time.UtcNow -= TimeSpan.FromHours(1);
        time.Elapsed += TimeSpan.FromMinutes(1);

        Assert.Equal("Text", provider.GetMessages("en")["app.text"]);
        Assert.True(Watchers(provider).Count is 1, "Setting the system clock back delayed the watcher setup retry.");
    }

    [Fact]
    public async Task GetMessages_WhenWatcherSetupFailedAMinuteAgo_RetriesItAndReloadsChanges()
    {
        using MessageDirectory directory = new();
        FakeTimeProvider time = new();
        TestWebHostEnvironment environment = new() { ContentRootPath = _invalidRoot };

        string filePath = directory.Write("en", "app.json", """{ "text": "Old" }""");

        using JsonMessageProvider provider = Provider(environment, true, timeProvider: time);

        Assert.Throws<ArgumentException>(() => provider.GetMessages("en"));

        environment.ContentRootPath = directory.Root;
        time.Advance(TimeSpan.FromMinutes(1));

        Assert.Equal("Old", provider.GetMessages("en")["app.text"]);
        Assert.Single(Watchers(provider));

        File.WriteAllText(filePath, """{ "text": "New" }""");

        bool reloaded = await Eventually.Holds(
            () => provider.GetMessages("en").GetValueOrDefault("app.text") is "New",
            () => File.WriteAllText(filePath, """{ "text": "New" }""")
        );

        Assert.True(reloaded, "The watcher was not set up again after the retry interval.");
    }

    [Fact]
    public void Dispose_WhenCalled_StopsTheWatchersAndKeepsServingMessages()
    {
        using MessageDirectory directory = new();

        directory.Write("en", "app.json", """{ "text": "Text" }""");

        JsonMessageProvider provider = Provider(directory, true);

        provider.GetMessages("en");

        FileSystemWatcher watcher = Assert.Single(Watchers(provider));

        provider.Dispose();

        Assert.Empty(Watchers(provider));
        Assert.False(watcher.EnableRaisingEvents);
        Assert.Equal(("Text", 0), (provider.GetMessages("en")["app.text"], provider.GetMessages("fr").Count));
    }

    [Fact]
    public void Dispose_WhenCalledBeforeTheFirstLookup_PreventsWatching()
    {
        using MessageDirectory directory = new();

        directory.Write("en", "app.json", """{ "text": "Text" }""");

        JsonMessageProvider provider = Provider(directory, true);

        provider.Dispose();

        Assert.Equal("Text", provider.GetMessages("en")["app.text"]);
        Assert.Empty(Watchers(provider));
    }

    private static JsonMessageProvider Provider(
        MessageDirectory directory,
        bool automaticReload = false,
        RecordingLogger<JsonMessageProvider>? logger = null
    )
    {
        return Provider(new TestWebHostEnvironment { ContentRootPath = directory.Root }, automaticReload, logger);
    }

    private static JsonMessageProvider Provider(
        TestWebHostEnvironment environment,
        bool automaticReload,
        RecordingLogger<JsonMessageProvider>? logger = null,
        TimeProvider? timeProvider = null
    )
    {
        IOptions<LocalizationOptions> options = Options.Create(new LocalizationOptions { AutomaticReload = automaticReload });

        return new JsonMessageProvider(
            options,
            logger ?? new RecordingLogger<JsonMessageProvider>(),
            timeProvider ?? TimeProvider.System,
            environment
        );
    }

    private static List<FileSystemWatcher> Watchers(JsonMessageProvider provider)
    {
        FieldInfo field = _watchersField
            ?? throw new InvalidOperationException("JsonMessageProvider has no private instance field _watchers; update the tests to its new name.");

        return (List<FileSystemWatcher>)field.GetValue(provider)!;
    }

    private static void DeleteOutputMessages(string languageDirectory)
    {
        if (Directory.Exists(languageDirectory))
        {
            Directory.Delete(languageDirectory, true);
        }

        string messagesDirectory = Path.GetDirectoryName(languageDirectory)!;

        if (Directory.Exists(messagesDirectory) && !Directory.EnumerateFileSystemEntries(messagesDirectory).Any())
        {
            Directory.Delete(messagesDirectory);
        }
    }
}
