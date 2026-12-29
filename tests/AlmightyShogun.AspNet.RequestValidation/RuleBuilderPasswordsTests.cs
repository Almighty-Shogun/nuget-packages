namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class RuleBuilderPasswordsTests
{
    [Theory]
    [InlineData("1234!", "validation.password.letters")]
    [InlineData("abcd1!", "validation.password.mixed")]
    [InlineData("Abcd!", "validation.password.numbers")]
    [InlineData("Abcd1", "validation.password.symbols")]
    [InlineData("Abcd1!", null)]
    public async Task Password_WhenAllRequirementsApply_ReportsTheFirstMissingOne(string value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.ErrorAsync(
            new Field<string> { Value = value },
            request => request.Value,
            rule => rule.Password()
        ));
    }

    [Theory]
    [InlineData(false, true, true, true, "abcd1!", "validation.password.mixed")]
    [InlineData(false, false, true, true, "1234!", null)]
    [InlineData(true, false, true, true, "abcd1!", null)]
    [InlineData(true, true, false, true, "Abcd!", null)]
    [InlineData(true, true, true, false, "Abcd1", null)]
    [InlineData(false, false, true, false, "abcd", "validation.password.numbers")]
    [InlineData(false, false, false, false, "", null)]
    [InlineData(false, false, false, false, " ", null)]
    public async Task Password_WhenARequirementIsTurnedOff_SkipsIt(
        bool letters,
        bool mixed,
        bool numbers,
        bool symbols,
        string value,
        string? expected
    )
    {
        string? error = await RuleHarness.ErrorAsync(
            new Field<string> { Value = value },
            request => request.Value,
            rule => rule.Password(letters, mixed, numbers, symbols)
        );

        Assert.Equal(expected, error);
    }

    [Fact]
    public void Password_WhenCombinedWithASingleRequirementRule_ChecksThatRequirementOnce()
    {
        PropertyRule<Field<string>, string?> propertyRule = new(request => request.Value);

        new RuleBuilder<Field<string>, string?>(propertyRule)
            .Password()
            .PasswordNumbers()
            .PasswordSymbols();

        ValidationRuleMerger.Merge<Field<string>>([propertyRule]);

        Assert.Equal(4, propertyRule.Rules.Count);
    }

    [Theory]
    [InlineData("a1")]
    [InlineData("é1")]
    [InlineData("Z")]
    public async Task PasswordLetters_WhenValueHasALetter_Passes(string value)
    {
        Assert.Null(await RuleHarness.ErrorAsync(
            new Field<string> { Value = value },
            request => request.Value,
            rule => rule.PasswordLetters()
        ));
    }

    [Theory]
    [InlineData("1234")]
    [InlineData("!@#$")]
    public async Task PasswordLetters_WhenValueHasNoLetter_FailsWithLetters(string value)
    {
        string? error = await RuleHarness.ErrorAsync(
            new Field<string> { Value = value },
            request => request.Value,
            rule => rule.PasswordLetters()
        );

        Assert.Equal("validation.password.letters", error);
    }

    [Theory]
    [InlineData("aB")]
    [InlineData("éÉ1")]
    public async Task PasswordMixed_WhenValueHasBothCases_Passes(string value)
    {
        Assert.Null(await RuleHarness.ErrorAsync(
            new Field<string> { Value = value },
            request => request.Value,
            rule => rule.PasswordMixed()
        ));
    }

    [Theory]
    [InlineData("abc1")]
    [InlineData("ABC1")]
    [InlineData("1234")]
    public async Task PasswordMixed_WhenValueMissesACase_FailsWithMixed(string value)
    {
        Assert.Equal(
            "validation.password.mixed",
            await RuleHarness.ErrorAsync(new Field<string> { Value = value }, request => request.Value, rule => rule.PasswordMixed())
        );
    }

    [Theory]
    [InlineData("abc1")]
    [InlineData("٣abc")]
    public async Task PasswordNumbers_WhenValueHasADigit_Passes(string value)
    {
        Assert.Null(await RuleHarness.ErrorAsync(
            new Field<string> { Value = value },
            request => request.Value,
            rule => rule.PasswordNumbers()
        ));
    }

    [Theory]
    [InlineData("abcd")]
    [InlineData("Ab!½")]
    public async Task PasswordNumbers_WhenValueHasNoDigit_FailsWithNumbers(string value)
    {
        Assert.Equal(
            "validation.password.numbers",
            await RuleHarness.ErrorAsync(new Field<string> { Value = value }, request => request.Value, rule => rule.PasswordNumbers())
        );
    }

    [Theory]
    [InlineData("abc!")]
    [InlineData("abc-")]
    [InlineData("abc+")]
    [InlineData("abc€")]
    public async Task PasswordSymbols_WhenValueHasAPunctuationOrSymbol_Passes(string value)
    {
        Assert.Null(await RuleHarness.ErrorAsync(
            new Field<string> { Value = value },
            request => request.Value,
            rule => rule.PasswordSymbols()
        ));
    }

    [Theory]
    [InlineData("abc1")]
    [InlineData("abc def")]
    public async Task PasswordSymbols_WhenValueHasNoPunctuationOrSymbol_FailsWithSymbols(string value)
    {
        Assert.Equal(
            "validation.password.symbols",
            await RuleHarness.ErrorAsync(new Field<string> { Value = value }, request => request.Value, rule => rule.PasswordSymbols())
        );
    }

    [Fact]
    public async Task PasswordSecure_WhenValueMeetsEveryRequirement_Passes()
    {
        Assert.Null(await RuleHarness.ErrorAsync(
            new Field<string> { Value = "Abcd1!" },
            request => request.Value,
            rule => rule.PasswordSecure()
        ));
    }

    [Theory]
    [InlineData("1234!")]
    [InlineData("abcd1!")]
    [InlineData("Abcd!")]
    [InlineData("Abcd1")]
    public async Task PasswordSecure_WhenValueMissesARequirement_FailsWithSecure(string value)
    {
        Assert.Equal(
            "validation.password.secure",
            await RuleHarness.ErrorAsync(new Field<string> { Value = value }, request => request.Value, rule => rule.PasswordSecure())
        );
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task PasswordRules_WhenValueIsEmpty_Pass(string? value)
    {
        Field<string> request = new() { Value = value };

        Assert.Null(await RuleHarness.ErrorAsync(request, request => request.Value, rule => rule.Password().PasswordSecure()));
    }

    [Fact]
    public async Task PasswordRules_WhenValueIsNotAString_Fail()
    {
        Field<int> request = new() { Value = 1234 };

        Assert.Equal("validation.password.letters", await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.Password()
        ));
        Assert.Equal("validation.password.numbers", await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.PasswordNumbers()
        ));
        Assert.Equal("validation.password.secure", await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.PasswordSecure()
        ));
    }

    [Theory]
    [InlineData("1234!", "validation.password.letters")]
    [InlineData("abcd1!", "validation.password.mixed")]
    [InlineData("Abcd!", "validation.password.numbers")]
    [InlineData("Abcd1", "validation.password.symbols")]
    [InlineData("Abcd1!", null)]
    public async Task PasswordAttribute_WhenAllRequirementsApply_MatchesFluentRule(string value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new PasswordRequest { Full = value }, "full"));
    }

    [Theory]
    [InlineData("pin", "1234", null)]
    [InlineData("pin", "abcd", "validation.password.numbers")]
    [InlineData("noSymbols", "Abcd1", null)]
    [InlineData("noSymbols", "abcd1", "validation.password.mixed")]
    public async Task PasswordAttribute_WhenARequirementIsTurnedOff_SkipsIt(string field, string value, string? expected)
    {
        PasswordRequest request = field is "pin" ? new PasswordRequest { Pin = value } : new PasswordRequest { NoSymbols = value };

        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(request, field));
    }

    [Fact]
    public async Task PasswordAttribute_WhenValueIsEmpty_Passes()
    {
        Assert.Empty(await RuleHarness.ErrorsAsync(new PasswordRequest()));
    }

    [Fact]
    public async Task PasswordRequirementAttributes_WhenRequirementIsMet_MatchesFluentRules()
    {
        PasswordRequest request = new() { Letters = "a1", Mixed = "aB", Numbers = "a1", Symbols = "a!", Secure = "Abcd1!" };

        Assert.Empty(await RuleHarness.ErrorsAsync(request));
    }

    [Fact]
    public async Task PasswordRequirementAttributes_WhenRequirementIsMissed_MatchesFluentRules()
    {
        PasswordRequest request = new() { Letters = "1234", Mixed = "abc", Numbers = "abc", Symbols = "abc1", Secure = "Abcd1" };

        Assert.Equal(
            new Dictionary<string, string?>
            {
                ["letters"] = "validation.password.letters",
                ["mixed"] = "validation.password.mixed",
                ["numbers"] = "validation.password.numbers",
                ["symbols"] = "validation.password.symbols",
                ["secure"] = "validation.password.secure"
            },
            await RuleHarness.ErrorsAsync(request)
        );
    }
}
