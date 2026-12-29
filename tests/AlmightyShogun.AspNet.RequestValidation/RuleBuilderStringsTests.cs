namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class RuleBuilderStringsTests
{
    [Theory]
    [InlineData("abc")]
    [InlineData("Ünïcödé")]
    [InlineData("日本語")]
    public async Task Alpha_WhenTheTextHasOnlyLetters_Passes(string value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.Alpha()));
    }

    [Theory]
    [InlineData("abc1")]
    [InlineData("a b")]
    [InlineData("a-b")]
    public async Task Alpha_WhenTheTextHasAnotherCharacter_FailsWithTheAlphaKey(string value)
    {
        Assert.Equal("validation.alpha", await ErrorAsync(value, rule => rule.Alpha()));
    }

    [Theory]
    [InlineData("abc123")]
    [InlineData("Ü9")]
    public async Task AlphaNumeric_WhenTheTextHasOnlyLettersAndDigits_Passes(string value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.AlphaNumeric()));
    }

    [Theory]
    [InlineData("abc-1")]
    [InlineData("abc 1")]
    [InlineData("abc_1")]
    public async Task AlphaNumeric_WhenTheTextHasAnotherCharacter_FailsWithTheAlphaNumKey(string value)
    {
        Assert.Equal("validation.alpha.num", await ErrorAsync(value, rule => rule.AlphaNumeric()));
    }

    [Theory]
    [InlineData("my-slug_1")]
    [InlineData("Ünï-cödé")]
    [InlineData("abc")]
    public async Task AlphaDash_WhenTheTextHasOnlyLettersDigitsDashesAndUnderscores_Passes(string value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.AlphaDash()));
    }

    [Theory]
    [InlineData("my slug")]
    [InlineData("my.slug")]
    [InlineData("my/slug")]
    public async Task AlphaDash_WhenTheTextHasAnotherCharacter_FailsWithTheAlphaDashKey(string value)
    {
        Assert.Equal("validation.alpha.dash", await ErrorAsync(value, rule => rule.AlphaDash()));
    }

    [Theory]
    [InlineData("Hello, World! ~1")]
    [InlineData("\u007f")]
    [InlineData("line\r\n")]
    [InlineData("   ")]
    public async Task Ascii_WhenTheTextHasOnlyAsciiCharacters_Passes(string value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.Ascii()));
    }

    [Theory]
    [InlineData("héllo")]
    [InlineData("日本")]
    [InlineData("\u0080")]
    public async Task Ascii_WhenTheTextHasANonAsciiCharacter_FailsWithTheAsciiKey(string value)
    {
        Assert.Equal("validation.ascii", await ErrorAsync(value, rule => rule.Ascii()));
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("abc-1")]
    [InlineData("ünï")]
    [InlineData("abc\r\n")]
    [InlineData("\u24D0")]
    [InlineData("\u2170")]
    [InlineData("\U00010428")]
    public async Task Lowercase_WhenTheTextIsLowercase_Passes(string value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.Lowercase()));
    }

    [Theory]
    [InlineData("Abc")]
    [InlineData("abÜ")]
    [InlineData("123")]
    [InlineData("-_")]
    [InlineData("\u24B6")]
    [InlineData("\u2160")]
    [InlineData("a\U00010400")]
    public async Task Lowercase_WhenTheTextHasAnUppercaseOrNoCasedCharacter_FailsWithTheLowercaseKey(string value)
    {
        Assert.Equal("validation.lowercase", await ErrorAsync(value, rule => rule.Lowercase()));
    }

    [Theory]
    [InlineData("ABC")]
    [InlineData("ABC-1")]
    [InlineData("ÜNÏ")]
    [InlineData("ABC\r\n")]
    [InlineData("\u24B6")]
    [InlineData("\u2160")]
    [InlineData("\U00010400")]
    public async Task Uppercase_WhenTheTextIsUppercase_Passes(string value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.Uppercase()));
    }

    [Theory]
    [InlineData("ABc")]
    [InlineData("ABü")]
    [InlineData("123")]
    [InlineData("-_")]
    [InlineData("\u24D0")]
    [InlineData("\u2170")]
    public async Task Uppercase_WhenTheTextHasALowercaseOrNoCasedCharacter_FailsWithTheUppercaseKey(string value)
    {
        Assert.Equal("validation.uppercase", await ErrorAsync(value, rule => rule.Uppercase()));
    }

    [Theory]
    [InlineData("ORD-1")]
    [InlineData("INV-2")]
    public async Task StartsWith_WhenTheTextStartsWithAPrefix_Passes(string value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.StartsWith("ORD-", "INV-")));
    }

    [Theory]
    [InlineData("ord-1")]
    [InlineData("X-ORD-1")]
    [InlineData("ORD")]
    public async Task StartsWith_WhenTheTextStartsWithNoPrefix_FailsWithThePrefixes(string value)
    {
        Assert.Equal("validation.starts-with(ORD-, INV-)", await ErrorAsync(value, rule => rule.StartsWith("ORD-", "INV-")));
    }

    [Theory]
    [InlineData("photo.jpg")]
    [InlineData("photo.png")]
    public async Task EndsWith_WhenTheTextEndsWithASuffix_Passes(string value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.EndsWith(".jpg", ".png")));
    }

    [Theory]
    [InlineData("photo.JPG")]
    [InlineData("photo.jpg.exe")]
    [InlineData("photo.gif")]
    public async Task EndsWith_WhenTheTextEndsWithNoSuffix_FailsWithTheSuffixes(string value)
    {
        Assert.Equal("validation.ends-with(.jpg, .png)", await ErrorAsync(value, rule => rule.EndsWith(".jpg", ".png")));
    }

    [Theory]
    [InlineData("site-admin")]
    [InlineData("the editor role")]
    public async Task Contains_WhenTheTextContainsAValue_Passes(string value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.Contains("admin", "editor")));
    }

    [Theory]
    [InlineData("ADMIN")]
    [InlineData("user")]
    public async Task Contains_WhenTheTextContainsNoValue_FailsWithTheValues(string value)
    {
        Assert.Equal("validation.contains(admin, editor)", await ErrorAsync(value, rule => rule.Contains("admin", "editor")));
    }

    [Fact]
    public async Task Contains_WhenACollectionElementEqualsAValue_Passes()
    {
        Assert.Null(await ErrorAsync(new List<string> { "user", "editor" }, rule => rule.Contains("admin", "editor")));
    }

    [Fact]
    public async Task Contains_WhenACollectionElementOnlyContainsAValue_FailsWithTheValues()
    {
        string? error = await ErrorAsync(new List<string> { "administrator", "Admin" }, rule => rule.Contains("admin", "editor"));

        Assert.Equal("validation.contains(admin, editor)", error);
    }

    [Fact]
    public async Task Contains_WhenANumberElementWritesAValue_Passes()
    {
        Assert.Null(await ErrorAsync(new[] { 7, 123 }, rule => rule.Contains("123")));
    }

    [Theory]
    [InlineData("john")]
    [InlineData("Admin-john")]
    [InlineData("john-admin")]
    public async Task DoesNotStartWith_WhenTheTextStartsWithNoPrefix_Passes(string value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.DoesNotStartWith("admin", "system")));
    }

    [Theory]
    [InlineData("admin-john")]
    [InlineData("system")]
    public async Task DoesNotStartWith_WhenTheTextStartsWithAPrefix_FailsWithThePrefixes(string value)
    {
        string? error = await ErrorAsync(value, rule => rule.DoesNotStartWith("admin", "system"));

        Assert.Equal("validation.does-not.start-with(admin, system)", error);
    }

    [Theory]
    [InlineData("report.txt")]
    [InlineData("report.TMP")]
    [InlineData("report.tmp.txt")]
    public async Task DoesNotEndWith_WhenTheTextEndsWithNoSuffix_Passes(string value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.DoesNotEndWith(".tmp", ".bak")));
    }

    [Theory]
    [InlineData("report.tmp")]
    [InlineData("report.bak")]
    public async Task DoesNotEndWith_WhenTheTextEndsWithASuffix_FailsWithTheSuffixes(string value)
    {
        Assert.Equal("validation.does-not.end-with(.tmp, .bak)", await ErrorAsync(value, rule => rule.DoesNotEndWith(".tmp", ".bak")));
    }

    [Theory]
    [InlineData("John")]
    [InlineData("PASSWORD")]
    public async Task DoesNotContain_WhenTheTextContainsNoValue_Passes(string value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.DoesNotContain("password", "secret")));
    }

    [Theory]
    [InlineData("my password")]
    [InlineData("topsecret")]
    public async Task DoesNotContain_WhenTheTextContainsAValue_FailsWithTheValues(string value)
    {
        string? error = await ErrorAsync(value, rule => rule.DoesNotContain("password", "secret"));

        Assert.Equal("validation.does-not.contain(password, secret)", error);
    }

    [Fact]
    public async Task DoesNotContain_WhenNoCollectionElementEqualsAValue_Passes()
    {
        Assert.Null(await ErrorAsync(new List<string> { "passwords", "Secret" }, rule => rule.DoesNotContain("password", "secret")));
    }

    [Fact]
    public async Task DoesNotContain_WhenACollectionElementEqualsAValue_FailsWithTheValues()
    {
        string? error = await ErrorAsync(new List<string> { "public", "secret" }, rule => rule.DoesNotContain("password", "secret"));

        Assert.Equal("validation.does-not.contain(password, secret)", error);
    }

    [Theory]
    [InlineData("Alpha")]
    [InlineData("AlphaNumeric")]
    [InlineData("AlphaDash")]
    public async Task LetterRules_WhenALetterIsOutsideTheBasicPlane_Pass(string ruleName)
    {
        Assert.Null(await ErrorAsync("\U0001D400", RuleNamed(ruleName)));
        Assert.Null(await ErrorAsync("a\U00020000b", RuleNamed(ruleName)));
    }

    [Theory]
    [InlineData("\uD835")]
    [InlineData("a\uDC00")]
    public async Task Alpha_WhenTheTextHasALoneSurrogate_FailsWithTheAlphaKey(string value)
    {
        Assert.Equal("validation.alpha", await ErrorAsync(value, rule => rule.Alpha()));
    }

    [Theory]
    [InlineData("\u01C5")]
    [InlineData("\u01C5a")]
    public async Task CaseRules_WhenTheTextHasATitlecaseLetter_FailBoth(string value)
    {
        Assert.Equal("validation.lowercase", await ErrorAsync(value, rule => rule.Lowercase()));
        Assert.Equal("validation.uppercase", await ErrorAsync(value, rule => rule.Uppercase()));
    }

    [Theory]
    [InlineData("Alpha", "abc", "validation.alpha")]
    [InlineData("AlphaNumeric", "abc1", "validation.alpha.num")]
    [InlineData("AlphaDash", "a-b_c", "validation.alpha.dash")]
    public async Task CharacterRules_WhenAValidTextEndsWithANewline_FailWithTheirKey(string ruleName, string value, string expected)
    {
        Assert.Null(await ErrorAsync(value, RuleNamed(ruleName)));
        Assert.Equal(expected, await ErrorAsync(value + "\n", RuleNamed(ruleName)));
        Assert.Equal(expected, await ErrorAsync(value + "\r\n", RuleNamed(ruleName)));
    }

    [Theory]
    [InlineData("Alpha", "validation.alpha")]
    [InlineData("AlphaNumeric", "validation.alpha.num")]
    [InlineData("AlphaDash", "validation.alpha.dash")]
    [InlineData("Lowercase", "validation.lowercase")]
    [InlineData("Uppercase", "validation.uppercase")]
    public async Task CharacterRules_WhenTheTextIsOnlyWhitespace_FailWithTheirKey(string ruleName, string expected)
    {
        Assert.Equal(expected, await ErrorAsync("   ", RuleNamed(ruleName)));
    }

    [Theory]
    [InlineData("Alpha")]
    [InlineData("AlphaNumeric")]
    [InlineData("AlphaDash")]
    [InlineData("Ascii")]
    [InlineData("Lowercase")]
    [InlineData("Uppercase")]
    [InlineData("StartsWith")]
    [InlineData("EndsWith")]
    [InlineData("Contains")]
    [InlineData("DoesNotStartWith")]
    [InlineData("DoesNotEndWith")]
    [InlineData("DoesNotContain")]
    public async Task StringRules_WhenTheValueIsNull_Pass(string ruleName)
    {
        Assert.Null(await ErrorAsync(null, RuleNamed(ruleName)));
    }

    [Theory]
    [InlineData("Alpha")]
    [InlineData("AlphaNumeric")]
    [InlineData("AlphaDash")]
    [InlineData("Ascii")]
    [InlineData("Lowercase")]
    [InlineData("Uppercase")]
    [InlineData("StartsWith")]
    [InlineData("EndsWith")]
    [InlineData("Contains")]
    [InlineData("DoesNotStartWith")]
    [InlineData("DoesNotEndWith")]
    [InlineData("DoesNotContain")]
    public async Task StringRules_WhenTheValueIsEmpty_Pass(string ruleName)
    {
        Assert.Null(await ErrorAsync("", RuleNamed(ruleName)));
        Assert.Null(await ErrorAsync(new List<string>(), RuleNamed(ruleName)));
    }

    [Theory]
    [InlineData("Alpha", "validation.alpha")]
    [InlineData("AlphaNumeric", "validation.alpha.num")]
    [InlineData("AlphaDash", "validation.alpha.dash")]
    [InlineData("Ascii", "validation.ascii")]
    [InlineData("Lowercase", "validation.lowercase")]
    [InlineData("Uppercase", "validation.uppercase")]
    [InlineData("StartsWith", "validation.starts-with(a, b)")]
    [InlineData("EndsWith", "validation.ends-with(a, b)")]
    [InlineData("Contains", "validation.contains(a, b)")]
    [InlineData("DoesNotStartWith", "validation.does-not.start-with(a, b)")]
    [InlineData("DoesNotEndWith", "validation.does-not.end-with(a, b)")]
    [InlineData("DoesNotContain", "validation.does-not.contain(a, b)")]
    public async Task StringRules_WhenTheValueIsANumber_FailWithTheirKey(string ruleName, string expected)
    {
        Assert.Equal(expected, await ErrorAsync(5, RuleNamed(ruleName)));
    }

    [Theory]
    [InlineData("Alpha", "a", "validation.alpha")]
    [InlineData("Ascii", "a", "validation.ascii")]
    [InlineData("StartsWith", "a", "validation.starts-with(a, b)")]
    [InlineData("EndsWith", "a", "validation.ends-with(a, b)")]
    [InlineData("DoesNotStartWith", "z", "validation.does-not.start-with(a, b)")]
    [InlineData("DoesNotEndWith", "z", "validation.does-not.end-with(a, b)")]
    public async Task TextOnlyRules_WhenTheValueIsACollection_FailWithTheirKey(string ruleName, string element, string expected)
    {
        Assert.Equal(expected, await ErrorAsync(new List<string> { element }, RuleNamed(ruleName)));
    }

    [Theory]
    [InlineData("StartsWith")]
    [InlineData("EndsWith")]
    [InlineData("Contains")]
    [InlineData("DoesNotStartWith")]
    [InlineData("DoesNotEndWith")]
    [InlineData("DoesNotContain")]
    public async Task MatchRules_WhenGivenNoValues_ThrowArgumentOutOfRangeException(string ruleName)
    {
        Action<RuleBuilder<Field<object>, object?>> rules = ruleName switch
        {
            "StartsWith" => rule => rule.StartsWith(),
            "EndsWith" => rule => rule.EndsWith(),
            "Contains" => rule => rule.Contains(),
            "DoesNotStartWith" => rule => rule.DoesNotStartWith(),
            "DoesNotEndWith" => rule => rule.DoesNotEndWith(),
            _ => rule => rule.DoesNotContain()
        };

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => ErrorAsync("text", rules));
    }

    [Theory]
    [InlineData("abc", null)]
    [InlineData("abc1", "validation.alpha")]
    public async Task AlphaAttribute_WhenValidated_ReportsLikeTheFluentRule(string value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new StringsAttributeRequest { Alpha = value }, "alpha"));
    }

    [Theory]
    [InlineData("abc123", null)]
    [InlineData("abc-1", "validation.alpha.num")]
    public async Task AlphaNumericAttribute_WhenValidated_ReportsLikeTheFluentRule(string value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new StringsAttributeRequest { AlphaNumeric = value }, "alphaNumeric"));
    }

    [Theory]
    [InlineData("my-slug_1", null)]
    [InlineData("my slug", "validation.alpha.dash")]
    public async Task AlphaDashAttribute_WhenValidated_ReportsLikeTheFluentRule(string value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new StringsAttributeRequest { AlphaDash = value }, "alphaDash"));
    }

    [Theory]
    [InlineData("Hello!", null)]
    [InlineData("héllo", "validation.ascii")]
    public async Task AsciiAttribute_WhenValidated_ReportsLikeTheFluentRule(string value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new StringsAttributeRequest { Ascii = value }, "ascii"));
    }

    [Theory]
    [InlineData("abc-1", null)]
    [InlineData("Abc", "validation.lowercase")]
    [InlineData("123", "validation.lowercase")]
    public async Task LowercaseAttribute_WhenValidated_ReportsLikeTheFluentRule(string value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new StringsAttributeRequest { Lowercase = value }, "lowercase"));
    }

    [Theory]
    [InlineData("ABC-1", null)]
    [InlineData("ABc", "validation.uppercase")]
    [InlineData("123", "validation.uppercase")]
    public async Task UppercaseAttribute_WhenValidated_ReportsLikeTheFluentRule(string value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new StringsAttributeRequest { Uppercase = value }, "uppercase"));
    }

    [Theory]
    [InlineData("INV-2", null)]
    [InlineData("ord-1", "validation.starts-with(ORD-, INV-)")]
    public async Task StartsWithAttribute_WhenValidated_ReportsLikeTheFluentRule(string value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new StringsAttributeRequest { StartsWith = value }, "startsWith"));
    }

    [Theory]
    [InlineData("photo.png", null)]
    [InlineData("photo.gif", "validation.ends-with(.jpg, .png)")]
    public async Task EndsWithAttribute_WhenValidated_ReportsLikeTheFluentRule(string value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new StringsAttributeRequest { EndsWith = value }, "endsWith"));
    }

    [Theory]
    [InlineData("site-admin", null)]
    [InlineData("user", "validation.contains(admin, editor)")]
    public async Task ContainsAttribute_WhenValidated_ReportsLikeTheFluentRule(string value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new StringsAttributeRequest { Contains = value }, "contains"));
    }

    [Theory]
    [InlineData("editor", null)]
    [InlineData("administrator", "validation.contains(admin, editor)")]
    public async Task ContainsAttribute_WhenTheValueIsACollection_ReportsLikeTheFluentRule(string role, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new StringsAttributeRequest { Roles = ["user", role] }, "roles"));
    }

    [Theory]
    [InlineData("john", null)]
    [InlineData("system-john", "validation.does-not.start-with(admin, system)")]
    public async Task DoesNotStartWithAttribute_WhenValidated_ReportsLikeTheFluentRule(string value, string? expected)
    {
        StringsAttributeRequest request = new() { DoesNotStartWith = value };

        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(request, "doesNotStartWith"));
    }

    [Theory]
    [InlineData("report.txt", null)]
    [InlineData("report.bak", "validation.does-not.end-with(.tmp, .bak)")]
    public async Task DoesNotEndWithAttribute_WhenValidated_ReportsLikeTheFluentRule(string value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new StringsAttributeRequest { DoesNotEndWith = value }, "doesNotEndWith"));
    }

    [Theory]
    [InlineData("John", null)]
    [InlineData("topsecret", "validation.does-not.contain(password, secret)")]
    public async Task DoesNotContainAttribute_WhenValidated_ReportsLikeTheFluentRule(string value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new StringsAttributeRequest { DoesNotContain = value }, "doesNotContain"));
    }

    [Theory]
    [InlineData("passwords", null)]
    [InlineData("secret", "validation.does-not.contain(password, secret)")]
    public async Task DoesNotContainAttribute_WhenTheValueIsACollection_ReportsLikeTheFluentRule(string tag, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new StringsAttributeRequest { Tags = ["public", tag] }, "tags"));
    }

    [Fact]
    public async Task StringAttributes_WhenEveryValueIsNull_Pass()
    {
        Assert.Empty(await RuleHarness.ErrorsAsync(new StringsAttributeRequest()));
    }

    [Fact]
    public async Task StartsWithAttribute_WhenGivenNoValues_ThrowsOnTheFirstValidation()
    {
        StringsEmptyMatchRequest request = new() { Value = "a" };

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => RuleHarness.ErrorsAsync(request));
    }

    [Fact]
    public async Task DoesNotContainAttribute_WhenGivenNoValues_ThrowsOnTheFirstValidation()
    {
        StringsEmptyDoesNotRequest request = new() { Value = "a" };

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => RuleHarness.ErrorsAsync(request));
    }

    private static Task<string?> ErrorAsync(object? value, Action<RuleBuilder<Field<object>, object?>> rules)
        => RuleHarness.ErrorAsync(new Field<object> { Value = value }, request => request.Value, rules);

    private static Action<RuleBuilder<Field<object>, object?>> RuleNamed(string ruleName) => ruleName switch
    {
        "Alpha" => rule => rule.Alpha(),
        "AlphaNumeric" => rule => rule.AlphaNumeric(),
        "AlphaDash" => rule => rule.AlphaDash(),
        "Ascii" => rule => rule.Ascii(),
        "Lowercase" => rule => rule.Lowercase(),
        "Uppercase" => rule => rule.Uppercase(),
        "StartsWith" => rule => rule.StartsWith("a", "b"),
        "EndsWith" => rule => rule.EndsWith("a", "b"),
        "Contains" => rule => rule.Contains("a", "b"),
        "DoesNotStartWith" => rule => rule.DoesNotStartWith("a", "b"),
        "DoesNotEndWith" => rule => rule.DoesNotEndWith("a", "b"),
        "DoesNotContain" => rule => rule.DoesNotContain("a", "b"),
        _ => throw new ArgumentOutOfRangeException(nameof(ruleName), ruleName, "Unknown rule.")
    };
}
