using System.Globalization;
using System.Text.RegularExpressions;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class RuleBuilderComparisonTests
{
    [Theory]
    [InlineData(true)]
    [InlineData("yes")]
    [InlineData("ON")]
    [InlineData("1")]
    [InlineData("True")]
    [InlineData(1)]
    [InlineData(1L)]
    [InlineData(1.0)]
    public async Task Accepted_WhenValueIsAccepted_Passes(object value)
    {
        Assert.Null(await RuleHarness.ErrorAsync(new Field<object> { Value = value }, request => request.Value, rule => rule.Accepted()));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(false)]
    [InlineData("no")]
    [InlineData("y")]
    [InlineData(0)]
    [InlineData(2)]
    public async Task Accepted_WhenValueIsNotAccepted_FailsWithAccepted(object? value)
    {
        string? error = await RuleHarness.ErrorAsync(
            new Field<object> { Value = value },
            request => request.Value,
            rule => rule.Accepted()
        );

        Assert.Equal("validation.accepted", error);
    }

    [Fact]
    public async Task AcceptedAttribute_WhenValueIsAcceptedOrNot_MatchesFluentRule()
    {
        Assert.Null(await RuleHarness.FieldErrorAsync(new ComparisonAcceptanceRequest { Terms = "on" }, "terms"));
        Assert.Equal("validation.accepted", await RuleHarness.FieldErrorAsync(new ComparisonAcceptanceRequest(), "terms"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    [InlineData("off")]
    public async Task AcceptedIf_WhenConditionMatchesAndValueIsNotAccepted_FailsWithFieldAndValues(object? value)
    {
        Field<object> request = new() { Value = value, Other = true };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.AcceptedIf(request => request.Other, true)
        );

        Assert.Equal("validation.accepted.if(other, True)", error);
    }

    [Fact]
    public async Task AcceptedIf_WhenConditionMatchesAndValueIsAccepted_Passes()
    {
        Field<object> request = new() { Value = "yes", Other = true };

        Assert.Null(await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.AcceptedIf(request => request.Other, true)
        ));
    }

    [Theory]
    [InlineData(false)]
    [InlineData("true")]
    [InlineData(null)]
    public async Task AcceptedIf_WhenConditionDoesNotMatch_Passes(object? other)
    {
        Field<object> request = new() { Other = other };

        Assert.Null(await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.AcceptedIf(request => request.Other, true)
        ));
    }

    [Fact]
    public async Task AcceptedIf_WhenConditionValueHasAnotherNumericType_DoesNotMatch()
    {
        Field<object> request = new() { Other = 1 };

        Assert.Null(await RuleHarness.ErrorAsync(request, request => request.Value, rule => rule.AcceptedIf(request => request.Other, 1L)));
    }

    [Fact]
    public async Task AcceptedIf_WhenValuesAreEmpty_ThrowsArgumentOutOfRangeException()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => RuleHarness.ErrorAsync(
            new Field<object>(),
            request => request.Value,
            rule => rule.AcceptedIf(request => request.Other)
        ));
    }

    [Fact]
    public async Task AcceptedIf_WhenValuesIsNull_AppliesWhenTheOtherFieldIsNull()
    {
        Field<object> absent = new();
        Field<object> present = new() { Other = "code" };

        Assert.Equal("validation.accepted.if(other, null)", await RuleHarness.ErrorAsync(
            absent,
            request => request.Value,
            rule => rule.AcceptedIf(request => request.Other, null)
        ));
        Assert.Null(await RuleHarness.ErrorAsync(
            present,
            request => request.Value,
            rule => rule.AcceptedIf(request => request.Other, null)
        ));
    }

    [Fact]
    public async Task AcceptedIfAttribute_WhenConditionMatches_MatchesFluentRule()
    {
        Assert.Null(await RuleHarness.FieldErrorAsync(new ComparisonAcceptanceRequest { Terms = true }, "marketing"));
        Assert.Null(await RuleHarness.FieldErrorAsync(new ComparisonAcceptanceRequest { Newsletter = true, Marketing = 1 }, "marketing"));
        Assert.Equal(
            "validation.accepted.if(newsletter, True)",
            await RuleHarness.FieldErrorAsync(new ComparisonAcceptanceRequest { Newsletter = true }, "marketing")
        );
    }

    [Fact]
    public async Task AcceptedIfAttribute_WhenValuesIsNull_AppliesWhenTheOtherFieldIsNull()
    {
        Assert.Equal(
            "validation.accepted.if(coupon, null)",
            await RuleHarness.FieldErrorAsync(new ComparisonNullConditionRequest(), "terms")
        );
        Assert.Null(await RuleHarness.FieldErrorAsync(new ComparisonNullConditionRequest { Terms = "yes" }, "terms"));
        Assert.Null(await RuleHarness.FieldErrorAsync(new ComparisonNullConditionRequest { Coupon = "code" }, "terms"));
    }

    [Fact]
    public async Task AcceptedIfAttribute_WhenValuesAreEmpty_ThrowsArgumentOutOfRangeExceptionOnFirstValidation()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => RuleHarness.ErrorsAsync(new ComparisonEmptyAcceptedIfRequest()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData("no")]
    [InlineData("OFF")]
    [InlineData("0")]
    [InlineData("False")]
    [InlineData(0)]
    [InlineData(0L)]
    [InlineData(0.0)]
    public async Task Declined_WhenValueIsDeclined_Passes(object value)
    {
        Assert.Null(await RuleHarness.ErrorAsync(new Field<object> { Value = value }, request => request.Value, rule => rule.Declined()));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(true)]
    [InlineData("yes")]
    [InlineData("n")]
    [InlineData(1)]
    public async Task Declined_WhenValueIsNotDeclined_FailsWithDeclined(object? value)
    {
        string? error = await RuleHarness.ErrorAsync(
            new Field<object> { Value = value },
            request => request.Value,
            rule => rule.Declined()
        );

        Assert.Equal("validation.declined", error);
    }

    [Fact]
    public async Task DeclinedAttribute_WhenValueIsDeclinedOrNot_MatchesFluentRule()
    {
        Assert.Null(await RuleHarness.FieldErrorAsync(new ComparisonAcceptanceRequest { Tracking = "off" }, "tracking"));
        Assert.Equal("validation.declined", await RuleHarness.FieldErrorAsync(new ComparisonAcceptanceRequest(), "tracking"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(true)]
    [InlineData("on")]
    public async Task DeclinedIf_WhenConditionMatchesAndValueIsNotDeclined_FailsWithFieldAndValues(object? value)
    {
        Field<object> request = new() { Value = value, Other = "minor" };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.DeclinedIf(request => request.Other, "adult", "minor")
        );

        Assert.Equal("validation.declined.if(other, adult, minor)", error);
    }

    [Fact]
    public async Task DeclinedIf_WhenConditionMatchesAndValueIsDeclined_Passes()
    {
        Field<object> request = new() { Value = "no", Other = true };

        Assert.Null(await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.DeclinedIf(request => request.Other, true)
        ));
    }

    [Fact]
    public async Task DeclinedIf_WhenConditionDoesNotMatch_Passes()
    {
        Field<object> request = new() { Value = true, Other = false };

        Assert.Null(await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.DeclinedIf(request => request.Other, true)
        ));
    }

    [Fact]
    public async Task DeclinedIf_WhenValuesAreEmpty_ThrowsArgumentOutOfRangeException()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => RuleHarness.ErrorAsync(
            new Field<object>(),
            request => request.Value,
            rule => rule.DeclinedIf(request => request.Other)
        ));
    }

    [Fact]
    public async Task DeclinedIf_WhenValuesIsNull_AppliesWhenTheOtherFieldIsNull()
    {
        Field<object> absent = new();
        Field<object> present = new() { Other = "code" };

        Assert.Equal("validation.declined.if(other, null)", await RuleHarness.ErrorAsync(
            absent,
            request => request.Value,
            rule => rule.DeclinedIf(request => request.Other, null)
        ));
        Assert.Null(await RuleHarness.ErrorAsync(
            present,
            request => request.Value,
            rule => rule.DeclinedIf(request => request.Other, null)
        ));
    }

    [Fact]
    public async Task DeclinedIfAttribute_WhenValuesIsNull_AppliesWhenTheOtherFieldIsNull()
    {
        Assert.Equal(
            "validation.declined.if(coupon, null)",
            await RuleHarness.FieldErrorAsync(new ComparisonNullConditionRequest(), "tracking")
        );
        Assert.Null(await RuleHarness.FieldErrorAsync(new ComparisonNullConditionRequest { Tracking = "no" }, "tracking"));
        Assert.Null(await RuleHarness.FieldErrorAsync(new ComparisonNullConditionRequest { Coupon = "code" }, "tracking"));
    }

    [Fact]
    public async Task DeclinedIfAttribute_WhenConditionMatches_MatchesFluentRule()
    {
        Assert.Null(await RuleHarness.FieldErrorAsync(new ComparisonAcceptanceRequest(), "alcohol"));
        Assert.Null(await RuleHarness.FieldErrorAsync(new ComparisonAcceptanceRequest { Minor = true, Alcohol = false }, "alcohol"));
        Assert.Equal(
            "validation.declined.if(minor, True)",
            await RuleHarness.FieldErrorAsync(new ComparisonAcceptanceRequest { Minor = true }, "alcohol")
        );
    }

    [Theory]
    [InlineData("a@example.com", "a@example.com")]
    [InlineData(5, 5L)]
    [InlineData(5, 5.0)]
    [InlineData(null, null)]
    public async Task SameAs_WhenValuesAreEqual_Passes(object? value, object? other)
    {
        Field<object> request = new() { Value = value, Other = other };

        Assert.Null(await RuleHarness.ErrorAsync(request, request => request.Value, rule => rule.SameAs(request => request.Other)));
    }

    [Theory]
    [InlineData("a@example.com", "b@example.com")]
    [InlineData("a@example.com", "A@example.com")]
    [InlineData("5", 5)]
    [InlineData(5, 6)]
    [InlineData(null, "a@example.com")]
    [InlineData("", null)]
    public async Task SameAs_WhenValuesDiffer_FailsWithOtherField(object? value, object? other)
    {
        Field<object> request = new() { Value = value, Other = other };

        string? error = await RuleHarness.ErrorAsync(request, request => request.Value, rule => rule.SameAs(request => request.Other));

        Assert.Equal("validation.same(other)", error);
    }

    [Fact]
    public async Task SameAsAttribute_WhenValuesAreEqualOrNot_MatchesFluentRule()
    {
        ComparisonFieldRequest same = new() { Email = "a@example.com", EmailCopy = "a@example.com" };
        ComparisonFieldRequest different = new() { Email = "a@example.com", EmailCopy = "b@example.com" };

        Assert.Null(await RuleHarness.FieldErrorAsync(same, "emailCopy"));
        Assert.Equal("validation.same(email)", await RuleHarness.FieldErrorAsync(different, "emailCopy"));
    }

    [Theory]
    [InlineData("new", "old")]
    [InlineData("5", 5)]
    [InlineData(null, "old")]
    [InlineData("new", null)]
    [InlineData(null, null)]
    public async Task Different_WhenValuesDifferOrBothAreNull_Passes(object? value, object? other)
    {
        Field<object> request = new() { Value = value, Other = other };

        Assert.Null(await RuleHarness.ErrorAsync(request, request => request.Value, rule => rule.Different(request => request.Other)));
    }

    [Theory]
    [InlineData("same", "same")]
    [InlineData(5, 5L)]
    [InlineData("", "")]
    public async Task Different_WhenValuesAreEqual_FailsWithOtherField(object value, object other)
    {
        Field<object> request = new() { Value = value, Other = other };

        string? error = await RuleHarness.ErrorAsync(request, request => request.Value, rule => rule.Different(request => request.Other));

        Assert.Equal("validation.different(other)", error);
    }

    [Fact]
    public async Task DifferentAttribute_WhenValuesAreEqualOrNot_MatchesFluentRule()
    {
        ComparisonFieldRequest same = new() { Email = "a@example.com", BackupEmail = "a@example.com" };
        ComparisonFieldRequest different = new() { Email = "a@example.com", BackupEmail = "b@example.com" };

        Assert.Null(await RuleHarness.FieldErrorAsync(different, "backupEmail"));
        Assert.Null(await RuleHarness.FieldErrorAsync(new ComparisonFieldRequest(), "backupEmail"));
        Assert.Equal("validation.different(email)", await RuleHarness.FieldErrorAsync(same, "backupEmail"));
    }

    [Theory]
    [InlineData("secret", "secret", null)]
    [InlineData("secret", "Secret", "validation.confirmed")]
    [InlineData("secret", null, "validation.confirmed")]
    public async Task Confirmed_WhenNameConfirmationExists_ComparesWithIt(string? password, string? confirmation, string? expected)
    {
        ComparisonConfirmationRequest request = new() { Password = password, PasswordConfirmation = confirmation };

        Assert.Equal(expected, await RuleHarness.ErrorAsync(request, request => request.Password, rule => rule.Confirmed()));
    }

    [Theory]
    [InlineData("1234", null)]
    [InlineData("4321", "validation.confirmed")]
    public async Task Confirmed_WhenOnlyConfirmNameExists_ComparesWithIt(string confirmation, string? expected)
    {
        ComparisonConfirmationRequest request = new() { Pin = "1234", ConfirmPin = confirmation };

        Assert.Equal(expected, await RuleHarness.ErrorAsync(request, request => request.Pin, rule => rule.Confirmed()));
    }

    [Fact]
    public async Task Confirmed_WhenBothConfirmationNamesExist_PrefersNameConfirmation()
    {
        ComparisonConfirmationRequest request = new() { Code = "abc", CodeConfirmation = "abc", ConfirmCode = "xyz" };

        Assert.Null(await RuleHarness.ErrorAsync(request, request => request.Code, rule => rule.Confirmed()));
    }

    [Fact]
    public async Task Confirmed_WhenConfirmationNameDiffersInCase_ThrowsArgumentOutOfRangeException()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => RuleHarness.ErrorAsync(
            new ComparisonConfirmationRequest(),
            request => request.Secret,
            rule => rule.Confirmed()
        ));
    }

    [Theory]
    [InlineData("1234", null)]
    [InlineData("4321", "validation.confirmed")]
    public async Task Confirmed_WhenTargetIsGiven_ComparesWithTarget(string repeat, string? expected)
    {
        ComparisonConfirmationRequest request = new() { Pin = "1234", ConfirmPin = "1234", RepeatPin = repeat };

        Assert.Equal(expected, await RuleHarness.ErrorAsync(
            request,
            request => request.Pin,
            rule => rule.Confirmed(request => request.RepeatPin)
        ));
    }

    [Fact]
    public async Task ConfirmedAttribute_WhenConfirmationMatchesOrNot_MatchesFluentRule()
    {
        ComparisonConfirmedRequest matching = new()
        {
            Password = "secret",
            PasswordConfirmation = "secret",
            Pin = "1234",
            RepeatPin = "1234"
        };
        ComparisonConfirmedRequest mismatching = new()
        {
            Password = "secret",
            PasswordConfirmation = "other",
            Pin = "1234",
            RepeatPin = "4321"
        };

        Assert.Empty(await RuleHarness.ErrorsAsync(matching));
        Assert.Equal(
            new Dictionary<string, string?> { ["password"] = "validation.confirmed", ["pin"] = "validation.confirmed" },
            await RuleHarness.ErrorsAsync(mismatching)
        );
    }

    [Fact]
    public async Task ConfirmedAttribute_WhenConfirmationPropertyIsMissing_ThrowsArgumentOutOfRangeExceptionOnFirstValidation()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => RuleHarness.ErrorsAsync(new ComparisonMissingConfirmationRequest()));
    }

    [Theory]
    [InlineData("admin")]
    [InlineData("editor")]
    [InlineData(null)]
    [InlineData("")]
    public async Task In_WhenValueIsAllowedOrEmpty_Passes(string? value)
    {
        Assert.Null(await RuleHarness.ErrorAsync(
            new Field<string> { Value = value },
            request => request.Value,
            rule => rule.In("admin", "editor")
        ));
    }

    [Theory]
    [InlineData("guest")]
    [InlineData("Admin")]
    public async Task In_WhenValueIsNotAllowed_FailsWithField(string value)
    {
        string? error = await RuleHarness.ErrorAsync(
            new Field<string> { Value = value },
            request => request.Value,
            rule => rule.In("admin", "editor")
        );

        Assert.Equal("validation.in(value)", error);
    }

    [Theory]
    [InlineData(2, null)]
    [InlineData(4, "validation.in(value)")]
    public async Task In_WhenPropertyIsNumeric_ComparesNumbers(int value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.ErrorAsync(
            new Field<int> { Value = value },
            request => request.Value,
            rule => rule.In(1, 2, 3)
        ));
    }

    [Theory]
    [InlineData(DateTimeKind.Local)]
    [InlineData(DateTimeKind.Unspecified)]
    public async Task In_WhenDateTimeKindsDiffer_MatchesTheUtcInstant(DateTimeKind kind)
    {
        DateTime value = new(2026, 7, 20, 10, 0, 0, kind);
        DateTime allowed = ValidationDate.ToDateTimeOffset(value).UtcDateTime;

        Assert.Equal(DateTimeKind.Utc, allowed.Kind);
        Assert.Null(await RuleHarness.ErrorAsync(
            new Field<DateTime> { Value = value },
            request => request.Value,
            rule => rule.In(allowed)
        ));
        Assert.Null(await RuleHarness.ErrorAsync(
            new Field<DateTime?> { Value = value },
            request => request.Value,
            rule => rule.In(allowed)
        ));
    }

    [Fact]
    public async Task In_WhenLocalDateTimeHasTheSameClockTimeAsTheUtcValue_ComparesInstants()
    {
        DateTime value = new(2026, 7, 20, 10, 0, 0, DateTimeKind.Local);
        DateTime allowed = new(2026, 7, 20, 10, 0, 0, DateTimeKind.Utc);
        string? expected = value.ToUniversalTime() == allowed ? null : "validation.in(value)";

        Assert.Equal(expected, await RuleHarness.ErrorAsync(
            new Field<DateTime> { Value = value },
            request => request.Value,
            rule => rule.In(allowed)
        ));
    }

    [Fact]
    public async Task In_WhenValuesAreEmpty_ThrowsArgumentOutOfRangeException()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => RuleHarness.ErrorAsync(
            new Field<string> { Value = "admin" },
            request => request.Value,
            rule => rule.In()
        ));
    }

    [Fact]
    public async Task In_WhenValidatorValuesAreEmpty_ThrowsArgumentOutOfRangeExceptionOnFirstValidation()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => RuleHarness.ErrorsAsync(
            new Field<string> { Value = "admin" },
            typeof(ComparisonEmptyInValidator)
        ));
    }

    [Theory]
    [InlineData("admin", "validation.not.in(value)")]
    [InlineData("system", "validation.not.in(value)")]
    [InlineData("guest", null)]
    [InlineData(null, null)]
    [InlineData("", null)]
    public async Task NotIn_WhenValueIsForbiddenOrNot_FailsOnlyForForbiddenValues(string? value, string? expected)
    {
        string? error = await RuleHarness.ErrorAsync(
            new Field<string> { Value = value },
            request => request.Value,
            rule => rule.NotIn("admin", "system")
        );

        Assert.Equal(expected, error);
    }

    [Fact]
    public async Task NotIn_WhenDateTimeKindsDiffer_MatchesTheUtcInstant()
    {
        DateTime value = new(2026, 7, 20, 10, 0, 0, DateTimeKind.Local);

        string? error = await RuleHarness.ErrorAsync(
            new Field<DateTime> { Value = value },
            request => request.Value,
            rule => rule.NotIn(value.ToUniversalTime())
        );

        Assert.Equal("validation.not.in(value)", error);
    }

    [Fact]
    public async Task NotIn_WhenValuesAreEmpty_ThrowsArgumentOutOfRangeException()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => RuleHarness.ErrorAsync(
            new Field<string>(),
            request => request.Value,
            rule => rule.NotIn()
        ));
    }

    [Theory]
    [InlineData("admin", null)]
    [InlineData(null, null)]
    [InlineData("guest", "validation.in(role)")]
    public async Task InAttribute_WhenPropertyIsString_MatchesFluentRule(string? role, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new ComparisonSetRequest { Role = role }, "role"));
    }

    [Theory]
    [InlineData(2, null)]
    [InlineData(3, "validation.in(level)")]
    public async Task InAttribute_WhenStringValuesTargetANumber_ConvertsThem(int level, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new ComparisonSetRequest { Level = level }, "level"));
    }

    [Theory]
    [InlineData(2L, null)]
    [InlineData(3L, "validation.in(count)")]
    public async Task InAttribute_WhenIntValuesTargetALong_WidensThem(long count, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new ComparisonSetRequest { Count = count }, "count"));
    }

    [Theory]
    [InlineData("0.1", null)]
    [InlineData("0.25", null)]
    [InlineData("0.2", "validation.in(price)")]
    public async Task InAttribute_WhenDoubleValuesTargetADecimal_KeepsTheirLiterals(string price, string? expected)
    {
        ComparisonSetRequest request = new() { Price = decimal.Parse(price, CultureInfo.InvariantCulture) };

        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(request, "price"));
    }

    [Theory]
    [InlineData(0.1f, null)]
    [InlineData(0.2f, "validation.in(ratio)")]
    public async Task InAttribute_WhenDoubleValuesTargetAFloat_KeepsTheirLiterals(float ratio, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new ComparisonSetRequest { Ratio = ratio }, "ratio"));
    }

    [Theory]
    [InlineData(ComparisonColor.Green, null)]
    [InlineData(ComparisonColor.Blue, null)]
    [InlineData(ComparisonColor.Red, "validation.in(color)")]
    public async Task InAttribute_WhenPropertyIsEnum_ConvertsNamesAndNumbers(ComparisonColor color, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new ComparisonSetRequest { Color = color }, "color"));
    }

    [Theory]
    [InlineData(DateTimeKind.Utc, 0, null)]
    [InlineData(DateTimeKind.Unspecified, 0, null)]
    [InlineData(DateTimeKind.Utc, 1, "validation.in(startsAt)")]
    public async Task InAttribute_WhenPropertyIsDateTime_ReadsTheStringAsUtc(DateTimeKind kind, int second, string? expected)
    {
        ComparisonSetRequest request = new() { StartsAt = new DateTime(2026, 7, 20, 10, 0, second, kind) };

        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(request, "startsAt"));
    }

    [Fact]
    public async Task InAttribute_WhenDateTimeIsLocal_MatchesItsUtcInstant()
    {
        DateTime local = new DateTime(2026, 7, 20, 10, 0, 0, DateTimeKind.Utc).ToLocalTime();
        ComparisonSetRequest other = new() { StartsAt = new DateTime(2026, 7, 20, 11, 0, 0, DateTimeKind.Utc).ToLocalTime() };

        Assert.Null(await RuleHarness.FieldErrorAsync(new ComparisonSetRequest { StartsAt = local }, "startsAt"));
        Assert.Equal("validation.in(startsAt)", await RuleHarness.FieldErrorAsync(other, "startsAt"));
    }

    [Theory]
    [InlineData("2026-07-20T08:00:00Z", null)]
    [InlineData("2026-07-20T10:00:00+02:00", null)]
    [InlineData("2026-07-20T10:00:00Z", "validation.in(endsAt)")]
    public async Task InAttribute_WhenPropertyIsDateTimeOffset_ComparesInstants(string endsAt, string? expected)
    {
        ComparisonSetRequest request = new() { EndsAt = DateTimeOffset.Parse(endsAt, CultureInfo.InvariantCulture) };

        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(request, "endsAt"));
    }

    [Theory]
    [InlineData("8a4e2b8c-1d0f-4c47-9f3e-6c2a5b7d9e01", null)]
    [InlineData("00000000-0000-0000-0000-000000000001", "validation.in(tenantId)")]
    public async Task InAttribute_WhenPropertyIsGuid_ParsesTheString(string tenantId, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.FieldErrorAsync(new ComparisonSetRequest { TenantId = Guid.Parse(tenantId) }, "tenantId"));
    }

    [Fact]
    public async Task InAttribute_WhenValuesAreEmpty_ThrowsArgumentOutOfRangeExceptionOnFirstValidation()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => RuleHarness.ErrorsAsync(new ComparisonEmptyInRequest()));
    }

    [Fact]
    public async Task InAttribute_WhenDateTimeOffsetValueHasSurroundingWhitespace_ThrowsArgumentExceptionOnFirstValidation()
    {
        ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(
            () => RuleHarness.ErrorsAsync(new ComparisonWhitespaceDateOffsetInRequest())
        );

        Assert.Equal("values", exception.ParamName);
    }

    [Fact]
    public async Task NotInAttribute_WhenDateTimeOffsetValueHasSurroundingWhitespace_ThrowsArgumentExceptionOnFirstValidation()
    {
        ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(
            () => RuleHarness.ErrorsAsync(new ComparisonWhitespaceDateOffsetNotInRequest())
        );

        Assert.Equal("values", exception.ParamName);
    }

    [Fact]
    public async Task InAttribute_WhenDateTimeValueHasSurroundingWhitespace_ThrowsArgumentExceptionOnFirstValidation()
    {
        ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(
            () => RuleHarness.ErrorsAsync(new ComparisonWhitespaceDateInRequest())
        );

        Assert.Equal("values", exception.ParamName);
    }

    [Fact]
    public async Task NotInAttribute_WhenDateTimeValueHasSurroundingWhitespace_ThrowsArgumentExceptionOnFirstValidation()
    {
        ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(
            () => RuleHarness.ErrorsAsync(new ComparisonWhitespaceDateNotInRequest())
        );

        Assert.Equal("values", exception.ParamName);
    }

    [Fact]
    public async Task NotInAttribute_WhenValueIsForbiddenOrNot_MatchesFluentRule()
    {
        Assert.Null(await RuleHarness.FieldErrorAsync(new ComparisonSetRequest { Username = "guest" }, "username"));
        Assert.Equal("validation.not.in(username)", await RuleHarness.FieldErrorAsync(
            new ComparisonSetRequest { Username = "system" },
            "username"
        ));
    }

    [Fact]
    public async Task NotInAttribute_WhenValueCannotBeConverted_ThrowsArgumentExceptionOnFirstValidation()
    {
        ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() => RuleHarness.ErrorsAsync(
            new ComparisonUnconvertibleInRequest()
        ));

        Assert.Equal("values", exception.ParamName);
    }

    [Theory]
    [InlineData("editor")]
    [InlineData(null)]
    [InlineData("")]
    public async Task InArray_WhenValueIsInTheOtherCollectionOrEmpty_Passes(string? value)
    {
        Field<string> request = new() { Value = value, Other = new[] { "admin", "editor" } };

        Assert.Null(await RuleHarness.ErrorAsync(request, request => request.Value, rule => rule.InArray(request => request.Other)));
    }

    [Fact]
    public async Task InArray_WhenValueIsNotInTheOtherCollection_FailsWithOtherField()
    {
        Field<string> request = new() { Value = "guest", Other = new List<string> { "admin", "editor" } };

        string? error = await RuleHarness.ErrorAsync(request, request => request.Value, rule => rule.InArray(request => request.Other));

        Assert.Equal("validation.in.array(other)", error);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("admin")]
    [InlineData(5)]
    public async Task InArray_WhenOtherFieldIsNotACollection_FailsWithOtherField(object? other)
    {
        Field<string> request = new() { Value = "admin", Other = other };

        string? error = await RuleHarness.ErrorAsync(request, request => request.Value, rule => rule.InArray(request => request.Other));

        Assert.Equal("validation.in.array(other)", error);
    }

    [Fact]
    public async Task InArrayAttribute_WhenValueIsInTheCollectionOrNot_MatchesFluentRule()
    {
        ComparisonCollectionRequest allowed = new() { Role = "editor", AllowedRoles = ["admin", "editor"] };
        ComparisonCollectionRequest denied = new() { Role = "guest", AllowedRoles = ["admin", "editor"] };

        Assert.Null(await RuleHarness.FieldErrorAsync(allowed, "role"));
        Assert.Equal("validation.in.array(allowedRoles)", await RuleHarness.FieldErrorAsync(denied, "role"));
    }

    [Theory]
    [InlineData("theme")]
    [InlineData("locale")]
    public async Task InArrayKeys_WhenDictionaryHasOneOfTheKeys_Passes(string key)
    {
        Field<Dictionary<string, string>> request = new() { Value = new Dictionary<string, string> { [key] = "x", ["other"] = "y" } };

        Assert.Null(await RuleHarness.ErrorAsync(request, request => request.Value, rule => rule.InArrayKeys("theme", "locale")));
    }

    [Theory]
    [InlineData("other")]
    [InlineData("Theme")]
    public async Task InArrayKeys_WhenDictionaryHasNoneOfTheKeys_FailsWithKeys(string key)
    {
        Field<Dictionary<string, string>> request = new() { Value = new Dictionary<string, string> { [key] = "x" } };

        string? error = await RuleHarness.ErrorAsync(request, request => request.Value, rule => rule.InArrayKeys("theme", "locale"));

        Assert.Equal("validation.in.array-keys(theme, locale)", error);
    }

    [Fact]
    public async Task InArrayKeys_WhenDictionaryIsNullOrEmpty_Passes()
    {
        Field<Dictionary<string, string>> empty = new() { Value = [] };

        Assert.Null(await RuleHarness.ErrorAsync(
            new Field<Dictionary<string,
            string>>(),
            request => request.Value,
            rule => rule.InArrayKeys("theme")
        ));
        Assert.Null(await RuleHarness.ErrorAsync(empty, request => request.Value, rule => rule.InArrayKeys("theme")));
    }

    [Fact]
    public async Task InArrayKeys_WhenValueIsNotADictionary_FailsWithKeys()
    {
        Field<object> request = new() { Value = new[] { "theme" } };

        Assert.Equal("validation.in.array-keys(theme)", await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.InArrayKeys("theme")
        ));
    }

    [Fact]
    public async Task InArrayKeys_WhenKeysAreEmpty_ThrowsArgumentOutOfRangeException()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => RuleHarness.ErrorAsync(
            new Field<Dictionary<string, string>>(),
            request => request.Value,
            rule => rule.InArrayKeys()
        ));
    }

    [Fact]
    public async Task InArrayKeysAttribute_WhenDictionaryHasAKeyOrNot_MatchesFluentRule()
    {
        ComparisonCollectionRequest matching = new() { Settings = new Dictionary<string, string> { ["locale"] = "nl" } };
        ComparisonCollectionRequest mismatching = new() { Settings = new Dictionary<string, string> { ["color"] = "red" } };

        Assert.Null(await RuleHarness.FieldErrorAsync(matching, "settings"));
        Assert.Equal("validation.in.array-keys(theme, locale)", await RuleHarness.FieldErrorAsync(mismatching, "settings"));
    }

    [Fact]
    public async Task RequiredArrayKeys_WhenDictionaryHasEveryKey_Passes()
    {
        Field<Dictionary<string, string>> request = new()
        {
            Value = new Dictionary<string, string> { ["street"] = "Main", ["city"] = "Utrecht", ["country"] = "NL" }
        };

        Assert.Null(await RuleHarness.ErrorAsync(request, request => request.Value, rule => rule.RequiredArrayKeys("street", "city")));
    }

    [Theory]
    [InlineData("street")]
    [InlineData("City")]
    public async Task RequiredArrayKeys_WhenDictionaryMissesAKey_FailsWithKeys(string key)
    {
        Field<Dictionary<string, string>> request = new() { Value = new Dictionary<string, string> { ["street"] = "Main", [key] = "x" } };

        string? error = await RuleHarness.ErrorAsync(request, request => request.Value, rule => rule.RequiredArrayKeys("street", "city"));

        Assert.Equal("validation.required.array-keys(street, city)", error);
    }

    [Fact]
    public async Task RequiredArrayKeys_WhenDictionaryIsNullOrEmpty_Passes()
    {
        Field<Dictionary<string, string>> empty = new() { Value = [] };

        Assert.Null(await RuleHarness.ErrorAsync(
            new Field<Dictionary<string,
            string>>(),
            request => request.Value,
            rule => rule.RequiredArrayKeys("city")
        ));
        Assert.Null(await RuleHarness.ErrorAsync(empty, request => request.Value, rule => rule.RequiredArrayKeys("city")));
    }

    [Fact]
    public async Task RequiredArrayKeys_WhenValueIsNotADictionary_FailsWithKeys()
    {
        Field<object> request = new() { Value = "street" };

        Assert.Equal(
            "validation.required.array-keys(street)",
            await RuleHarness.ErrorAsync(request, request => request.Value, rule => rule.RequiredArrayKeys("street"))
        );
    }

    [Fact]
    public async Task RequiredArrayKeys_WhenKeysAreEmpty_ThrowsArgumentOutOfRangeException()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => RuleHarness.ErrorAsync(
            new Field<Dictionary<string, string>>(),
            request => request.Value,
            rule => rule.RequiredArrayKeys()
        ));
    }

    [Fact]
    public async Task RequiredArrayKeysAttribute_WhenDictionaryHasEveryKeyOrNot_MatchesFluentRule()
    {
        ComparisonCollectionRequest complete = new()
        {
            Address = new Dictionary<string, string> { ["street"] = "Main", ["city"] = "Utrecht" }
        };
        ComparisonCollectionRequest incomplete = new() { Address = new Dictionary<string, string> { ["street"] = "Main" } };

        Assert.Null(await RuleHarness.FieldErrorAsync(complete, "address"));
        Assert.Equal("validation.required.array-keys(street, city)", await RuleHarness.FieldErrorAsync(incomplete, "address"));
    }

    [Fact]
    public async Task RequiredArrayKeysAttribute_WhenKeysAreEmpty_ThrowsArgumentOutOfRangeExceptionOnFirstValidation()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => RuleHarness.ErrorsAsync(new ComparisonEmptyArrayKeysRequest()));
    }

    [Fact]
    public async Task Distinct_WhenValuesAreUnique_Passes()
    {
        Field<object> request = new() { Value = new object[] { 1, 1L, "1" } };

        Assert.Null(await RuleHarness.ErrorAsync(request, request => request.Value, rule => rule.Distinct()));
    }

    [Fact]
    public async Task Distinct_WhenAValueRepeats_FailsWithDistinct()
    {
        Field<List<string>> request = new() { Value = ["a", "b", "a"] };

        Assert.Equal("validation.distinct", await RuleHarness.ErrorAsync(request, request => request.Value, rule => rule.Distinct()));
    }

    [Theory]
    [InlineData(5)]
    [InlineData("abc")]
    public async Task Distinct_WhenValueIsNotACollection_FailsWithDistinct(object value)
    {
        Assert.Equal("validation.distinct", await RuleHarness.ErrorAsync(
            new Field<object> { Value = value },
            request => request.Value,
            rule => rule.Distinct()
        ));
    }

    [Fact]
    public async Task Distinct_WhenCollectionIsNullOrEmpty_Passes()
    {
        Assert.Null(await RuleHarness.ErrorAsync(new Field<int[]>(), request => request.Value, rule => rule.Distinct()));
        Assert.Null(await RuleHarness.ErrorAsync(new Field<int[]> { Value = [] }, request => request.Value, rule => rule.Distinct()));
    }

    [Fact]
    public async Task DistinctAttribute_WhenValuesRepeatOrNot_MatchesFluentRule()
    {
        Assert.Null(await RuleHarness.FieldErrorAsync(new ComparisonCollectionRequest { RoleIds = [1, 2] }, "roleIds"));
        Assert.Equal("validation.distinct", await RuleHarness.FieldErrorAsync(
            new ComparisonCollectionRequest { RoleIds = [1, 2, 1] },
            "roleIds"
        ));
    }

    [Theory]
    [InlineData("slug", null)]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("Slug", "validation.regex")]
    [InlineData("my-slug", "validation.regex")]
    public async Task Regex_WhenValueMatchesOrNot_FailsOnlyWithoutAMatch(string? value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.ErrorAsync(
            new Field<string> { Value = value },
            request => request.Value,
            rule => rule.Regex("^[a-z]+$")
        ));
    }

    [Fact]
    public async Task Regex_WhenOptionsAreGiven_UsesThem()
    {
        Field<string> request = new() { Value = "Slug" };

        Assert.Null(await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.Regex("^[a-z]+$", RegexOptions.IgnoreCase)
        ));
    }

    [Fact]
    public async Task Regex_WhenDescriptionIsGiven_FailsWithDescriptionKey()
    {
        Field<string> request = new() { Value = "Slug" };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.Regex("^[a-z]+$", RegexOptions.None, "lowercase letters")
        );

        Assert.Equal("validation.regex.description(lowercase letters)", error);
    }

    [Fact]
    public async Task Regex_WhenValueIsNotAString_Fails()
    {
        Assert.Equal("validation.regex", await RuleHarness.ErrorAsync(
            new Field<int> { Value = 5 },
            request => request.Value,
            rule => rule.Regex("^[0-9]+$")
        ));
    }

    [Fact]
    public async Task Regex_WhenMatchTimesOut_Fails()
    {
        Field<string> request = new() { Value = string.Concat(Enumerable.Repeat("word ", 40)) + "!" };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.Regex(@"^(\w+\s?)*$", RegexOptions.None, null, TimeSpan.FromMilliseconds(1))
        );

        Assert.Equal("validation.regex", error);
    }

    [Fact]
    public async Task Regex_WhenPatternIsInvalid_ThrowsArgumentException()
    {
        await Assert.ThrowsAnyAsync<ArgumentException>(() => RuleHarness.ErrorAsync(
            new Field<string>(),
            request => request.Value,
            rule => rule.Regex("(")
        ));
    }

    [Fact]
    public async Task RegexAttribute_WhenValueMatchesOrNot_MatchesFluentRule()
    {
        ComparisonPatternRequest valid = new() { Slug = "slug", Tag = "Tag", Code = "code" };
        ComparisonPatternRequest invalid = new() { Slug = "Slug", Tag = "my-tag", Code = "Code" };

        Assert.Empty(await RuleHarness.ErrorsAsync(valid));
        Assert.Equal(
            new Dictionary<string, string?>
            {
                ["slug"] = "validation.regex",
                ["tag"] = "validation.regex",
                ["code"] = "validation.regex.description(lowercase letters)"
            },
            await RuleHarness.ErrorsAsync(invalid)
        );
    }

    [Fact]
    public async Task RegexAttribute_WhenMatchTimesOut_Fails()
    {
        ComparisonPatternRequest request = new() { Words = string.Concat(Enumerable.Repeat("word ", 40)) + "!" };

        Assert.Equal("validation.regex", await RuleHarness.FieldErrorAsync(request, "words"));
    }

    [Fact]
    public async Task RegexAttribute_WhenPatternIsInvalid_ThrowsArgumentExceptionOnFirstValidation()
    {
        await Assert.ThrowsAnyAsync<ArgumentException>(() => RuleHarness.ErrorsAsync(new ComparisonInvalidRegexRequest()));
    }

    [Theory]
    [InlineData("guest", null)]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("admin-root", "validation.not.regex")]
    public async Task NotRegex_WhenValueMatchesOrNot_FailsOnlyOnAMatch(string? value, string? expected)
    {
        Assert.Equal(expected, await RuleHarness.ErrorAsync(
            new Field<string> { Value = value },
            request => request.Value,
            rule => rule.NotRegex("^admin-")
        ));
    }

    [Fact]
    public async Task NotRegex_WhenDescriptionIsGiven_FailsWithDescriptionKey()
    {
        Field<string> request = new() { Value = "admin-root" };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.NotRegex("^admin-", RegexOptions.None, "names starting with admin-")
        );

        Assert.Equal("validation.not.regex.description(names starting with admin-)", error);
    }

    [Fact]
    public async Task NotRegex_WhenValueIsNotAString_Fails()
    {
        Assert.Equal("validation.not.regex", await RuleHarness.ErrorAsync(
            new Field<int> { Value = 5 },
            request => request.Value,
            rule => rule.NotRegex("^a")
        ));
    }

    [Fact]
    public async Task NotRegex_WhenMatchTimesOut_Fails()
    {
        Field<string> request = new() { Value = string.Concat(Enumerable.Repeat("word ", 40)) + "!" };

        string? error = await RuleHarness.ErrorAsync(
            request,
            request => request.Value,
            rule => rule.NotRegex(@"^(\w+\s?)*$", RegexOptions.None, null, TimeSpan.FromMilliseconds(1))
        );

        Assert.Equal("validation.not.regex", error);
    }

    [Fact]
    public async Task NotRegexAttribute_WhenValueMatchesOrNot_MatchesFluentRule()
    {
        ComparisonPatternRequest valid = new() { Username = "guest", Handle = "guest" };
        ComparisonPatternRequest invalid = new() { Username = "admin-root", Handle = "admin-root" };

        Assert.Empty(await RuleHarness.ErrorsAsync(valid));
        Assert.Equal(
            new Dictionary<string, string?>
            {
                ["username"] = "validation.not.regex",
                ["handle"] = "validation.not.regex.description(names starting with admin-)"
            },
            await RuleHarness.ErrorsAsync(invalid)
        );
    }
}
