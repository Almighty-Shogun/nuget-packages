# String Rules

String rules validate textual content and text containment. `null` and empty values pass, and a value that is not a string fails, except where a rule accepts a collection; use [Types and Files](./types-and-files) when the value must specifically be a string. Matching is ordinal and case-sensitive, and a rule given an empty value list throws an `ArgumentOutOfRangeException` when the rules are built.

## Alpha

Requires the value to contain only Unicode letters, letters outside the Basic Multilingual Plane included.

::: code-group

```csharp [Attribute.cs]
[Alpha]
```

```csharp [FluentRule.cs]
RuleFor(x => x.FirstName)
    .Alpha();
```

:::

## AlphaNumeric

Requires the value to contain only Unicode letters and digits, those outside the Basic Multilingual Plane included.

::: code-group

```csharp [Attribute.cs]
[AlphaNumeric]
```

```csharp [FluentRule.cs]
RuleFor(x => x.ReferenceCode)
    .AlphaNumeric();
```

:::

## AlphaDash

Requires the value to contain only Unicode letters, digits, dashes, and underscores. Use it for slugs, handles, and similar identifier-style text.

::: code-group

```csharp [Attribute.cs]
[AlphaDash]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Slug)
    .AlphaDash();
```

:::

## Ascii

Requires the value to contain only single-byte ASCII characters.

::: code-group

```csharp [Attribute.cs]
[Ascii]
```

```csharp [FluentRule.cs]
RuleFor(x => x.LegacyCode)
    .Ascii();
```

:::

## Lowercase

Requires the text value to already be lowercase, and to contain at least one character that has a case. Each character is judged by its case mapping, so digits and punctuation neither pass nor fail it on their own, `abc-1` passing while `123` does not; a character that lowercasing changes, such as `Ⓐ` or `Ⅰ`, fails it, and so does a titlecase letter such as `ǅ`.

::: code-group

```csharp [Attribute.cs]
[Lowercase]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Username)
    .Lowercase();
```

:::

## Uppercase

Requires the text value to already be uppercase, and to contain at least one character that has a case. Each character is judged by its case mapping, so digits and punctuation neither pass nor fail it on their own, `ABC-1` passing while `123` does not; a character that uppercasing changes, such as `ⓐ` or `ⅰ`, fails it, and so does a titlecase letter such as `ǅ`.

::: code-group

```csharp [Attribute.cs]
[Uppercase]
```

```csharp [FluentRule.cs]
RuleFor(x => x.CountryCode)
    .Uppercase();
```

:::

## StartsWith

Requires the text value to start with one of the provided prefixes.

::: code-group

```csharp [Attribute.cs]
[StartsWith(params string[] values)]

[StartsWith("ORD-", "INV-")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.OrderNumber)
    .StartsWith("ORD-", "INV-");
```

:::

## EndsWith

Requires the text value to end with one of the provided suffixes.

::: code-group

```csharp [Attribute.cs]
[EndsWith(params string[] values)]

[EndsWith(".jpg", ".png")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.FileName)
    .EndsWith(".jpg", ".png");
```

:::

## Contains

Requires the text to contain one of the provided values. A collection passes when one element, converted with `ToString`, equals a provided value exactly.

::: code-group

```csharp [Attribute.cs]
[Contains(params string[] values)]

[Contains("admin", "editor")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Roles)
    .Contains("admin", "editor");
```

:::

## DoesNotStartWith

Rejects text that starts with one of the provided prefixes.

::: code-group

```csharp [Attribute.cs]
[DoesNotStartWith(params string[] values)]

[DoesNotStartWith("admin", "system")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Username)
    .DoesNotStartWith("admin", "system");
```

:::

## DoesNotEndWith

Rejects text that ends with one of the provided suffixes.

::: code-group

```csharp [Attribute.cs]
[DoesNotEndWith(params string[] values)]

[DoesNotEndWith(".tmp", ".bak")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.FileName)
    .DoesNotEndWith(".tmp", ".bak");
```

:::

## DoesNotContain

Rejects text containing one of the provided values. A collection fails when one element, converted with `ToString`, equals a provided value exactly.

::: code-group

```csharp [Attribute.cs]
[DoesNotContain(params string[] values)]

[DoesNotContain("password", "secret")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.DisplayName)
    .DoesNotContain("password", "secret");
```

:::
