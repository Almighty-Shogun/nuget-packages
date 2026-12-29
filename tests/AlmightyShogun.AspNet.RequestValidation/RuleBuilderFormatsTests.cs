namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class RuleBuilderFormatsTests
{
    [Theory]
    [InlineData("user@example.com")]
    [InlineData("first.last+tag@sub.example.org")]
    public async Task Email_WhenTheTextIsAnEmailAddress_Passes(string value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.Email()));
    }

    [Theory]
    [InlineData("user")]
    [InlineData("user@")]
    [InlineData("@example.com")]
    [InlineData("a@b@example.com")]
    public async Task Email_WhenTheTextIsNoEmailAddress_FailsWithTheEmailKey(string value)
    {
        Assert.Equal("validation.email", await ErrorAsync(value, rule => rule.Email()));
    }

    [Theory]
    [InlineData("#abc")]
    [InlineData("#ABCD")]
    [InlineData("#a1B2c3")]
    [InlineData("#a1b2c3d4")]
    public async Task HexColor_WhenTheTextIsAHexColor_Passes(string value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.HexColor()));
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("a1b2c3")]
    [InlineData("#ab")]
    [InlineData("#abcde")]
    [InlineData("#a1b2c3d")]
    [InlineData("#a1b2c3d4e")]
    [InlineData("#ggg")]
    [InlineData("#abc\n")]
    public async Task HexColor_WhenTheTextIsNoHexColor_FailsWithTheHexColorKey(string value)
    {
        Assert.Equal("validation.hex-color", await ErrorAsync(value, rule => rule.HexColor()));
    }

    [Theory]
    [InlineData("6f9619ff-8b86-d011-b42d-00cf4fc964ff")]
    [InlineData("6F9619FF-8B86-D011-B42D-00CF4FC964FF")]
    [InlineData("{6f9619ff-8b86-d011-b42d-00cf4fc964ff}")]
    [InlineData("6f9619ff8b86d011b42d00cf4fc964ff")]
    public async Task Uuid_WhenGuidTryParseAcceptsTheText_Passes(string value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.Uuid()));
    }

    [Theory]
    [InlineData("not-a-uuid")]
    [InlineData("6f9619ff-8b86-d011-b42d-00cf4fc964f")]
    [InlineData("6f9619ff-8b86-d011-b42d-00cf4fc964fg")]
    public async Task Uuid_WhenGuidTryParseRefusesTheText_FailsWithTheUuidKey(string value)
    {
        Assert.Equal("validation.uuid", await ErrorAsync(value, rule => rule.Uuid()));
    }

    [Fact]
    public async Task Uuid_WhenTheValueIsAGuid_FailsBecauseItIsNoString()
    {
        Assert.Equal("validation.uuid", await ErrorAsync(Guid.NewGuid(), rule => rule.Uuid()));
    }

    [Theory]
    [InlineData("01ARZ3NDEKTSV4RRFFQ69G5FAV")]
    [InlineData("01arz3ndektsv4rrffq69g5fav")]
    [InlineData("7ZZZZZZZZZZZZZZZZZZZZZZZZZ")]
    public async Task Ulid_WhenTheTextIsAUlid_Passes(string value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.Ulid()));
    }

    [Theory]
    [InlineData("8ZZZZZZZZZZZZZZZZZZZZZZZZZ")]
    [InlineData("01ARZ3NDEKTSV4RRFFQ69G5FA")]
    [InlineData("01ARZ3NDEKTSV4RRFFQ69G5FAVX")]
    [InlineData("01ARZ3NDEKTSV4RRFFQ69G5FAI")]
    [InlineData("01ARZ3NDEKTSV4RRFFQ69G5FAL")]
    [InlineData("01ARZ3NDEKTSV4RRFFQ69G5FAO")]
    [InlineData("01ARZ3NDEKTSV4RRFFQ69G5FAU")]
    [InlineData("01ARZ3NDEKTSV4RRFFQ69G5FA-")]
    [InlineData("01ARZ3NDEKTSV4RRFFQ69G5FAV\n")]
    public async Task Ulid_WhenTheTextIsNoUlid_FailsWithTheUlidKey(string value)
    {
        Assert.Equal("validation.ulid", await ErrorAsync(value, rule => rule.Ulid()));
    }

    [Theory]
    [InlineData("192.168.0.1")]
    [InlineData("::1")]
    [InlineData("2001:db8::1")]
    public async Task Ip_WhenTheTextIsAnIpAddress_Passes(string value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.Ip()));
    }

    [Theory]
    [InlineData("256.1.1.1")]
    [InlineData("localhost")]
    [InlineData("2001:db8::g")]
    [InlineData(" 192.168.0.1")]
    public async Task Ip_WhenTheTextIsNoIpAddress_FailsWithTheIpKey(string value)
    {
        Assert.Equal("validation.ip", await ErrorAsync(value, rule => rule.Ip()));
    }

    [Theory]
    [InlineData("192.168.0.1")]
    [InlineData("0.0.0.0")]
    [InlineData("255.255.255.255")]
    public async Task Ipv4_WhenTheTextIsAnIpv4Address_Passes(string value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.Ipv4()));
    }

    [Theory]
    [InlineData("::1")]
    [InlineData("::ffff:192.0.2.1")]
    [InlineData("256.0.0.1")]
    [InlineData("localhost")]
    public async Task Ipv4_WhenTheTextIsNoIpv4Address_FailsWithTheIpv4Key(string value)
    {
        Assert.Equal("validation.ip.ipv4", await ErrorAsync(value, rule => rule.Ipv4()));
    }

    [Theory]
    [InlineData("::1")]
    [InlineData("2001:db8::1")]
    [InlineData("::ffff:192.0.2.1")]
    public async Task Ipv6_WhenTheTextIsAnIpv6Address_Passes(string value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.Ipv6()));
    }

    [Theory]
    [InlineData("192.168.0.1")]
    [InlineData("2001:db8::g")]
    [InlineData("localhost")]
    public async Task Ipv6_WhenTheTextIsNoIpv6Address_FailsWithTheIpv6Key(string value)
    {
        Assert.Equal("validation.ip.ipv6", await ErrorAsync(value, rule => rule.Ipv6()));
    }

    [Theory]
    [InlineData("00:1A:2B:3C:4D:5E")]
    [InlineData("00-1a-2b-3c-4d-5e")]
    [InlineData("001A2B3C4D5E")]
    public async Task MacAddress_WhenTheTextIsAMacAddress_Passes(string value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.MacAddress()));
    }

    [Theory]
    [InlineData("00:1A-2B:3C:4D:5E")]
    [InlineData("00:1A:2B:3C:4D")]
    [InlineData("00:1A:2B:3C:4D:5E:6F")]
    [InlineData("0:1A:2B:3C:4D:5E")]
    [InlineData("00.1A.2B.3C.4D.5E")]
    [InlineData("001A2B3C4D5")]
    [InlineData("00:1A:2B:3C:4D:5G")]
    [InlineData("00:1A:2B:3C:4D:5E\n")]
    public async Task MacAddress_WhenTheTextIsNoMacAddress_FailsWithTheMacAddressKey(string value)
    {
        Assert.Equal("validation.mac-address", await ErrorAsync(value, rule => rule.MacAddress()));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("[1, 2]")]
    [InlineData("{\"a\": {\"b\": [true, null]}}")]
    [InlineData("\"text\"")]
    [InlineData("42")]
    [InlineData("null")]
    [InlineData("{}\n")]
    [InlineData(" [1]\r\n")]
    public async Task Json_WhenTheTextParsesAsJson_Passes(string value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.Json()));
    }

    [Theory]
    [InlineData("{")]
    [InlineData("{'a': 1}")]
    [InlineData("[1, 2,]")]
    [InlineData("text")]
    [InlineData(" ")]
    public async Task Json_WhenTheTextDoesNotParseAsJson_FailsWithTheJsonKey(string value)
    {
        Assert.Equal("validation.json", await ErrorAsync(value, rule => rule.Json()));
    }

    [Theory]
    [InlineData("http://example.com")]
    [InlineData("https://example.com/path?query=1#part")]
    [InlineData("HTTPS://EXAMPLE.COM")]
    public async Task Url_WhenTheTextIsAnAbsoluteHttpUrl_Passes(string value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.Url()));
    }

    [Theory]
    [InlineData("ftp://example.com")]
    [InlineData("mailto:user@example.com")]
    [InlineData("example.com")]
    [InlineData("/relative/path")]
    [InlineData("http://")]
    public async Task Url_WhenTheTextIsNoAbsoluteHttpUrl_FailsWithTheUrlKey(string value)
    {
        Assert.Equal("validation.url", await ErrorAsync(value, rule => rule.Url()));
    }

    [Theory]
    [InlineData("UTC")]
    [InlineData("Europe/Amsterdam")]
    public async Task Timezone_WhenTheHostKnowsTheIdentifier_Passes(string value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.Timezone()));
    }

    [Theory]
    [InlineData("Mars/Olympus_Mons")]
    [InlineData("UTC+01:00")]
    [InlineData("../../Windows/win.ini")]
    public async Task Timezone_WhenTheHostDoesNotKnowTheIdentifier_FailsWithTheTimezoneKey(string value)
    {
        Assert.Equal("validation.timezone", await ErrorAsync(value, rule => rule.Timezone()));
    }

    [Theory]
    [InlineData("Email")]
    [InlineData("HexColor")]
    [InlineData("Uuid")]
    [InlineData("Ulid")]
    [InlineData("Ip")]
    [InlineData("Ipv4")]
    [InlineData("Ipv6")]
    [InlineData("MacAddress")]
    [InlineData("Json")]
    [InlineData("Url")]
    [InlineData("Timezone")]
    public async Task FormatRules_WhenTheValueIsNullOrEmpty_Pass(string ruleName)
    {
        Assert.Null(await ErrorAsync(null, RuleNamed(ruleName)));
        Assert.Null(await ErrorAsync("", RuleNamed(ruleName)));
    }

    [Theory]
    [InlineData("Email", "validation.email")]
    [InlineData("HexColor", "validation.hex-color")]
    [InlineData("Uuid", "validation.uuid")]
    [InlineData("Ulid", "validation.ulid")]
    [InlineData("Ip", "validation.ip")]
    [InlineData("Ipv4", "validation.ip.ipv4")]
    [InlineData("Ipv6", "validation.ip.ipv6")]
    [InlineData("MacAddress", "validation.mac-address")]
    [InlineData("Json", "validation.json")]
    [InlineData("Url", "validation.url")]
    [InlineData("Timezone", "validation.timezone")]
    public async Task FormatRules_WhenTheValueIsNoString_FailWithTheirKey(string ruleName, string expected)
    {
        Assert.Equal(expected, await ErrorAsync(42, RuleNamed(ruleName)));
    }

    [Theory]
    [InlineData("Email", "user@example.com", "validation.email")]
    [InlineData("HexColor", "#abc", "validation.hex-color")]
    [InlineData("Ulid", "01ARZ3NDEKTSV4RRFFQ69G5FAV", "validation.ulid")]
    [InlineData("Ip", "192.168.0.1", "validation.ip")]
    [InlineData("Ip", "::1", "validation.ip")]
    [InlineData("Ipv4", "192.168.0.1", "validation.ip.ipv4")]
    [InlineData("Ipv6", "::1", "validation.ip.ipv6")]
    [InlineData("MacAddress", "00:1A:2B:3C:4D:5E", "validation.mac-address")]
    [InlineData("Timezone", "UTC", "validation.timezone")]
    public async Task FormatRules_WhenAValidTextEndsWithANewline_FailWithTheirKey(string ruleName, string value, string expected)
    {
        Assert.Null(await ErrorAsync(value, RuleNamed(ruleName)));
        Assert.Equal(expected, await ErrorAsync(value + "\n", RuleNamed(ruleName)));
        Assert.Equal(expected, await ErrorAsync(value + "\r\n", RuleNamed(ruleName)));
    }

    [Theory]
    [InlineData("Email", "validation.email")]
    [InlineData("HexColor", "validation.hex-color")]
    [InlineData("Uuid", "validation.uuid")]
    [InlineData("Ulid", "validation.ulid")]
    [InlineData("Ip", "validation.ip")]
    [InlineData("Ipv4", "validation.ip.ipv4")]
    [InlineData("Ipv6", "validation.ip.ipv6")]
    [InlineData("MacAddress", "validation.mac-address")]
    [InlineData("Json", "validation.json")]
    [InlineData("Url", "validation.url")]
    [InlineData("Timezone", "validation.timezone")]
    public async Task FormatRules_WhenTheTextIsOnlyWhitespace_FailWithTheirKey(string ruleName, string expected)
    {
        Assert.Equal(expected, await ErrorAsync("   ", RuleNamed(ruleName)));
    }

    [Fact]
    public async Task EmailAttribute_WhenTheTextIsOnlyWhitespace_FailsWithTheEmailKey()
    {
        Assert.Equal("validation.email", await RuleHarness.FieldErrorAsync(new FormatsAttributeRequest { Email = "   " }, "email"));
    }

    [Theory]
    [InlineData("127.1")]
    [InlineData("1")]
    [InlineData("0x7f.0.0.1")]
    [InlineData("010.0.0.1")]
    [InlineData("4294967295")]
    public async Task IpRules_WhenTheTextIsAShortOrNonDecimalIpv4Form_Fail(string value)
    {
        Assert.Equal("validation.ip", await ErrorAsync(value, rule => rule.Ip()));
        Assert.Equal("validation.ip.ipv4", await ErrorAsync(value, rule => rule.Ipv4()));
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("0.0.0.0")]
    [InlineData("10.0.0.1")]
    public async Task IpRules_WhenTheTextIsADottedQuad_Pass(string value)
    {
        Assert.Null(await ErrorAsync(value, rule => rule.Ip()));
        Assert.Null(await ErrorAsync(value, rule => rule.Ipv4()));
    }

    [Fact]
    public async Task IpRules_WhenTheTextIsAnIpv4MappedIpv6Address_PassAsIpv6Only()
    {
        Assert.Null(await ErrorAsync("::ffff:127.0.0.1", rule => rule.Ip()));
        Assert.Null(await ErrorAsync("::ffff:127.0.0.1", rule => rule.Ipv6()));
        Assert.Equal("validation.ip.ipv4", await ErrorAsync("::ffff:127.0.0.1", rule => rule.Ipv4()));
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\t")]
    public async Task Uuid_WhenTheTextHasSurroundingWhitespace_FailsWithTheUuidKey(string whitespace)
    {
        const string uuid = "6f9619ff-8b86-d011-b42d-00cf4fc964ff";

        Assert.Equal("validation.uuid", await ErrorAsync(whitespace + uuid, rule => rule.Uuid()));
        Assert.Equal("validation.uuid", await ErrorAsync(uuid + whitespace, rule => rule.Uuid()));
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("\n")]
    [InlineData("\r\n")]
    [InlineData("\t")]
    public async Task Url_WhenTheTextHasSurroundingWhitespace_FailsWithTheUrlKey(string whitespace)
    {
        const string url = "https://example.com";

        Assert.Equal("validation.url", await ErrorAsync(whitespace + url, rule => rule.Url()));
        Assert.Equal("validation.url", await ErrorAsync(url + whitespace, rule => rule.Url()));
    }

    [Theory]
    [InlineData("user@example.com", null)]
    [InlineData("user", "validation.email")]
    public async Task EmailAttribute_WhenValidated_ReportsLikeTheFluentRule(string value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new FormatsAttributeRequest { Email = value }, "email"));
    }

    [Theory]
    [InlineData("#a1b2c3", null)]
    [InlineData("a1b2c3", "validation.hex-color")]
    public async Task HexColorAttribute_WhenValidated_ReportsLikeTheFluentRule(string value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new FormatsAttributeRequest { HexColor = value }, "hexColor"));
    }

    [Theory]
    [InlineData("6f9619ff-8b86-d011-b42d-00cf4fc964ff", null)]
    [InlineData("not-a-uuid", "validation.uuid")]
    public async Task UuidAttribute_WhenValidated_ReportsLikeTheFluentRule(string value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new FormatsAttributeRequest { Uuid = value }, "uuid"));
    }

    [Theory]
    [InlineData("01ARZ3NDEKTSV4RRFFQ69G5FAV", null)]
    [InlineData("8ZZZZZZZZZZZZZZZZZZZZZZZZZ", "validation.ulid")]
    public async Task UlidAttribute_WhenValidated_ReportsLikeTheFluentRule(string value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new FormatsAttributeRequest { Ulid = value }, "ulid"));
    }

    [Theory]
    [InlineData("2001:db8::1", null)]
    [InlineData("256.1.1.1", "validation.ip")]
    public async Task IpAttribute_WhenValidated_ReportsLikeTheFluentRule(string value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new FormatsAttributeRequest { Ip = value }, "ip"));
    }

    [Theory]
    [InlineData("192.168.0.1", null)]
    [InlineData("::1", "validation.ip.ipv4")]
    public async Task Ipv4Attribute_WhenValidated_ReportsLikeTheFluentRule(string value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new FormatsAttributeRequest { Ipv4 = value }, "ipv4"));
    }

    [Theory]
    [InlineData("::1", null)]
    [InlineData("192.168.0.1", "validation.ip.ipv6")]
    public async Task Ipv6Attribute_WhenValidated_ReportsLikeTheFluentRule(string value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new FormatsAttributeRequest { Ipv6 = value }, "ipv6"));
    }

    [Theory]
    [InlineData("00-1a-2b-3c-4d-5e", null)]
    [InlineData("00:1A-2B:3C:4D:5E", "validation.mac-address")]
    public async Task MacAddressAttribute_WhenValidated_ReportsLikeTheFluentRule(string value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new FormatsAttributeRequest { MacAddress = value }, "macAddress"));
    }

    [Theory]
    [InlineData("{\"a\": 1}", null)]
    [InlineData("{", "validation.json")]
    public async Task JsonAttribute_WhenValidated_ReportsLikeTheFluentRule(string value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new FormatsAttributeRequest { Json = value }, "json"));
    }

    [Theory]
    [InlineData("https://example.com", null)]
    [InlineData("ftp://example.com", "validation.url")]
    public async Task UrlAttribute_WhenValidated_ReportsLikeTheFluentRule(string value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new FormatsAttributeRequest { Url = value }, "url"));
    }

    [Theory]
    [InlineData("UTC", null)]
    [InlineData("Mars/Olympus_Mons", "validation.timezone")]
    public async Task TimezoneAttribute_WhenValidated_ReportsLikeTheFluentRule(string value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new FormatsAttributeRequest { Timezone = value }, "timezone"));
    }

    [Fact]
    public async Task FormatAttributes_WhenEveryValueIsEmpty_Pass()
    {
        FormatsAttributeRequest request = new()
        {
            Ip = "",
            Url = "",
            Ipv4 = "",
            Ipv6 = "",
            Json = "",
            Ulid = "",
            Uuid = "",
            Email = "",
            HexColor = "",
            Timezone = "",
            MacAddress = ""
        };

        Assert.Empty(await RuleHarness.ErrorsAsync(request));
    }

    private static Task<string?> ErrorAsync(object? value, Action<RuleBuilder<Field<object>, object?>> rules)
        => RuleHarness.ErrorAsync(new Field<object> { Value = value }, request => request.Value, rules);

    private static Action<RuleBuilder<Field<object>, object?>> RuleNamed(string ruleName) => ruleName switch
    {
        "Email" => rule => rule.Email(),
        "HexColor" => rule => rule.HexColor(),
        "Uuid" => rule => rule.Uuid(),
        "Ulid" => rule => rule.Ulid(),
        "Ip" => rule => rule.Ip(),
        "Ipv4" => rule => rule.Ipv4(),
        "Ipv6" => rule => rule.Ipv6(),
        "MacAddress" => rule => rule.MacAddress(),
        "Json" => rule => rule.Json(),
        "Url" => rule => rule.Url(),
        "Timezone" => rule => rule.Timezone(),
        _ => throw new ArgumentOutOfRangeException(nameof(ruleName), ruleName, "Unknown rule.")
    };
}
