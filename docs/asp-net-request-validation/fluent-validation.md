# Fluent Validation

`Validator<TRequest>` declares the rules of one request type in code: derive from it and override `Rules`, which the package calls on the first validation of that type and caches. Use it when validation needs expression-based field references, grouped alternatives, custom DI-backed rules, or a rule chain that is easier to read than stacking attributes on a property; every rule is listed with its attribute and fluent form under [Validation Rules](./validation-rules/presence). A validator needs no registration of its own, since [`AddAspNetValidation`](./extensions/add-asp-net-validation) scans for validators and pairs each one with the request it names.

## Usage

::: code-group

```csharp [CreateAccountRequest.cs]
public sealed class CreateAccountRequest
{
    public string Email { get; init; } = string.Empty;
    public string Password { get; init; } = string.Empty;
    public string PasswordConfirmation { get; init; } = string.Empty;
    public string[] Roles { get; init; } = [];
}
```

```csharp [CreateAccountRequestValidator.cs]
using AlmightyShogun.AspNet.RequestValidation;

public sealed class CreateAccountRequestValidator : Validator<CreateAccountRequest>
{
    protected override void Rules()
    {
        RuleFor(x => x.Email)
            .Required()
            .Email()
            .Max(120);

        RuleFor(x => x.Password)
            .Required()
            .PasswordSecure()
            .Confirmed(x => x.PasswordConfirmation);

        RuleFor(x => x.Roles)
            .Array()
            .Distinct();
    }
}
```

:::

## Rules and attributes are combined

A request may carry attributes and have a validator. Both sets are merged per field, with the attribute rules first, and a constraint declared in both places is checked once rather than reported twice. After merging, the presence rules, plain and conditional, run before every other rule on the field, and checking a field stops at its first failure.

::: code-group

```csharp [NoteRequest.cs]
using AlmightyShogun.AspNet.RequestValidation;

public sealed class NoteRequest
{
    [Email]
    [Required]
    public string Email { get; init; } = string.Empty;

    public string? Note { get; init; }
}
```

```csharp [NoteRequestValidator.cs]
using AlmightyShogun.AspNet.RequestValidation;

public sealed class NoteRequestValidator : Validator<NoteRequest>
{
    protected override void Rules() => RuleFor(x => x.Note).Max(500);
}
```

:::

## Rules cannot depend on a request instance

`Rules` runs once for the request type and the result is cached for the life of the process, so it must not branch on the values of any one request. A validator holds no request, which makes that a compile error rather than a bug that only shows on the second request. A validator takes no dependencies and needs a public parameterless constructor; [`AddAspNetValidation`](./extensions/add-asp-net-validation) throws for one that has none. A rule that needs services belongs in a [custom rule](./custom-rules), which is resolved on each validation.

```csharp
protected override void Rules()
{
    // Does not compile: there is no request instance to read.
    if (IsCompany) RuleFor(x => x.CompanyName).Required();

    // Correct: the requirement itself is conditional.
    RuleFor(x => x.CompanyName).RequiredIf(x => x.IsCompany, true);
}
```

## Only direct property reads

`RuleFor` accepts a property read straight off the request. A nested read throws when the rules are built, on the first validation of the request type. A conversion the compiler inserts, such as a value type read through an `object` selector, is unwrapped and accepted; any other operator applied to the property is refused the same way a nested read is.

```csharp
RuleFor(x => x.Email);        // fine
RuleFor(x => x.User.Email);   // throws ArgumentOutOfRangeException
RuleFor(x => !x.IsActive);    // throws ArgumentOutOfRangeException
```

## One validator per request

Two validators naming the same request type make [`AddAspNetValidation`](./extensions/add-asp-net-validation) throw an `InvalidOperationException`, so neither silently wins. A validator for a base request does not cover a type derived from it, since its rules are expressions over the base.

## Type signature

```csharp
public abstract class Validator<TRequest> where TRequest : class
{
    protected abstract void Rules();

    protected RuleBuilder<TRequest, TProperty> RuleFor<TProperty>(Expression<Func<TRequest, TProperty>> expression);
}
```
