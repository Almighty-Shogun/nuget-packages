# Composition Rules

Composition rules combine multiple validation paths for the same field. Use them when a value is valid if it satisfies one of several rule sets, such as accepting either an email address or a username.

## AnyOf

Requires at least one configured rule set to pass. Each callback receives an isolated rule builder for the same field, a set passes when every rule in it passes, and when no set passes the individual failures are replaced by one `validation.any-of` failure. `AnyOf` with no rule sets passes. It runs after every presence rule declared on the field outside it, so a missing value reports that presence failure first, and in declaration order among the field's other rules; inside a set the rules run in the order written, a presence rule included, and a failing one fails only that set. It is fluent-only; on an attribute, use [`[CustomRule<TRule>]`](../custom-rules) for custom branching.

```csharp
RuleFor(x => x.Login)
    .AnyOf(rules => rules.Email(), rules => rules.AlphaNumeric().Min(3).Max(32));
```
