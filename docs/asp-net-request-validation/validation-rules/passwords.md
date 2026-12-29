# Password Rules

Password rules validate the composition of the submitted text; `null` and empty values pass, and a value that is not a string fails. They do not hash passwords, compare stored passwords, or enforce account-specific password history. Use `PasswordSecure` for the normal strict requirement, or combine smaller password rules when the application controls the exact password policy.

## Password

Adds the letters, mixed-case, numbers, and symbols requirements as separate rules, each reporting its own message; pass `false` to skip one. The rules are the same ones the single-requirement rules below add, so combining `Password` with one of them checks that requirement once.

::: code-group

```csharp [Attribute.cs]
[Password(bool letters = true, bool mixed = true, bool numbers = true, bool symbols = true)]

[Password]
[Password(symbols: false)]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Password)
    .Password();

RuleFor(x => x.Pin)
    .Password(false, false, symbols: false);
```

:::

## PasswordLetters

Requires the password to contain at least one letter, in any script. Each UTF-16 character is checked on its own, so a letter outside the Basic Multilingual Plane, such as `𝐀` or `𠀀`, does not count.

::: code-group

```csharp [Attribute.cs]
[PasswordLetters]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Password)
    .PasswordLetters();
```

:::

## PasswordMixed

Requires the password to contain at least one lowercase and one uppercase letter.

::: code-group

```csharp [Attribute.cs]
[PasswordMixed]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Password)
    .PasswordMixed();
```

:::

## PasswordNumbers

Requires the password to contain at least one decimal digit, in any script.

::: code-group

```csharp [Attribute.cs]
[PasswordNumbers]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Password)
    .PasswordNumbers();
```

:::

## PasswordSymbols

Requires the password to contain at least one punctuation or symbol character. Each UTF-16 character is checked on its own, so an emoji does not count as a symbol.

::: code-group

```csharp [Attribute.cs]
[PasswordSymbols]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Password)
    .PasswordSymbols();
```

:::

## PasswordSecure

Requires the password to contain mixed-case letters, at least one number, and at least one symbol.

::: code-group

```csharp [Attribute.cs]
[PasswordSecure]
```

```csharp [FluentRule.cs]
RuleFor(x => x.Password)
    .PasswordSecure();
```

:::
