using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AlmightyShogun.AspNet.Localization.Tests;

public sealed class JsonMessageResolverTests
{
    [Fact]
    public void Resolve_WhenNoLanguageHasMessages_TriesEachLanguageAndItsShorterFormsThenTheDefaultOnce()
    {
        FakeMessageProvider messages = new();

        Resolver(messages, new FixedLanguageProvider("nl-BE", "fr")).Resolve("app.greeting");

        Assert.Equal(["nl-BE", "nl", "fr", "en"], messages.RequestedLanguages);
    }

    [Fact]
    public void Resolve_WhenATagHasSeveralSubtags_ShortensItOneSubtagAtATime()
    {
        FakeMessageProvider messages = new();

        Resolver(messages, new FixedLanguageProvider("zh-Hant-TW")).Resolve("app.greeting");

        Assert.Equal(["zh-Hant-TW", "zh-Hant", "zh", "en"], messages.RequestedLanguages);
    }

    [Fact]
    public void Resolve_WhenACandidateRepeats_TriesItOnceIgnoringCase()
    {
        FakeMessageProvider messages = new();

        Resolver(messages, new FixedLanguageProvider("nl-BE", "NL", "nl-be", "EN"), "en").Resolve("app.greeting");

        Assert.Equal(["nl-BE", "nl", "EN"], messages.RequestedLanguages);
    }

    [Fact]
    public void Resolve_WhenACandidateHasMessages_StopsAtTheFirstOne()
    {
        FakeMessageProvider messages = new FakeMessageProvider()
            .With("nl", new Dictionary<string, string> { ["app.greeting"] = "Hallo" })
            .With("fr", new Dictionary<string, string> { ["app.greeting"] = "Bonjour" });

        string message = Resolver(messages, new FixedLanguageProvider("nl-BE", "fr")).Resolve("app.greeting");

        Assert.Equal("Hallo", message);
        Assert.Equal(["nl-BE", "nl"], messages.RequestedLanguages);
    }

    [Fact]
    public void Resolve_WhenOnlyTheDefaultLanguageHasMessages_UsesIt()
    {
        FakeMessageProvider messages = new FakeMessageProvider()
            .With("en", new Dictionary<string, string> { ["app.greeting"] = "Hello" });

        string message = Resolver(messages, new FixedLanguageProvider("nl", "fr")).Resolve("app.greeting");

        Assert.Equal("Hello", message);
    }

    [Fact]
    public void Resolve_WhenTheWinningLanguageLacksTheKey_ReturnsTheKeyWithoutTryingTheNextLanguage()
    {
        RecordingLogger<JsonMessageResolver> logger = new();
        FakeMessageProvider messages = new FakeMessageProvider()
            .With("nl", new Dictionary<string, string> { ["app.greeting"] = "Hallo" })
            .With("en", new Dictionary<string, string> { ["app.farewell"] = "Goodbye" });

        string message = Resolver(messages, new FixedLanguageProvider("nl"), logger: logger).Resolve("app.farewell");

        LogEntry entry = Assert.Single(logger.Entries);

        Assert.Equal("app.farewell", message);
        Assert.Equal((LogLevel.Warning, "No message found for key app.farewell in nl"), (entry.Level, entry.Message));
    }

    [Fact]
    public void Resolve_WhenNoLanguageHasMessages_ReturnsTheKeyAndLogsTheDefaultLanguage()
    {
        RecordingLogger<JsonMessageResolver> logger = new();

        string message = Resolver(new FakeMessageProvider(), new FixedLanguageProvider("nl"), "de", logger).Resolve("app.greeting");

        Assert.Equal("app.greeting", message);
        Assert.Equal("No message found for key app.greeting in de", Assert.Single(logger.Entries).Message);
    }

    [Fact]
    public void Resolve_WhenGivenParameters_FormatsTheMessageInTheCultureOfTheResolvedLanguage()
    {
        FakeMessageProvider messages = new FakeMessageProvider()
            .With("nl", new Dictionary<string, string> { ["app.total"] = "Totaal {0:N2} voor {1}" });

        string message = Resolver(messages, new FixedLanguageProvider("nl")).Resolve("app.total", [1234.5m, "Ann"]);

        Assert.Equal("Totaal 1.234,50 voor Ann", message);
    }

    [Fact]
    public void Resolve_WhenTheLanguageHasNoCulture_FormatsWithTheInvariantCulture()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;
        FakeMessageProvider messages = new FakeMessageProvider()
            .With("qx", new Dictionary<string, string> { ["app.total"] = "Total {0:N2}" });

        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("nl-NL");

            string message = Resolver(messages, new FixedLanguageProvider("qx")).Resolve("app.total", [1234.5m]);

            Assert.Equal("Total 1,234.50", message);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Resolve_WhenFormattingFails_ReturnsTheUnformattedMessageAndLogsAWarning()
    {
        RecordingLogger<JsonMessageResolver> logger = new();
        FakeMessageProvider messages = new FakeMessageProvider()
            .With("en", new Dictionary<string, string> { ["app.order"] = "Order {1} of {0" });

        string message = Resolver(messages, new FixedLanguageProvider("en"), logger: logger).Resolve("app.order", [7]);

        LogEntry entry = Assert.Single(logger.Entries);

        Assert.Equal("Order {1} of {0", message);
        Assert.Equal((LogLevel.Warning, "Failed to format template \"Order {1} of {0\""), (entry.Level, entry.Message));
    }

    [Fact]
    public void Resolve_WhenGivenNoParameters_ReturnsTheMessageUnformatted()
    {
        FakeMessageProvider messages = new FakeMessageProvider()
            .With("en", new Dictionary<string, string> { ["app.braces"] = "Use {0} as a placeholder" });

        IMessageResolver resolver = Resolver(messages, new FixedLanguageProvider("en"));

        Assert.Equal("Use {0} as a placeholder", resolver.Resolve("app.braces"));
        Assert.Equal("Use {0} as a placeholder", resolver.Resolve("app.braces", []));
    }

    [Fact]
    public void Resolve_WhenTheKeyDiffersInCase_UsesTheMessagesOfTheProvider()
    {
        FakeMessageProvider messages = new FakeMessageProvider()
            .With("en", new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["app.greeting"] = "Hello" });

        string message = Resolver(messages, new FixedLanguageProvider("en")).Resolve("APP.Greeting");

        Assert.Equal("Hello", message);
    }

    [Fact]
    public void ResolveLanguage_WhenACandidateHasMessages_ReturnsThatCandidate()
    {
        FakeMessageProvider messages = new FakeMessageProvider()
            .With("nl", new Dictionary<string, string> { ["app.greeting"] = "Hallo" });

        string language = Resolver(messages, new FixedLanguageProvider("nl-BE", "fr")).ResolveLanguage();

        Assert.Equal("nl", language);
    }

    [Fact]
    public void ResolveLanguage_WhenNoCandidateHasMessages_ReturnsTheDefaultLanguage()
    {
        FakeMessageProvider messages = new();

        string language = Resolver(messages, new FixedLanguageProvider("nl-BE", "fr"), "de").ResolveLanguage();

        Assert.Equal("de", language);
        Assert.Equal(["nl-BE", "nl", "fr", "de"], messages.RequestedLanguages);
    }

    [Fact]
    public void ResolveLanguage_WhenTheDefaultLanguageWasAlreadyACandidate_DoesNotRequestItAgain()
    {
        FakeMessageProvider messages = new();

        string language = Resolver(messages, new FixedLanguageProvider("NL"), "nl").ResolveLanguage();

        Assert.Equal("nl", language);
        Assert.Equal(["NL"], messages.RequestedLanguages);
    }

    private static JsonMessageResolver Resolver(
        FakeMessageProvider messages,
        ILanguageProvider languages,
        string defaultLanguage = "en",
        RecordingLogger<JsonMessageResolver>? logger = null
    )
    {
        IOptions<LocalizationOptions> options = Options.Create(new LocalizationOptions { DefaultLanguage = defaultLanguage });

        return new JsonMessageResolver(messages, languages, options, logger ?? new RecordingLogger<JsonMessageResolver>());
    }
}
