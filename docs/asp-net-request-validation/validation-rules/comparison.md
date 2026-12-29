# Comparison Rules

Comparison rules compare a field against another field, a conditional value, an allowed set, dictionary keys, a pattern, or the other values inside the same collection. They are useful for confirmations, consent fields, repeated values, and request fields that must agree with each other.

## Accepted

Requires an accepted value: `true`, a number equal to `1`, or the text `yes`, `on`, `1`, or `true` in any case. A `null` value fails.

::: code-group

```csharp [Attribute.cs]
[Accepted]
```

```csharp [FluentRule.cs]
RuleFor(x => x.TermsAccepted)
    .Accepted();
```

:::

## AcceptedIf

Requires an accepted value, as defined for [`Accepted`](#accepted), when another field equals one of the provided values. The condition uses `object.Equals` with no conversion, as on the [conditional presence](./conditional-presence) rules, a lone `null` matches a `null` field, an absent field fails once it matches, and an empty value list throws an `ArgumentOutOfRangeException` when the rules are built.

::: code-group

```csharp [Attribute.cs]
[AcceptedIf(string field, params object?[]? values)]

[AcceptedIf("NewsletterEnabled", true)]
```

```csharp [FluentRule.cs]
RuleFor(x => x.MarketingConsent)
    .AcceptedIf(x => x.NewsletterEnabled, true);
```

:::

## Declined

Requires a declined value: `false`, a number equal to `0`, or the text `no`, `off`, `0`, or `false` in any case. A `null` value fails.

::: code-group

```csharp [Attribute.cs]
[Declined]
```

```csharp [FluentRule.cs]
RuleFor(x => x.AgeRestricted)
    .Declined();
```

:::

## DeclinedIf

Requires a declined value, as defined for [`Declined`](#declined), when another field equals one of the provided values. The condition uses `object.Equals` with no conversion, a lone `null` matches a `null` field, an absent field fails once it matches, and an empty value list throws an `ArgumentOutOfRangeException` when the rules are built.

::: code-group

```csharp [Attribute.cs]
[DeclinedIf(string field, params object?[]? values)]

[DeclinedIf("AgeRestricted", true)]
```

```csharp [FluentRule.cs]
RuleFor(x => x.ParentalApprovalDeclined)
    .DeclinedIf(x => x.AgeRestricted, true);
```

:::

## SameAs

Requires the field value to match another request field. Numeric values that can be widened to decimal match on their value, while text is compared exactly, so `"5"` never matches the number `5`. Empty values are compared rather than skipped.

::: code-group

```csharp [Attribute.cs]
[SameAs(string field)]

[SameAs("Email")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.EmailConfirmation)
    .SameAs(x => x.Email);
```

:::

## Different

Requires the field value to differ from another request field, using the equality of [`SameAs`](#sameas), so an `int` and a `long` holding the same number are not different. It passes when both values are `null`.

::: code-group

```csharp [Attribute.cs]
[Different(string field)]

[Different("CurrentPassword")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.NewPassword)
    .Different(x => x.CurrentPassword);
```

:::

## Confirmed

Requires the field to match a confirmation field, using the equality of [`SameAs`](#sameas). Without an explicit target, the rule looks for `{Name}Confirmation`, then `Confirm{Name}`, matching the declared property name case-sensitively, and throws an `ArgumentOutOfRangeException` when the rules are built if neither exists.

::: code-group

```csharp [Attribute.cs]
[Confirmed(string? field = null)]

[Confirmed]
[Confirmed("RepeatPassword")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Password)
    .Confirmed();

RuleFor(x => x.Password)
    .Confirmed(x => x.RepeatPassword);
```

:::

## In

Requires the field value to be one of the allowed values; `null` and empty values pass. The attribute converts each value to the property type with the invariant culture, unwrapping `Nullable`, converting a `double` or `float` to a `decimal` property, and a `double` to a `float` property, by its shortest round-trip form so `0.1` matches `0.1m`, reading an enum from its value, name, or integral number, and parsing strings into types such as `Guid`, `DateOnly`, `TimeOnly`, `TimeSpan`, `DateTimeOffset`, or `Uri`. A date string without an offset is read as UTC, and `DateTime` values match by UTC instant, a Local value converted to UTC and an Unspecified one read as UTC. A `DateTimeOffset` property bound from JSON without an offset carries the server's local offset, so on a server outside UTC it does not match a UTC value; register the [UTC converter](./dates) to read it as UTC. An unconvertible or out-of-range value, such as a date string with leading or trailing whitespace, or one that does not convert without loss, such as `1.5` for an `int` property, throws an `ArgumentException`, and an empty list an `ArgumentOutOfRangeException`, when the rules are built.

::: code-group

```csharp [Attribute.cs]
[In(params object?[] values)]

[In("admin", "editor")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Role)
    .In("admin", "editor");
```

:::

## NotIn

Requires the field value to be none of the forbidden values; `null` and empty values pass. Attribute values are converted and compared the same way as for [`In`](#in), with the same date handling and build-time failures.

::: code-group

```csharp [Attribute.cs]
[NotIn(params object?[] values)]

[NotIn("admin", "system")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Username)
    .NotIn("admin", "system");
```

:::

## InArray

Requires the field value to be an element of another request field holding a collection. The rule fails when that field is not a collection; a `null` or empty value on this field passes.

::: code-group

```csharp [Attribute.cs]
[InArray(string field)]

[InArray("AllowedRoleIds")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.RoleId)
    .InArray(x => x.AllowedRoleIds);
```

:::

## InArrayKeys

Requires a dictionary to contain at least one of the provided keys, compared case-sensitively. Any other non-empty value fails, and an empty key list throws an `ArgumentOutOfRangeException` when the rules are built.

::: code-group

```csharp [Attribute.cs]
[InArrayKeys(params string[] keys)]

[InArrayKeys("theme", "locale")]
public Dictionary<string, string>? Settings { get; init; }
```

```csharp [FluentRule.cs]
RuleFor(x => x.Settings)
    .InArrayKeys("theme", "locale");
```

:::

## RequiredArrayKeys

Requires a dictionary to contain every provided key, compared case-sensitively. Any other non-empty value fails, and an empty key list throws an `ArgumentOutOfRangeException` when the rules are built.

::: code-group

```csharp [Attribute.cs]
[RequiredArrayKeys(params string[] keys)]

[RequiredArrayKeys("street", "city", "postalCode")]
public Dictionary<string, string>? Address { get; init; }
```

```csharp [FluentRule.cs]
RuleFor(x => x.Address)
    .RequiredArrayKeys("street", "city", "postalCode");
```

:::

## Distinct

Requires all values in a collection to be unique, using each element's own equality. A non-collection value fails.

::: code-group

```csharp [Attribute.cs]
[Distinct]
```

```csharp [FluentRule.cs]
RuleFor(x => x.RoleIds)
    .Distinct();
```

:::

## Regex

Requires a string value to match the pattern; `null` and empty values pass, and a value that is not a string fails. Without a description a failure reports `validation.regex`; with one it reports `validation.regex.description`, the description as `{0}`. A match that runs past its timeout, one second by default, fails the rule, and an invalid pattern or timeout throws an `ArgumentException` when the rules are built.

::: code-group

```csharp [Attribute.cs]
[Regex(string pattern, RegexOptions options = RegexOptions.None, string? description = null, double matchTimeoutSeconds = 1)]

[Regex("^[a-z0-9-]+$", RegexOptions.None, "lowercase letters, digits, and hyphens")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Slug)
    .Regex("^[a-z0-9-]+$", description: "lowercase letters, digits, and hyphens");
```

:::

## NotRegex

Requires a string value not to match the pattern, with the same empty-value handling, timeout, and build-time failures as [`Regex`](#regex). Without a description a failure reports `validation.not.regex`; with one it reports `validation.not.regex.description`, the description as `{0}`. The attribute takes the timeout in seconds, the fluent rule as a `TimeSpan? matchTimeout`.

::: code-group

```csharp [Attribute.cs]
[NotRegex(string pattern, RegexOptions options = RegexOptions.None, string? description = null, double matchTimeoutSeconds = 1)]

[NotRegex("^admin-", RegexOptions.None, "names starting with admin-")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Username)
    .NotRegex("^admin-", description: "names starting with admin-", matchTimeout: TimeSpan.FromMilliseconds(250));
```

:::
