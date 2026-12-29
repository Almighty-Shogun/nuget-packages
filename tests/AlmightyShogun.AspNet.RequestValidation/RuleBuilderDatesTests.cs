namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class RuleBuilderDatesTests
{
    public static TheoryData<object> DateValues => new()
    {
        new DateTimeOffset(2026, 7, 20, 10, 0, 0, TimeSpan.FromHours(2)),
        new DateTime(2026, 7, 20, 10, 0, 0, DateTimeKind.Unspecified),
        new DateOnly(2026, 7, 20),
        "2026-07-20",
        "2026-07-20T10:00:00Z",
        "2026-07-20T10:00:00+02:00",
        "07/20/2026"
    };

    private const string _target = "2026-07-20T10:00:00.0000000+00:00";

    private static readonly DateTimeOffset _targetDate = new(2026, 7, 20, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [MemberData(nameof(DateValues))]
    public async Task Date_WhenValueIsADate_Passes(object value)
    {
        Assert.Null(await RuleHarness.ErrorAsync(new Field<object> { Value = value }, request => request.Value, rule => rule.Date()));
    }

    [Theory]
    [InlineData("not a date")]
    [InlineData("2026-13-01")]
    [InlineData(20260720)]
    [InlineData(true)]
    public async Task Date_WhenValueIsNotADate_FailsWithDate(object value)
    {
        Assert.Equal("validation.date", await RuleHarness.ErrorAsync(
            new Field<object> { Value = value },
            request => request.Value,
            rule => rule.Date()
        ));
    }

    [Theory]
    [InlineData(" 2026-07-20")]
    [InlineData("2026-07-20 ")]
    [InlineData("2026-07-20\n")]
    [InlineData("\t2026-07-20")]
    public async Task Date_WhenValueHasSurroundingWhitespace_FailsWithDate(string value)
    {
        Assert.Equal("validation.date", await ValueErrorAsync(new Field<string> { Value = value }, rule => rule.Date()));
        Assert.Equal("validation.date", await RuleHarness.FieldErrorAsync(new DateRequest { Day = value }, "day"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task Date_WhenValueIsEmpty_Passes(string? value)
    {
        Assert.Null(await RuleHarness.ErrorAsync(new Field<string> { Value = value }, request => request.Value, rule => rule.Date()));
    }

    [Fact]
    public async Task DateAttribute_WhenValueIsADateOrNot_MatchesFluentRule()
    {
        Assert.Null(await RuleHarness.FieldErrorAsync(new DateRequest { Day = "2026-07-20" }, "day"));
        Assert.Null(await RuleHarness.FieldErrorAsync(new DateRequest(), "day"));
        Assert.Equal("validation.date", await RuleHarness.FieldErrorAsync(new DateRequest { Day = "tomorrow" }, "day"));
    }

    [Theory]
    [InlineData("yyyy-MM-dd", "2026-07-20")]
    [InlineData("dd/MM/yyyy", "20/07/2026")]
    [InlineData("yyyy-MM-ddTHH:mm:sszzz", "2026-07-20T10:00:00+02:00")]
    [InlineData("HH:mm", "10:00")]
    public async Task DateFormat_WhenValueMatchesTheFormat_Passes(string format, string value)
    {
        Assert.Null(await RuleHarness.ErrorAsync(
            new Field<string> { Value = value },
            request => request.Value,
            rule => rule.DateFormat(format)
        ));
    }

    [Theory]
    [InlineData("20-07-2026")]
    [InlineData("2026-7-20")]
    [InlineData("2026-07-20T10:00:00")]
    [InlineData("2026-02-30")]
    public async Task DateFormat_WhenValueDoesNotMatchTheFormat_FailsWithFormat(string value)
    {
        string? error = await RuleHarness.ErrorAsync(
            new Field<string> { Value = value },
            request => request.Value,
            rule => rule.DateFormat("yyyy-MM-dd")
        );

        Assert.Equal("validation.date.format(yyyy-MM-dd)", error);
    }

    [Fact]
    public async Task DateFormat_WhenValueIsNotAString_FailsWithFormat()
    {
        Field<object> request = new() { Value = new DateTime(2026, 7, 20) };

        Assert.Equal(
            "validation.date.format(yyyy-MM-dd)",
            await RuleHarness.ErrorAsync(request, request => request.Value, rule => rule.DateFormat("yyyy-MM-dd"))
        );
    }

    [Theory]
    [InlineData(" 2026-07-20")]
    [InlineData("2026-07-20 ")]
    [InlineData("2026-07-20\n")]
    [InlineData("\t2026-07-20")]
    public async Task DateFormat_WhenValueHasSurroundingWhitespace_FailsWithFormat(string value)
    {
        string? error = await ValueErrorAsync(new Field<string> { Value = value }, rule => rule.DateFormat("yyyy-MM-dd"));

        Assert.Equal("validation.date.format(yyyy-MM-dd)", error);
        Assert.Equal("validation.date.format(yyyy-MM-dd)", await RuleHarness.FieldErrorAsync(new DateRequest { Birth = value }, "birth"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task DateFormat_WhenValueIsEmpty_Passes(string? value)
    {
        Assert.Null(await RuleHarness.ErrorAsync(
            new Field<string> { Value = value },
            request => request.Value,
            rule => rule.DateFormat("yyyy-MM-dd")
        ));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null)]
    public async Task DateFormat_WhenFormatIsBlank_ThrowsArgumentException(string? format)
    {
        await Assert.ThrowsAsync<ArgumentException>(() => RuleHarness.ErrorAsync(
            new Field<string>(),
            request => request.Value,
            rule => rule.DateFormat(format!)
        ));
    }

    [Fact]
    public async Task DateFormatAttribute_WhenValueMatchesOrNot_MatchesFluentRule()
    {
        Assert.Null(await RuleHarness.FieldErrorAsync(new DateRequest { Birth = "2026-07-20" }, "birth"));
        Assert.Equal("validation.date.format(yyyy-MM-dd)", await RuleHarness.FieldErrorAsync(
            new DateRequest { Birth = "20-07-2026" },
            "birth"
        ));
    }

    [Fact]
    public async Task DateFormatAttribute_WhenFormatIsBlank_ThrowsArgumentExceptionOnFirstValidation()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => RuleHarness.ErrorsAsync(new DateBlankFormatRequest()));
    }

    [Theory]
    [InlineData("2026-07-20T10:00:01Z", null)]
    [InlineData("2026-07-20T12:00:01+02:00", null)]
    [InlineData("2026-07-20T10:00:00Z", "validation.after(" + _target + ")")]
    [InlineData("2026-07-20T12:00:00+02:00", "validation.after(" + _target + ")")]
    [InlineData("2026-07-20T09:59:59Z", "validation.after(" + _target + ")")]
    public async Task After_WhenComparedWithDateTimeOffset_RequiresALaterInstant(string value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.ErrorAsync(
            new Field<string> { Value = value },
            request => request.Value,
            rule => rule.After(_targetDate)
        ));
    }

    [Fact]
    public async Task After_WhenTargetHasAnOffset_ReportsItInUtc()
    {
        DateTimeOffset target = new(2026, 7, 20, 12, 0, 0, TimeSpan.FromHours(2));

        string? error = await RuleHarness.ErrorAsync(
            new Field<string> { Value = "2026-07-20" },
            request => request.Value,
            rule => rule.After(target)
        );

        Assert.Equal("validation.after(" + _target + ")", error);
    }

    [Theory]
    [InlineData(DateTimeKind.Utc)]
    [InlineData(DateTimeKind.Unspecified)]
    public async Task After_WhenComparedWithUtcOrUnspecifiedDateTime_ReadsItAsUtc(DateTimeKind kind)
    {
        DateTime target = new(2026, 7, 20, 10, 0, 0, kind);

        Assert.Null(await RuleHarness.ErrorAsync(
            new Field<string> { Value = "2026-07-20T10:00:01Z" },
            request => request.Value,
            rule => rule.After(target)
        ));
        Assert.Equal(
            "validation.after(" + _target + ")",
            await RuleHarness.ErrorAsync(
                new Field<string> { Value = "2026-07-20T10:00:00Z" },
                request => request.Value,
                rule => rule.After(target)
            )
        );
    }

    [Fact]
    public async Task After_WhenComparedWithLocalDateTime_ConvertsItToUtc()
    {
        DateTime target = _targetDate.UtcDateTime.ToLocalTime();

        Assert.Null(await RuleHarness.ErrorAsync(
            new Field<string> { Value = "2026-07-20T10:00:01Z" },
            request => request.Value,
            rule => rule.After(target)
        ));
        Assert.Equal(
            "validation.after(" + _target + ")",
            await RuleHarness.ErrorAsync(
                new Field<string> { Value = "2026-07-20T10:00:00Z" },
                request => request.Value,
                rule => rule.After(target)
            )
        );
    }

    [Theory]
    [InlineData("2026-07-20T10:00:01Z", "2026-07-20T10:00:00Z", null)]
    [InlineData("2026-07-20T10:00:00Z", "2026-07-20T10:00:00Z", "validation.after(other)")]
    [InlineData("2026-07-20T10:00:00Z", null, "validation.after(other)")]
    [InlineData("2026-07-20T10:00:00Z", "not a date", "validation.after(other)")]
    public async Task After_WhenComparedWithAField_RequiresALaterInstant(string value, string? other, string? expected)
    {
        Field<string> request = new() { Value = value, Other = other };

        Assert.Equal(expected, await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.After(request => request.Other)
        ));
    }

    [Fact]
    public async Task After_WhenFieldTargetIsATypedDate_ComparesInstants()
    {
        Field<DateTimeOffset?> request = new() { Value = _targetDate.AddSeconds(1), Other = _targetDate.UtcDateTime };

        Assert.Null(await RuleHarness.ErrorAsync(request, request => request.Value, rule => rule.After(request => request.Other)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task After_WhenValueIsEmpty_Passes(string? value)
    {
        Field<string> request = new() { Value = value };

        Assert.Null(await RuleHarness.ErrorAsync(request, request => request.Value, rule => rule.After(_targetDate)));
        Assert.Null(await RuleHarness.ErrorAsync(request, request => request.Value, rule => rule.After(request => request.Other)));
    }

    [Fact]
    public async Task After_WhenValueIsNotADate_FailsWithDate()
    {
        Assert.Equal(
            "validation.date",
            await RuleHarness.ErrorAsync(new Field<string> { Value = "soon" }, request => request.Value, rule => rule.After(_targetDate))
        );
    }

    [Theory]
    [InlineData("2026-07-20T10:00:01Z", null)]
    [InlineData("2026-07-20T10:00:00Z", null)]
    [InlineData("2026-07-20T12:00:00+02:00", null)]
    [InlineData("2026-07-20T09:59:59Z", "validation.after.or-equal(" + _target + ")")]
    public async Task AfterOrEqual_WhenComparedWithDateTimeOffset_RequiresTheSameOrALaterInstant(string value, string? expected)
    {
        string? error = await RuleHarness.ErrorAsync(
            new Field<string> { Value = value },
            request => request.Value,
            rule => rule.AfterOrEqual(_targetDate)
        );

        Assert.Equal(expected, error);
    }

    [Theory]
    [InlineData("2026-07-20T10:00:00Z", null)]
    [InlineData("2026-07-20T09:59:59Z", "validation.after.or-equal(" + _target + ")")]
    public async Task AfterOrEqual_WhenComparedWithDateTime_ReadsUnspecifiedAsUtc(string value, string? expected)
    {
        DateTime target = new(2026, 7, 20, 10, 0, 0);

        Assert.Equal(expected, await RuleHarness.ErrorAsync(
            new Field<string> { Value = value },
            request => request.Value,
            rule => rule.AfterOrEqual(target)
        ));
    }

    [Theory]
    [InlineData("2026-07-20T10:00:00Z", null)]
    [InlineData("2026-07-20T09:59:59Z", "validation.after.or-equal(other)")]
    public async Task AfterOrEqual_WhenComparedWithAField_RequiresTheSameOrALaterInstant(string value, string? expected)
    {
        Field<string> request = new() { Value = value, Other = "2026-07-20T10:00:00Z" };

        Assert.Equal(expected, await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.AfterOrEqual(request => request.Other)
        ));
    }

    [Theory]
    [InlineData("2026-07-20T09:59:59Z", null)]
    [InlineData("2026-07-20T11:59:59+02:00", null)]
    [InlineData("2026-07-20T10:00:00Z", "validation.before(" + _target + ")")]
    [InlineData("2026-07-20T10:00:01Z", "validation.before(" + _target + ")")]
    public async Task Before_WhenComparedWithDateTimeOffset_RequiresAnEarlierInstant(string value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.ErrorAsync(
            new Field<string> { Value = value },
            request => request.Value,
            rule => rule.Before(_targetDate)
        ));
    }

    [Theory]
    [InlineData("2026-07-20T09:59:59Z", null)]
    [InlineData("2026-07-20T10:00:00Z", "validation.before(" + _target + ")")]
    public async Task Before_WhenComparedWithDateTime_ReadsUnspecifiedAsUtc(string value, string? expected)
    {
        DateTime target = new(2026, 7, 20, 10, 0, 0);

        Assert.Equal(expected, await RuleHarness.ErrorAsync(
            new Field<string> { Value = value },
            request => request.Value,
            rule => rule.Before(target)
        ));
    }

    [Theory]
    [InlineData("2026-07-20T09:59:59Z", null)]
    [InlineData("2026-07-20T10:00:00Z", "validation.before(other)")]
    public async Task Before_WhenComparedWithAField_RequiresAnEarlierInstant(string value, string? expected)
    {
        Field<string> request = new() { Value = value, Other = "2026-07-20T10:00:00Z" };

        Assert.Equal(expected, await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.Before(request => request.Other)
        ));
    }

    [Theory]
    [InlineData("2026-07-20T09:59:59Z", null)]
    [InlineData("2026-07-20T10:00:00Z", null)]
    [InlineData("2026-07-20T12:00:00+02:00", null)]
    [InlineData("2026-07-20T10:00:01Z", "validation.before.or-equal(" + _target + ")")]
    public async Task BeforeOrEqual_WhenComparedWithDateTimeOffset_RequiresTheSameOrAnEarlierInstant(string value, string? expected)
    {
        string? error = await RuleHarness.ErrorAsync(
            new Field<string> { Value = value },
            request => request.Value,
            rule => rule.BeforeOrEqual(_targetDate)
        );

        Assert.Equal(expected, error);
    }

    [Theory]
    [InlineData("2026-07-20T10:00:00Z", null)]
    [InlineData("2026-07-20T10:00:01Z", "validation.before.or-equal(" + _target + ")")]
    public async Task BeforeOrEqual_WhenComparedWithDateTime_ReadsUnspecifiedAsUtc(string value, string? expected)
    {
        DateTime target = new(2026, 7, 20, 10, 0, 0);

        Assert.Equal(expected, await RuleHarness.ErrorAsync(
            new Field<string> { Value = value },
            request => request.Value,
            rule => rule.BeforeOrEqual(target)
        ));
    }

    [Theory]
    [InlineData("2026-07-20T10:00:00Z", null)]
    [InlineData("2026-07-20T10:00:01Z", "validation.before.or-equal(other)")]
    public async Task BeforeOrEqual_WhenComparedWithAField_RequiresTheSameOrAnEarlierInstant(string value, string? expected)
    {
        Field<string> request = new() { Value = value, Other = "2026-07-20T10:00:00Z" };

        Assert.Equal(expected, await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.BeforeOrEqual(request => request.Other)
        ));
    }

    [Theory]
    [InlineData("2026-07-20", null)]
    [InlineData("2026-07-20T23:59:59Z", null)]
    [InlineData("2026-07-21T01:00:00+02:00", null)]
    [InlineData("2026-07-21", "validation.date.equals(" + _target + ")")]
    [InlineData("2026-07-20T01:00:00+02:00", "validation.date.equals(" + _target + ")")]
    public async Task DateEquals_WhenComparedWithDateTimeOffset_ComparesTheUtcCalendarDate(string value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.ErrorAsync(
            new Field<string> { Value = value },
            request => request.Value,
            rule => rule.DateEquals(_targetDate)
        ));
    }

    [Theory]
    [InlineData("2026-07-20T00:00:00Z", null)]
    [InlineData("2026-07-20T23:59:59Z", null)]
    [InlineData("2026-07-21T00:00:00Z", "validation.date.equals(" + _target + ")")]
    public async Task DateEquals_WhenComparedWithUtcDateTime_ComparesTheUtcCalendarDate(string value, string? expected)
    {
        DateTime target = new(2026, 7, 20, 10, 0, 0, DateTimeKind.Utc);

        Assert.Equal(expected, await RuleHarness.ErrorAsync(
            new Field<string> { Value = value },
            request => request.Value,
            rule => rule.DateEquals(target)
        ));
    }

    // RV-2: a Local or Unspecified DateTime, such as DateTime.Today, stands for its own calendar date in any time zone.
    [Theory]
    [InlineData(DateTimeKind.Local, 0, 0)]
    [InlineData(DateTimeKind.Local, 23, 59)]
    [InlineData(DateTimeKind.Unspecified, 0, 0)]
    [InlineData(DateTimeKind.Unspecified, 23, 59)]
    public async Task DateEquals_WhenDateTimeIsLocalOrUnspecified_AcceptsItsCalendarDate(DateTimeKind kind, int hour, int minute)
    {
        DateTime target = new(2026, 7, 20, hour, minute, 0, kind);

        // .NET cannot switch the local time zone of a running process, and at UTC no Local value moves to another UTC date.
        Assert.SkipWhen(
            kind is DateTimeKind.Local && TimeZoneInfo.Local.GetUtcOffset(target) == TimeSpan.Zero,
            "The local time zone is at UTC on 2026-07-20, so converting a Local value to UTC cannot change its date."
        );

        Assert.Null(await RuleHarness.ErrorAsync(
            new Field<string> { Value = "2026-07-20" },
            request => request.Value,
            rule => rule.DateEquals(target)
        ));
    }

    [Theory]
    [InlineData(DateTimeKind.Local, 0, 0, "2026-07-19")]
    [InlineData(DateTimeKind.Local, 23, 59, "2026-07-21")]
    [InlineData(DateTimeKind.Unspecified, 0, 0, "2026-07-19")]
    [InlineData(DateTimeKind.Unspecified, 23, 59, "2026-07-21")]
    public async Task DateEquals_WhenDateTimeIsLocalOrUnspecified_RejectsOtherCalendarDates(
        DateTimeKind kind,
        int hour,
        int minute,
        string value
    )
    {
        DateTime target = new(2026, 7, 20, hour, minute, 0, kind);

        string? error = await RuleHarness.ErrorAsync(
            new Field<string> { Value = value },
            request => request.Value,
            rule => rule.DateEquals(target)
        );

        Assert.Equal("validation.date.equals(2026-07-20T00:00:00.0000000+00:00)", error);
    }

    [Theory]
    [InlineData("2026-07-20T23:00:00Z", null)]
    [InlineData("2026-07-21T00:00:00Z", "validation.date.equals(other)")]
    [InlineData(null, "validation.date.equals(other)")]
    public async Task DateEquals_WhenComparedWithAField_ComparesTheUtcCalendarDate(string? other, string? expected)
    {
        Field<string> request = new() { Value = "2026-07-20T01:00:00Z", Other = other };

        Assert.Equal(expected, await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.DateEquals(request => request.Other)
        ));
    }

    [Fact]
    public async Task DateComparisons_WhenValueAndFieldTargetAreClean_Pass()
    {
        Field<string> request = new() { Value = "2026-07-20", Other = "2026-07-20" };
        Field<string> earlier = new() { Value = "2026-07-20", Other = "2026-07-19" };
        Field<string> later = new() { Value = "2026-07-20", Other = "2026-07-21" };
        DateTimeOffset day = new(2026, 7, 20, 0, 0, 0, TimeSpan.Zero);

        Assert.Null(await ValueErrorAsync(request, rule => rule.Date()));
        Assert.Null(await ValueErrorAsync(request, rule => rule.After(day.AddDays(-1))));
        Assert.Null(await ValueErrorAsync(request, rule => rule.AfterOrEqual(day)));
        Assert.Null(await ValueErrorAsync(request, rule => rule.Before(day.AddDays(1))));
        Assert.Null(await ValueErrorAsync(request, rule => rule.BeforeOrEqual(day)));
        Assert.Null(await ValueErrorAsync(request, rule => rule.DateEquals(day)));
        Assert.Null(await ValueErrorAsync(earlier, rule => rule.After(request => request.Other)));
        Assert.Null(await ValueErrorAsync(request, rule => rule.AfterOrEqual(request => request.Other)));
        Assert.Null(await ValueErrorAsync(later, rule => rule.Before(request => request.Other)));
        Assert.Null(await ValueErrorAsync(request, rule => rule.BeforeOrEqual(request => request.Other)));
        Assert.Null(await ValueErrorAsync(request, rule => rule.DateEquals(request => request.Other)));
    }

    [Theory]
    [InlineData(" 2026-07-20")]
    [InlineData("2026-07-20 ")]
    [InlineData("2026-07-20\n")]
    [InlineData("\t2026-07-20")]
    public async Task DateComparisons_WhenValueHasSurroundingWhitespace_FailWithDate(string value)
    {
        Field<string> request = new() { Value = value, Other = "2026-07-20" };
        DateTimeOffset day = new(2026, 7, 20, 0, 0, 0, TimeSpan.Zero);

        Assert.Equal("validation.date", await ValueErrorAsync(request, rule => rule.After(day.AddDays(-1))));
        Assert.Equal("validation.date", await ValueErrorAsync(request, rule => rule.AfterOrEqual(day)));
        Assert.Equal("validation.date", await ValueErrorAsync(request, rule => rule.Before(day.AddDays(1))));
        Assert.Equal("validation.date", await ValueErrorAsync(request, rule => rule.BeforeOrEqual(day)));
        Assert.Equal("validation.date", await ValueErrorAsync(request, rule => rule.DateEquals(day)));
        Assert.Equal("validation.date", await ValueErrorAsync(request, rule => rule.DateEquals(request => request.Other)));
        Assert.Equal("validation.date", await RuleHarness.FieldErrorAsync(new DateRequest { AfterValue = value }, "afterValue"));
    }

    [Theory]
    [InlineData(" 2026-07-20")]
    [InlineData("2026-07-20 ")]
    [InlineData("2026-07-20\n")]
    [InlineData("\t2026-07-20")]
    public async Task DateComparisons_WhenFieldTargetHasSurroundingWhitespace_FailWithTheRuleKey(string other)
    {
        Field<string> request = new() { Value = "2026-07-20", Other = other };
        Field<string> earlier = new() { Value = "2026-07-21", Other = other };
        Field<string> later = new() { Value = "2026-07-19", Other = other };
        DateRequest attributeRequest = new() { Reference = other, AfterOrEqualField = "2026-07-20" };

        Assert.Equal("validation.after(other)", await ValueErrorAsync(earlier, rule => rule.After(request => request.Other)));
        Assert.Equal(
            "validation.after.or-equal(other)",
            await ValueErrorAsync(request, rule => rule.AfterOrEqual(request => request.Other))
        );
        Assert.Equal("validation.before(other)", await ValueErrorAsync(later, rule => rule.Before(request => request.Other)));
        Assert.Equal(
            "validation.before.or-equal(other)",
            await ValueErrorAsync(request, rule => rule.BeforeOrEqual(request => request.Other))
        );
        Assert.Equal("validation.date.equals(other)", await ValueErrorAsync(request, rule => rule.DateEquals(request => request.Other)));
        Assert.Equal("validation.after.or-equal(reference)", await RuleHarness.FieldErrorAsync(attributeRequest, "afterOrEqualField"));
    }

    [Fact]
    public async Task DateAttribute_WhenLiteralHasSurroundingWhitespace_ThrowsFormatExceptionOnFirstValidation()
    {
        await Assert.ThrowsAsync<FormatException>(() => RuleHarness.ErrorsAsync(new DateWhitespaceLiteralRequest()));
    }

    [Theory]
    [InlineData("afterValue", "2026-07-20T10:00:01Z", null)]
    [InlineData("afterValue", "2026-07-20T10:00:00Z", "validation.after(" + _target + ")")]
    [InlineData("afterOrEqualValue", "2026-07-20T10:00:00Z", null)]
    [InlineData("afterOrEqualValue", "2026-07-20T09:59:59Z", "validation.after.or-equal(" + _target + ")")]
    [InlineData("beforeValue", "2026-07-20T09:59:59Z", null)]
    [InlineData("beforeValue", "2026-07-20T10:00:00Z", "validation.before(" + _target + ")")]
    [InlineData("beforeOrEqualValue", "2026-07-20T10:00:00Z", null)]
    [InlineData("beforeOrEqualValue", "2026-07-20T10:00:01Z", "validation.before.or-equal(" + _target + ")")]
    [InlineData("equalsValue", "2026-07-19T12:00:00Z", null)]
    [InlineData("equalsValue", "2026-07-20T12:00:00Z", "validation.date.equals(2026-07-19T23:00:00.0000000+00:00)")]
    public async Task DateAttribute_WhenTargetIsALiteral_ReadsItAsUtc(string field, string value, string? expected)
    {
        DateRequest request = field switch
        {
            "afterValue" => new DateRequest { AfterValue = value },
            "afterOrEqualValue" => new DateRequest { AfterOrEqualValue = value },
            "beforeValue" => new DateRequest { BeforeValue = value },
            "beforeOrEqualValue" => new DateRequest { BeforeOrEqualValue = value },
            _ => new DateRequest { EqualsValue = value }
        };

        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(request, field));
    }

    [Theory]
    [InlineData("afterField", "2026-07-20T10:00:01Z", null)]
    [InlineData("afterField", "2026-07-20T10:00:00Z", "validation.after(reference)")]
    [InlineData("afterOrEqualField", "2026-07-20T10:00:00Z", null)]
    [InlineData("afterOrEqualField", "2026-07-20T09:59:59Z", "validation.after.or-equal(reference)")]
    [InlineData("beforeField", "2026-07-20T09:59:59Z", null)]
    [InlineData("beforeField", "2026-07-20T10:00:00Z", "validation.before(reference)")]
    [InlineData("beforeOrEqualField", "2026-07-20T10:00:00Z", null)]
    [InlineData("beforeOrEqualField", "2026-07-20T10:00:01Z", "validation.before.or-equal(reference)")]
    [InlineData("equalsField", "2026-07-20T23:59:59Z", null)]
    [InlineData("equalsField", "2026-07-21T00:00:00Z", "validation.date.equals(reference)")]
    public async Task DateAttribute_WhenTargetIsAField_ComparesWithThatField(string field, string value, string? expected)
    {
        const string reference = "2026-07-20T10:00:00Z";
        DateRequest request = field switch
        {
            "afterField" => new DateRequest { Reference = reference, AfterField = value },
            "afterOrEqualField" => new DateRequest { Reference = reference, AfterOrEqualField = value },
            "beforeField" => new DateRequest { Reference = reference, BeforeField = value },
            "beforeOrEqualField" => new DateRequest { Reference = reference, BeforeOrEqualField = value },
            _ => new DateRequest { Reference = reference, EqualsField = value }
        };

        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(request, field));
    }

    [Fact]
    public async Task DateAttribute_WhenFieldTargetIsAbsent_Fails()
    {
        Assert.Equal("validation.after(reference)", await RuleHarness.FieldErrorAsync(
            new DateRequest { AfterField = "2026-07-20" },
            "afterField"
        ));
    }

    [Fact]
    public async Task DateAttribute_WhenValueIsEmpty_Passes()
    {
        Assert.Empty(await RuleHarness.ErrorsAsync(new DateRequest()));
    }

    [Fact]
    public async Task DateAttribute_WhenLiteralIsNotADate_ThrowsFormatExceptionOnFirstValidation()
    {
        await Assert.ThrowsAsync<FormatException>(() => RuleHarness.ErrorsAsync(new DateInvalidLiteralRequest()));
    }

    [Theory]
    [InlineData(9, null)]
    [InlineData(10, "validation.before(endsAt)")]
    [InlineData(11, "validation.before(endsAt)")]
    public async Task ComparisonTarget_WhenField_ComparesWithTheNamedProperty(int startsAtHour, string? expected)
    {
        DateScheduleRequest request = new()
        {
            StartsAt = new DateTimeOffset(2026, 7, 20, startsAtHour, 0, 0, TimeSpan.Zero),
            EndsAt = new DateTimeOffset(2026, 7, 20, 12, 0, 0, TimeSpan.FromHours(2))
        };

        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(request, "startsAt"));
    }

    [Fact]
    public void ComparisonTarget_WhenListed_HasValueThenField()
    {
        Assert.Equal([ComparisonTarget.Value, ComparisonTarget.Field], Enum.GetValues<ComparisonTarget>());
    }

    private static Task<string?> ValueErrorAsync(Field<string> request, Action<RuleBuilder<Field<string>, string?>> rules)
        => RuleHarness.ErrorAsync(request, request => request.Value, rules);
}
