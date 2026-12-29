# Date Rules

Date rules validate parseable dates, exact date formats, and date ordering against literal dates or other request fields; `null` and empty values pass, and text with leading or trailing whitespace fails. A date without an offset is read as UTC, whether it arrives in the payload, as an attribute's literal target, or as a `DateTime` of unspecified kind, and a Local `DateTime` is converted to UTC, except a `DateTime` literal passed to [`DateEquals`](#dateequals). An attribute literal that does not parse, one with leading or trailing whitespace included, throws a `FormatException`, and an attribute field name matching no property an `InvalidOperationException`, when the rules are built, while a field target holding `null` or an unparseable value fails the rule.

:::: warning DateTimeOffset properties bound from JSON
System.Text.Json gives a `DateTimeOffset` property bound from a value without an offset, such as `"2026-07-20T10:00"`, the server's local offset before validation runs, so on a server outside UTC it does not match a UTC literal. The rules cannot detect this after binding; register a converter that reads such values as UTC and keeps an explicit offset.

::: code-group

```csharp [UtcDateTimeOffsetConverter.cs]
using System.Text.Json;
using System.Globalization;
using System.Text.Json.Serialization;

public sealed class UtcDateTimeOffsetConverter : JsonConverter<DateTimeOffset>
{
    public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => DateTimeOffset.Parse(reader.GetString()!, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);

    public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options)
        => writer.WriteStringValue(value);
}
```

```csharp [Program.cs]
var builder = WebApplication.CreateBuilder(args);

builder.Services
    .ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new UtcDateTimeOffsetConverter()))
    .AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new UtcDateTimeOffsetConverter()));

var app = builder.Build();

app.MapControllers();

app.Run();
```

:::

::::

## Date

Requires a `DateTimeOffset`, `DateTime`, `DateOnly`, or a string that parses as a date with the invariant culture.

::: code-group

```csharp [Attribute.cs]
[Date]
```

```csharp [FluentRule.cs]
RuleFor(x => x.StartsAt)
    .Date();
```

:::

## DateFormat

Requires a string matching the configured .NET date format exactly; any other type fails. A blank format throws an `ArgumentException` when the rules are built.

::: code-group

```csharp [Attribute.cs]
[DateFormat(string format)]

[DateFormat("yyyy-MM-dd")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.BirthDate)
    .DateFormat("yyyy-MM-dd");
```

:::

## After

Requires the value to be a later instant than a literal date or another request field.

::: code-group

```csharp [Attribute.cs]
[After(string target, ComparisonTarget targetType = ComparisonTarget.Value)]

[After("2026-01-01")]
[After("StartsAt", ComparisonTarget.Field)]
```

```csharp [FluentRule.cs]
RuleFor(x => x.EndsAt)
    .After(x => x.StartsAt);

RuleFor(x => x.StartsAt)
    .After(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
```

:::

## AfterOrEqual

Requires the value to be the same or a later instant than a literal date or another request field.

::: code-group

```csharp [Attribute.cs]
[AfterOrEqual(string target, ComparisonTarget targetType = ComparisonTarget.Value)]

[AfterOrEqual("2026-01-01")]
[AfterOrEqual("StartsAt", ComparisonTarget.Field)]
```

```csharp [FluentRule.cs]
RuleFor(x => x.EndsAt)
    .AfterOrEqual(x => x.StartsAt);

RuleFor(x => x.StartsAt)
    .AfterOrEqual(new DateTime(2026, 1, 1));
```

:::

## Before

Requires the value to be an earlier instant than a literal date or another request field.

::: code-group

```csharp [Attribute.cs]
[Before(string target, ComparisonTarget targetType = ComparisonTarget.Value)]

[Before("2026-12-31")]
[Before("EndsAt", ComparisonTarget.Field)]
```

```csharp [FluentRule.cs]
RuleFor(x => x.StartsAt)
    .Before(x => x.EndsAt);

RuleFor(x => x.EndsAt)
    .Before(new DateTimeOffset(2026, 12, 31, 0, 0, 0, TimeSpan.Zero));
```

:::

## BeforeOrEqual

Requires the value to be the same or an earlier instant than a literal date or another request field.

::: code-group

```csharp [Attribute.cs]
[BeforeOrEqual(string target, ComparisonTarget targetType = ComparisonTarget.Value)]

[BeforeOrEqual("2026-12-31")]
[BeforeOrEqual("EndsAt", ComparisonTarget.Field)]
```

```csharp [FluentRule.cs]
RuleFor(x => x.StartsAt)
    .BeforeOrEqual(x => x.EndsAt);

RuleFor(x => x.BirthDate)
    .BeforeOrEqual(new DateTime(2026, 12, 31));
```

:::

## DateEquals

Requires the value to fall on the same calendar date as a literal date or another request field, ignoring the time of day. The value and a field target are compared by their UTC dates, while a Local or Unspecified `DateTime` literal is compared by its own calendar date, so `DateEquals(DateTime.Today)` matches today's date in the server's time zone.

::: code-group

```csharp [Attribute.cs]
[DateEquals(string target, ComparisonTarget targetType = ComparisonTarget.Value)]

[DateEquals("2026-07-20")]
[DateEquals("ExpectedDate", ComparisonTarget.Field)]
```

```csharp [FluentRule.cs]
RuleFor(x => x.DueDate)
    .DateEquals(x => x.ExpectedDate);

RuleFor(x => x.DeliveryDate)
    .DateEquals(new DateTime(2026, 7, 20));
```

:::
