# Conditional Presence Rules

Conditional presence rules apply required, present, missing, or prohibited behavior only when other request fields match a condition, the required and prohibited rules treating a value as empty as [`Required`](./presence#required) does, whitespace-only text included. `If` and `Unless` rules compare the other field with `object.Equals` and no conversion, so strings match case-sensitively, `1` does not match a `long` field, and an enum field needs enum values; a lone `null`, as in `[RequiredIf("Status", null)]` or `.RequiredIf(x => x.Status, null)`, matches only when that field is `null`, so on a non-nullable value-type field an `If` rule never applies and an `Unless` rule always does, and an empty value list throws an `ArgumentOutOfRangeException` when the rules are built. Attribute field names match the declared property name or its JSON name, case-insensitively, and a name matching no property throws an `InvalidOperationException` when the rules are built.

## RequiredIf

Requires a non-empty value when another field equals one of the provided values.

::: code-group

```csharp [Attribute.cs]
[RequiredIf(string field, params object?[]? values)]

[RequiredIf("Status", "scheduled")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.PublishAt)
    .RequiredIf(x => x.Status, "scheduled");
```

:::

## RequiredUnless

Requires a non-empty value unless another field equals one of the provided values.

::: code-group

```csharp [Attribute.cs]
[RequiredUnless(string field, params object?[]? values)]

[RequiredUnless("Status", "draft")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.ApprovalReason)
    .RequiredUnless(x => x.Status, "draft");
```

:::

## RequiredIfAccepted

Requires a non-empty value when another field holds an accepted value: `true`, a number equal to `1`, or the text `yes`, `on`, `1`, or `true` in any case.

::: code-group

```csharp [Attribute.cs]
[RequiredIfAccepted(string field)]

[RequiredIfAccepted("TermsAccepted")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Signature)
    .RequiredIfAccepted(x => x.TermsAccepted);
```

:::

## RequiredIfDeclined

Requires a non-empty value when another field holds a declined value: `false`, a number equal to `0`, or the text `no`, `off`, `0`, or `false` in any case.

::: code-group

```csharp [Attribute.cs]
[RequiredIfDeclined(string field)]

[RequiredIfDeclined("MarketingAccepted")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.DeclineReason)
    .RequiredIfDeclined(x => x.MarketingAccepted);
```

:::

## RequiredWith

Requires a non-empty value when any listed field is non-empty. A listed field holding `null`, an empty or whitespace-only string, or an empty collection counts as absent.

::: code-group

```csharp [Attribute.cs]
[RequiredWith(params string[] fields)]

[RequiredWith("Email", "PhoneNumber")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.ContactName)
    .RequiredWith(x => x.Email, x => x.PhoneNumber);
```

:::

## RequiredWithAll

Requires a non-empty value when every listed field is non-empty. A listed field holding `null`, an empty or whitespace-only string, or an empty collection counts as absent.

::: code-group

```csharp [Attribute.cs]
[RequiredWithAll(params string[] fields)]

[RequiredWithAll("StartsAt", "EndsAt")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Timezone)
    .RequiredWithAll(x => x.StartsAt, x => x.EndsAt);
```

:::

## RequiredWithout

Requires a non-empty value when any listed field is absent. A listed field holding `null`, an empty or whitespace-only string, or an empty collection counts as absent.

::: code-group

```csharp [Attribute.cs]
[RequiredWithout(params string[] fields)]

[RequiredWithout("PhoneNumber")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Email)
    .RequiredWithout(x => x.PhoneNumber);
```

:::

## RequiredWithoutAll

Requires a non-empty value when every listed field is absent. A listed field holding `null`, an empty or whitespace-only string, or an empty collection counts as absent.

::: code-group

```csharp [Attribute.cs]
[RequiredWithoutAll(params string[] fields)]

[RequiredWithoutAll("Email", "PhoneNumber")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.ContactName)
    .RequiredWithoutAll(x => x.Email, x => x.PhoneNumber);
```

:::

## PresentIf

Requires a non-`null` value when another field equals one of the provided values. The value may still be empty unless another rule rejects empty values.

::: code-group

```csharp [Attribute.cs]
[PresentIf(string field, params object?[]? values)]

[PresentIf("Mode", "manual")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.ManualNote)
    .PresentIf(x => x.Mode, "manual");
```

:::

## PresentUnless

Requires a non-`null` value unless another field equals one of the provided values.

::: code-group

```csharp [Attribute.cs]
[PresentUnless(string field, params object?[]? values)]

[PresentUnless("Mode", "automatic")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.ExternalReference)
    .PresentUnless(x => x.Mode, "automatic");
```

:::

## PresentWith

Requires a non-`null` value when any listed field is non-`null`.

::: code-group

```csharp [Attribute.cs]
[PresentWith(params string[] fields)]

[PresentWith("Street", "City")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.AddressLine2)
    .PresentWith(x => x.Street, x => x.City);
```

:::

## PresentWithAll

Requires a non-`null` value when every listed field is non-`null`.

::: code-group

```csharp [Attribute.cs]
[PresentWithAll(params string[] fields)]

[PresentWithAll("Street", "PostalCode")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.AddressNote)
    .PresentWithAll(x => x.Street, x => x.PostalCode);
```

:::

## MissingIf

Requires a `null` value when another field equals one of the provided values.

::: code-group

```csharp [Attribute.cs]
[MissingIf(string field, params object?[]? values)]

[MissingIf("AccountType", "guest")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.BusinessNumber)
    .MissingIf(x => x.AccountType, "guest");
```

:::

## MissingUnless

Requires a `null` value unless another field equals one of the provided values.

::: code-group

```csharp [Attribute.cs]
[MissingUnless(string field, params object?[]? values)]

[MissingUnless("AccountType", "business")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.BusinessNumber)
    .MissingUnless(x => x.AccountType, "business");
```

:::

## MissingWith

Requires a `null` value when any listed field is non-`null`.

::: code-group

```csharp [Attribute.cs]
[MissingWith(params string[] fields)]

[MissingWith("ArchiveReason")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.DeleteReason)
    .MissingWith(x => x.ArchiveReason);
```

:::

## MissingWithAll

Requires a `null` value when every listed field is non-`null`, so the property must be nullable.

::: code-group

```csharp [Attribute.cs]
[MissingWithAll(params string[] fields)]

[MissingWithAll("StartsAt", "EndsAt")]
public bool? PublishImmediately { get; init; }
```

```csharp [FluentRule.cs]
RuleFor(x => x.PublishImmediately)
    .MissingWithAll(x => x.StartsAt, x => x.EndsAt);
```

:::

## ProhibitedIf

Requires an empty or `null` value when another field equals one of the provided values.

::: code-group

```csharp [Attribute.cs]
[ProhibitedIf(string field, params object?[]? values)]

[ProhibitedIf("AccountType", "guest")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.BusinessNumber)
    .ProhibitedIf(x => x.AccountType, "guest");
```

:::

## ProhibitedUnless

Requires an empty or `null` value unless another field equals one of the provided values.

::: code-group

```csharp [Attribute.cs]
[ProhibitedUnless(string field, params object?[]? values)]

[ProhibitedUnless("AccountType", "business")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.BusinessNumber)
    .ProhibitedUnless(x => x.AccountType, "business");
```

:::

## ProhibitedIfAccepted

Requires an empty or `null` value when another field holds an accepted value, as defined for [`RequiredIfAccepted`](#requiredifaccepted).

::: code-group

```csharp [Attribute.cs]
[ProhibitedIfAccepted(string field)]

[ProhibitedIfAccepted("UseDefaultBilling")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.BillingAddress)
    .ProhibitedIfAccepted(x => x.UseDefaultBilling);
```

:::

## ProhibitedIfDeclined

Requires an empty or `null` value when another field holds a declined value, as defined for [`RequiredIfDeclined`](#requiredifdeclined).

::: code-group

```csharp [Attribute.cs]
[ProhibitedIfDeclined(string field)]

[ProhibitedIfDeclined("CustomBillingEnabled")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.CustomBillingAddress)
    .ProhibitedIfDeclined(x => x.CustomBillingEnabled);
```

:::

## Prohibits

Requires every listed field to be empty or `null` when this field is non-empty. Use it for mutually exclusive request options; an empty value on this field passes.

::: code-group

```csharp [Attribute.cs]
[Prohibits(params string[] fields)]

[Prohibits("GiftCardCode")]
```

```csharp [FluentRule.cs]
RuleFor(x => x.CouponCode)
    .Prohibits(x => x.GiftCardCode);
```

:::
