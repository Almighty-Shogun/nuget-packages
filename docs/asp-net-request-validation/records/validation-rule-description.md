---
fields:
    - name: Rule
      description: The rule name, taken from the attribute without its `Attribute` suffix or type arguments, such as `Min`, or `Enum` for `[Enum<Status>]`.
      type: string

    - name: Arguments
      description: The values the rule was declared with, in constructor order, including unwritten defaults.
      type: 'IReadOnlyList<object?>'
---

# ValidationRuleDescription

One validation rule declared on a request property, as reported by [`IValidationRuleDescriber`](../services/validation-rule-describer). `Rule` is the attribute name without its `Attribute` suffix or type arguments, so `MinAttribute` is reported as `Min` and `EnumAttribute<TEnum>` as `Enum`, the same name the [rule catalogue](../validation-rules/presence) uses.

<FrontmatterDocs/>

## Type signature

```csharp
public sealed record ValidationRuleDescription
{
    public required string Rule { get; init; }
    public required IReadOnlyList<object?> Arguments { get; init; }
}
```
