---
fields:
    - name: Username
      description: The account name to claim. Refused with `UsernameTakenException` when it is already another account's username or email address.
      type: string

    - name: Password
      description: The initial password, at least 8 characters and subject to the `[PasswordSecure]` rule. Hashed before the row is written and never stored as given.
      type: string

    - name: Email
      description: The address to claim, checked for a valid shape by `[Email]`. Refused with `EmailTakenException` when it is already another account's email address or username.
      type: string

    - name: Role
      description: The role the new account gets, written into its access token as a role claim.
      type: string
      default: User

    - name: Permissions
      description: The permissions the new account gets, one token claim each. With app scoping on, a token holds only the values with the `{app}:` prefix of the resolved application, such as `store:products:delete`, without that prefix, and values without a prefix are left out; otherwise every value is written as stored.
      type: 'string[]'
      default: '[]'
---

# CreateUserRequest

Everything an administrator supplies to create an account, including the role and permissions a user must never set for themselves. Public sign-up uses [`RegisterRequest`](./register-request) instead. Its `ToString()` writes `***` in place of `Password`, so logging the record does not leak it.

::: warning
Never bind this model on a route a normal user can reach. `Role` and `Permissions` become claims in the created account's own token, so exposing it publicly lets a caller grant themselves anything.
:::

<FrontmatterDocs/>

## Type signature

```csharp
public sealed record CreateUserRequest
{
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Role { get; set; } = "User";
    public string[] Permissions { get; set; } = [];
}
```
