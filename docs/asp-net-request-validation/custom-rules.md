# Custom Rules

Custom rules let validation use application services while still producing the same localized validation error response as built-in rules. Use them for checks that need database access, tenant state, an external service, or application logic that does not belong inside an attribute constructor.

## CustomRule

Adds a custom validation rule backed by dependency injection. A rule type registered in DI is resolved from the request's service provider; an unregistered one is created for each validation with its constructor dependencies resolved from DI, and disposed afterwards. Use the attribute form when the rule can sit directly on a DTO property and keeps the request compact, and the fluent form when it belongs in a [`Validator<TRequest>`](./fluent-validation) chain with other expression-based rules.

The fluent form requires `TRule` to implement `ICustomValidationRule<TRequest, TProperty>` at compile time. The attribute form only requires a class, so a rule type that does not implement the interface for the request and property it sits on throws an `InvalidOperationException` when the request type's rules are built, on its first validation.

::: code-group

```csharp [Attribute.cs]
[CustomRule<UniqueEmailRule>]
public string Email { get; init; } = string.Empty;
```

```csharp [FluentRule.cs]
RuleFor(x => x.Email)
    .CustomRule<UniqueEmailRule>();
```

:::

## Create a custom rule type

Implement `ICustomValidationRule<TRequest, TProperty>` and report a failure by message key through [`ValidationRuleResult`](./records/validation-rule-result). The key is resolved through the message files described on the [Localization](./localization) page; `validation.unique` is not part of the package catalog, so add it to each language's `validation.json`, since a key no file defines is returned as the key itself.

::: code-group

```csharp [Program.cs]
using AlmightyShogun.AspNet.Localization;
using AlmightyShogun.AspNet.RequestValidation;

builder.Services
    .AddMessageLocalization(builder.Configuration)
    .AddAspNetValidation()
    .AddSingleton<UserRepository>();
```

```csharp [UniqueEmailRule.cs]
using AlmightyShogun.AspNet.RequestValidation;

public sealed class UniqueEmailRule(UserRepository userRepository) : ICustomValidationRule<CreateAccountRequest, string>
{
    public async Task<ValidationRuleResult> ValidateAsync(
        CreateAccountRequest request,
        string? value,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(value))
            return ValidationRuleResult.Success();

        bool exists = await userRepository.EmailExistsAsync(value, cancellationToken);

        return exists ? ValidationRuleResult.Failure("validation.unique") : ValidationRuleResult.Success();
    }
}
```

```csharp [UserRepository.cs]
public sealed class UserRepository
{
    private static readonly HashSet<string> _emails = new(StringComparer.OrdinalIgnoreCase) { "admin@example.com" };

    public Task<bool> EmailExistsAsync(string email, CancellationToken cancellationToken) => Task.FromResult(_emails.Contains(email));
}
```

```csharp [CreateAccountRequest.cs]
public sealed class CreateAccountRequest
{
    public string Email { get; init; } = string.Empty;
}
```

```csharp [CreateAccountRequestValidator.cs]
using AlmightyShogun.AspNet.RequestValidation;

public sealed class CreateAccountRequestValidator : Validator<CreateAccountRequest>
{
    protected override void Rules()
    {
        RuleFor(request => request.Email)
            .Required()
            .Email()
            .CustomRule<UniqueEmailRule>();
    }
}
```

:::

## Create a domain-specific attribute

Derive from `CustomRuleAttribute` when an application wants a domain-specific attribute name instead of writing `[CustomRule<TRule>]` everywhere. Its rule type must still implement `ICustomValidationRule<TRequest, TProperty>` for the request and property the attribute sits on.

::: code-group

```csharp [UniqueEmailAttribute.cs]
using AlmightyShogun.AspNet.RequestValidation;

public sealed class UniqueEmailAttribute : CustomRuleAttribute
{
    protected override Type CreateCustomRule() => CustomRule<UniqueEmailRule>();
}
```

```csharp [CreateAccountRequest.cs]
using AlmightyShogun.AspNet.RequestValidation;

public sealed class CreateAccountRequest
{
    [Email]
    [Required]
    [UniqueEmail]
    public string Email { get; init; } = string.Empty;
}
```

:::

## Type signature

```csharp
public interface ICustomValidationRule<in TRequest, in TProperty> where TRequest : class
{
    Task<ValidationRuleResult> ValidateAsync(TRequest request, TProperty? value, CancellationToken cancellationToken = default);
}

public abstract class CustomRuleAttribute : ValidationRuleAttribute
{
    protected CustomRuleAttribute();

    protected abstract Type CreateCustomRule();

    protected static Type CustomRule<TRule>() where TRule : class;
}

public sealed class CustomRuleAttribute<TRule> : CustomRuleAttribute where TRule : class;

public RuleBuilder<TRequest, TProperty> CustomRule<TRule>() where TRule : class, ICustomValidationRule<TRequest, TProperty>;
```
