# Presence Rules

Presence rules control whether a field must hold a value, be non-`null` even when empty, be `null`, or be empty. They run before every other rule on the field, and checking a field stops at its first failure, so a missing value reports a presence error rather than a format, size, or comparison failure. For [`Required`](#required), [`Filled`](#filled), and [`Prohibited`](#prohibited), an empty value is `null`, a string that is empty or only whitespace, an empty collection of any kind, or a zero-length uploaded file.

## Required

Requires a non-empty value. It fails for `null`, an empty or whitespace-only string, an empty collection, and a zero-length uploaded file.

::: code-group

```csharp [Attribute.cs]
[Required]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Email)
    .Required();
```

:::

## Filled

Requires a non-empty value when the value is not `null`. A `null` value passes, while an empty or whitespace-only string, an empty collection, or a zero-length file fails.

::: code-group

```csharp [Attribute.cs]
[Filled]
```

```csharp [FluentRule.cs]
RuleFor(x => x.DisplayName)
    .Filled();
```

:::

## Present

Requires the bound value to be non-`null`, allowing it to be empty. It tests the bound property, not the payload: a JSON `null` counts as missing, and a property with a non-`null` initializer counts as present even when the client omits it.

::: code-group

```csharp [Attribute.cs]
[Present]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Bio)
    .Present();
```

:::

## Missing

Requires the bound value to be `null`. It tests the bound property, not the payload: an explicit JSON `null` passes, and a property with a non-`null` initializer fails whenever the client omits it, so declare the property nullable without an initializer.

::: code-group

```csharp [Attribute.cs]
[Missing]
```

```csharp [FluentRule.cs]
RuleFor(x => x.InternalRole)
    .Missing();
```

:::

## Prohibited

Rejects a non-empty value. `null`, an empty or whitespace-only string, an empty collection, and a zero-length file pass.

::: code-group

```csharp [Attribute.cs]
[Prohibited]
```

```csharp [FluentRule.cs]
RuleFor(x => x.LegacyPassword)
    .Prohibited();
```

:::
