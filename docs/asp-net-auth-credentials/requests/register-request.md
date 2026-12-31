---
fields:
    - name: Username
      description: The account name to claim. Refused with `UsernameTakenException` when it is already another account's username or email address.
      type: string

    - name: Email
      description: The address to claim, checked for a valid shape by `[Email]`. Refused with `EmailTakenException` when it is already another account's email address or username.
      type: string

    - name: Password
      description: The initial password, at least 8 characters and subject to the `[PasswordSecure]` rule. Hashed before the row is written and never stored as given.
      type: string
---

# RegisterRequest

The three values a user may supply about themselves when signing up, for [`RegisterAsync`](../services/auth-user-service#registerasync). It carries no role or permission field, so a public sign-up cannot grant itself claims and the account keeps the [`AuthUser`](../types/auth-user) defaults. Its `ToString()` writes `***` in place of `Password`, so logging the record does not leak it.

<FrontmatterDocs/>

## Type signature

```csharp
public sealed record RegisterRequest
{
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}
```
