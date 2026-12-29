# Number Rules

Number rules validate numeric values, comparable sizes, digit counts, and numeric relationships; `null` and empty values pass, and a numeric string is read with the invariant culture, an optional leading sign and decimal point allowed but no thousands separator, exponent, or surrounding whitespace. Size rules (`Min`, `Max`, `Between`, `Size`, and the `GreaterThan` and `LessThan` families) measure a string by its length, even when it holds digits, a collection by its count, a file in kilobytes of 1024 bytes, and a number by its value, and any other type fails them with `validation.numeric`. An attribute's `double` argument is used as written, so `[MultipleOf(0.1)]` accepts `0.3`, and one that is not finite, out of the `decimal` range, or non-zero but too small for a `decimal`, such as `1e-30`, throws an `OverflowException` when the rules are built.

## Numeric

Requires a numeric type, or a string that parses as a decimal number as described above. A `double` or `float` that is `NaN` or infinite fails, and an empty collection passes.

::: code-group

```csharp [Attribute.cs]
[Numeric]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Amount)
    .Numeric();
```

:::

## Integer

Requires an integral type, or a string of digits with an optional leading sign that fits a `long`. A `double` or `decimal` fails even when it holds a whole number such as `5.0`, and an empty collection passes.

::: code-group

```csharp [Attribute.cs]
[Integer]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Quantity)
    .Integer();
```

:::

## Min

Requires the value to be at least the provided number. For strings, collections, and files, the number is interpreted as length, count, or kilobytes.

::: code-group

```csharp [Attribute.cs]
[Min(double value)]

[Min(3)]
```

```csharp [FluentRule.cs]
RuleFor(x => x.DisplayName)
    .Min(3);
```

:::

## Max

Requires the value to be no greater than the provided number. For strings, collections, and files, the number is interpreted as length, count, or kilobytes.

::: code-group

```csharp [Attribute.cs]
[Max(double value)]

[Max(255)]
```

```csharp [FluentRule.cs]
RuleFor(x => x.DisplayName)
    .Max(255);
```

:::

## Between

Requires the value to be between the inclusive minimum and maximum. A minimum above the maximum throws an `ArgumentOutOfRangeException` when the rules are built.

::: code-group

```csharp [Attribute.cs]
[Between(double min, double max)]

[Between(1, 365)]
```

```csharp [FluentRule.cs]
RuleFor(x => x.DurationDays)
    .Between(1, 365);
```

:::

## Size

Requires the value to match the exact numeric value, string length, collection count, or file size.

::: code-group

```csharp [Attribute.cs]
[Size(double value)]

[Size(6)]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Code)
    .Size(6);
```

:::

## Decimal

Requires the value to have exactly the configured number of decimal places. A string counts the digits written after the `.`, trailing zeros included, a `decimal` uses its stored scale, a `double` or `float` counts the places of its shortest round-trip form, which has no trailing zeros, and an integral number has none; any other type fails.

::: code-group

```csharp [Attribute.cs]
[Decimal(int places)]

[Decimal(2)]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Price)
    .Decimal(2);
```

:::

## Digits

Requires the value to contain exactly the provided number of digits, counting the digits as written so a leading zero counts. Only a string or an integral number holding a run of ASCII digits qualifies: a sign, a decimal point, or a thousands separator fails the rule rather than being skipped over, and a `double`, `float`, or `decimal` fails even when it holds a whole number. The other digit rules count the same way.

::: code-group

```csharp [Attribute.cs]
[Digits(int digits)]

[Digits(8)]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Pin)
    .Digits(8);
```

:::

## DigitsBetween

Requires the digit count to be between the inclusive minimum and maximum. A minimum above the maximum throws an `ArgumentOutOfRangeException` when the rules are built.

::: code-group

```csharp [Attribute.cs]
[DigitsBetween(int min, int max)]

[DigitsBetween(8, 12)]
```

```csharp [FluentRule.cs]
RuleFor(x => x.AccountNumber)
    .DigitsBetween(8, 12);
```

:::

## MinDigits

Requires the value to contain at least the provided number of digits.

::: code-group

```csharp [Attribute.cs]
[MinDigits(int min)]

[MinDigits(8)]
```

```csharp [FluentRule.cs]
RuleFor(x => x.AccountNumber)
    .MinDigits(8);
```

:::

## MaxDigits

Allows the value to contain at most the provided number of digits.

::: code-group

```csharp [Attribute.cs]
[MaxDigits(int max)]

[MaxDigits(12)]
```

```csharp [FluentRule.cs]
RuleFor(x => x.AccountNumber)
    .MaxDigits(12);
```

:::

## MultipleOf

Requires the numeric value to be a multiple of the provided number. A divisor of `0` fails every value.

::: code-group

```csharp [Attribute.cs]
[MultipleOf(double value)]

[MultipleOf(5)]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Quantity)
    .MultipleOf(5);
```

:::

## GreaterThan

Requires the value to be greater than the provided number.

::: code-group

```csharp [Attribute.cs]
[GreaterThan(double value)]

[GreaterThan(0)]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Price)
    .GreaterThan(0);
```

:::

## GreaterThanOrEqual

Requires the value to be greater than or equal to the provided number.

::: code-group

```csharp [Attribute.cs]
[GreaterThanOrEqual(double value)]

[GreaterThanOrEqual(18)]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Age)
    .GreaterThanOrEqual(18);
```

:::

## LessThan

Requires the value to be less than the provided number.

::: code-group

```csharp [Attribute.cs]
[LessThan(double value)]

[LessThan(100)]
```

```csharp [FluentRule.cs]
RuleFor(x => x.DiscountPercentage)
    .LessThan(100);
```

:::

## LessThanOrEqual

Requires the value to be less than or equal to the provided number.

::: code-group

```csharp [Attribute.cs]
[LessThanOrEqual(double value)]

[LessThanOrEqual(100)]
```

```csharp [FluentRule.cs]
RuleFor(x => x.DiscountPercentage)
    .LessThanOrEqual(100);
```

:::
