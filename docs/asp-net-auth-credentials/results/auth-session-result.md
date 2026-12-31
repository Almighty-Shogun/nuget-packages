---
fields:
    - name: AccessToken
      description: The signed JWT to return to the client. Its lifetime comes from [`AccessTokenMinutes`](/asp-net-auth/configuration).
      type: string

    - name: RefreshToken
      description: The refresh token in plain text, the only copy that will ever exist; only its hash is stored. Treat it as an opaque string and keep it whole. Put it in the refresh-token cookie rather than the response body.
      type: string

    - name: User
      description: The authenticated user. After a sign-in, a two-factor completion, or a refresh it is read by a tracking query on the application's context once the package has committed, so the navigations that context includes automatically are tracked and changes to them save with its own `SaveChangesAsync`. A user that context already tracks is returned as that same instance, with the stored values of every property not modified there; a user its query filter hides is attached without its navigations. After registration it is the instance that was passed in, tracked the same way, and after [`CreateSessionAsync`](../services/auth-session-service#createsessionasync) the instance that was passed in, as it was. It is the database entity and serializes with the password hash, the surrogate key, and any loaded sessions, so map it to a DTO before returning it.
      type: TUser
---

# AuthSessionResult

What every flow that establishes a session returns: [`RegisterAsync`](../services/auth-user-service#registerasync), [`CompleteTwoFactorLoginAsync`](../services/auth-user-service#completetwofactorloginasync), [`RefreshSessionAsync`](../services/auth-session-service#refreshsessionasync), and [`CreateSessionAsync`](../services/auth-session-service#createsessionasync). A sign-in that opens one without a second factor carries it on [`AuthLoginResult.Session`](./auth-login-result).

::: danger
`User` is the database entity. Never return it from an endpoint: it serializes with the password hash, the surrogate key, and any loaded sessions. Map it to a DTO that exposes only the fields the client needs.
:::

<FrontmatterDocs/>

## Type signature

```csharp
public sealed class AuthSessionResult<TUser> where TUser : AuthUser
{
    public required string AccessToken { get; init; }
    public required string RefreshToken { get; init; }
    public required TUser User { get; init; }
}
```
