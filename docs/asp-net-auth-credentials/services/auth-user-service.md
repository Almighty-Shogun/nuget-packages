# AuthUserService

Signs users in and creates new accounts. Application code depends on `IAuthUserService<TUser>`, whose session-creating paths return an [`AuthSessionResult<TUser>`](../results/auth-session-result) carrying the access token, the refresh token, and the user. When no user matches a login identifier, the password is still verified against a throwaway hash before the failure is thrown, so response timing does not reveal which identifiers exist.

## LoginAsync

Matches `Identifier` against both username and email and verifies the password, returning an [`AuthLoginResult<TUser>`](../results/auth-login-result). A user with no enabled two-factor enrolment gets a refresh-token session for the resolved application; a user with one gets a challenge instead, and no session is opened and no token minted. The stored hash is upgraded in place when ASP.NET Core's password hasher reports an outdated format, written only while the hash that verified is still the one stored. Whether usernames and emails match case-insensitively depends on the database collation: MySQL and MariaDB ignore case by default, PostgreSQL and SQLite do not.

Throws [`InvalidCredentialsException`](../exceptions#invalidcredentialsexception) when the identifier matches nothing, the password is wrong, or the password changed while the sign-in ran, so a password change or reset that commits first refuses it while a concurrent sign-in that only rehashed the same password does not, [`AccountLockedException`](../exceptions#accountlockedexception) while a lockout is in force, [`UnknownAppException`](/asp-net-auth/exceptions#unknownappexception) when app scoping is on and this request's host maps to no configured application, [`AccountDisabledException`](../exceptions#accountdisabledexception) for a deactivated account, and [`ConcurrentSessionUpdateException`](../exceptions#concurrentsessionupdateexception) when reserving the lockout attempt or writing the session or challenge still loses to concurrent sign-ins after a bounded number of retries. The disabled check runs after the password check, so it cannot be used to probe for accounts. Sign-ins of one user take that user's row in their transaction, so they run one after the other.

While [lockout](../configuration) is enabled, an attempt is counted before the password is verified, so the limit bounds attempts made at once as well as attempts made one after another. The run is cleared only once the sign-in finishes, so a user who owes a second factor keeps their count until [`CompleteTwoFactorLoginAsync`](#completetwofactorloginasync) succeeds, and the codes tried against that challenge spend what is left of the same budget. Issuing a challenge and every failure except an incorrect password give that one attempt back, while earlier failures stay counted, so correct passwords never lock the account on their own.

::: danger
`User` on every result these methods return is the database entity. Never return it from an endpoint: it serializes with the password hash, the surrogate key, and any loaded sessions. Map it to a DTO that exposes only the fields the client needs.
:::

```csharp
using Microsoft.AspNetCore.Mvc;
using AlmightyShogun.AspNet.Auth;
using AlmightyShogun.AspNet.Auth.Credentials;

public sealed class LoginController(IAuthUserService<AppUser> authUsers) : ControllerBase
{
    public async Task<IActionResult> Login(LoginRequest request)
    {
        AuthLoginResult<AppUser> result = await authUsers.LoginAsync(request, HttpContext);

        if (result.RequiresTwoFactor)
            return Accepted(new { challenge = result.Challenge });

        Response.SetRefreshTokenCookie(result.Session.RefreshToken, 30);

        return Ok(new { accessToken = result.Session.AccessToken });
    }
}
```

### Type signature

```csharp
public Task<AuthLoginResult<TUser>> LoginAsync(LoginRequest request, HttpContext context, CancellationToken cancellationToken = default);
```

## CompleteTwoFactorLoginAsync

Finishes a sign-in that [`LoginAsync`](#loginasync) stopped at the second factor, opening the session only once the code verifies. It takes a [`CompleteTwoFactorLoginRequest`](../requests/complete-two-factor-login-request), whose `Code` is tried as a TOTP code first and as a recovery code second. The application is resolved from this request's host and has to match the one recorded on the challenge, so the session ends up scoped to the application the password was sent to. The challenge is spent on success, so it cannot be presented twice.

Throws [`InvalidTwoFactorChallengeException`](../exceptions#invalidtwofactorchallengeexception) when the challenge is unknown, already spent, past its expiry, issued through a different application, or retired by a password change or reset or by a later sign-in, none of which are distinguished, [`UnknownAppException`](/asp-net-auth/exceptions#unknownappexception) when app scoping is on and this request's host maps to no configured application, [`AccountDisabledException`](../exceptions#accountdisabledexception) for an account deactivated since the password verified, [`InvalidTwoFactorCodeException`](../exceptions#invalidtwofactorcodeexception) when the code is refused or the enrolment was disabled after the challenge was issued, [`InvalidCredentialsException`](../exceptions#invalidcredentialsexception) when a password change commits while the completion runs or the user no longer exists, and [`AccountLockedException`](../exceptions#accountlockedexception) while a lockout is in force or the user's codes are blocked, before the code is checked and before the challenge is spent. A refused code leaves the challenge unspent, so a mistyped one can be corrected without sending the password again. Wrong codes, TOTP and recovery codes alike, count toward a limit per user, also with lockout disabled, that is shared with [`VerifyAsync`](./auth-two-factor-service#verifyasync) and kept across sign-ins and challenges: after five wrong codes in a row every code is refused for 15 minutes with `AccountLockedException`, whose `LockoutEnd` is the end of that block, without the code being checked. The challenge stays valid while the codes are blocked, a correct code resets the count, and once the 15 minutes have passed the count starts again. Each guess is counted before the code is checked, and every failure except a rejected code gives it back. A deadlock while the challenge or code is claimed, or a concurrency conflict while the session is written, is retried a bounded number of times and then throws [`ConcurrentSessionUpdateException`](../exceptions#concurrentsessionupdateexception), leaving the code and challenge unspent.

While [lockout](../configuration) is enabled, a wrong code costs a lockout attempt, so repeated guesses lock the account at [`LockoutOptions.MaxFailedAttempts`](../configuration), and a run of password failures carried into this prompt is cleared only when the session is created. Every failure except a rejected code gives that one attempt back while earlier failures stay counted.

```csharp
using Microsoft.AspNetCore.Mvc;
using AlmightyShogun.AspNet.Auth;
using AlmightyShogun.AspNet.Auth.Credentials;

public sealed class TwoFactorLoginController(IAuthUserService<AppUser> authUsers) : ControllerBase
{
    public async Task<IActionResult> CompleteLogin(CompleteTwoFactorLoginRequest request)
    {
        AuthSessionResult<AppUser> result = await authUsers.CompleteTwoFactorLoginAsync(request, HttpContext);

        Response.SetRefreshTokenCookie(result.RefreshToken, 30);

        return Ok(new { accessToken = result.AccessToken });
    }
}
```

### Type signature

```csharp
public Task<AuthSessionResult<TUser>> CompleteTwoFactorLoginAsync(
    CompleteTwoFactorLoginRequest request,
    HttpContext context,
    CancellationToken cancellationToken = default
);
```

## CreateUserAsync

Creates a user without signing anyone in, for administrator-created accounts, imports, and seed data. The plain-text password is hashed before the row is written and is never stored as given, and the user and the new entities reachable from it are inserted through a context of the package's own, without a transaction; entities the application's context tracks as stored are not inserted again. A user the application's context tracks as added is inserted once and becomes `Unchanged` there with its generated key, and stays `Added` when the call fails. The instance passed in is returned, tracked by the application's context with the navigations that context includes automatically, so changes to them save with its own `SaveChangesAsync`.

Throws [`UsernameTakenException`](../exceptions#usernametakenexception) when the username is already another account's username or email, and [`EmailTakenException`](../exceptions#emailtakenexception) when the email is already another account's email or username, since login matches its identifier against both columns. The comparisons run under the database's own collation, so give the username and email columns a case-insensitive one unless two accounts differing only in casing are acceptable. Two requests claiming the same value at once both pass that check; the unique index refuses the second, which then throws the same `UsernameTakenException` or `EmailTakenException`. Any other failed insert throws EF Core's `DbUpdateException`.

```csharp
using AlmightyShogun.AspNet.Auth.Credentials;

public sealed class AdminUserService(IAuthUserService<AppUser> authUsers)
{
    public Task<AppUser> CreateAsync(CreateUserRequest request) => authUsers.CreateUserAsync(new AppUser
    {
        Role = request.Role,
        Email = request.Email,
        Username = request.Username,
        Permissions = request.Permissions
    }, request.Password);
}
```

### Type signature

```csharp
public Task<TUser> CreateUserAsync(TUser user, string password, CancellationToken cancellationToken = default);
```

## RegisterAsync

Creates a user and signs them in immediately, for a public sign-up endpoint. It performs the same uniqueness checks and the same hashing as [`CreateUserAsync`](#createuserasync), then creates a session scoped to the resolved application, both in one transaction. When a retrying execution strategy replays that transaction, the user and the new entities reachable from it are inserted again with new keys, and a registration that fails resets their generated keys. A user the application's context tracks as added becomes `Unchanged` there with its generated key once the transaction commits, and stays `Added` when the registration fails. The instance passed in is returned as `User`, tracked as `CreateUserAsync` leaves it, and `user.Sessions` does not hold the new session unless the application's context includes `Sessions` automatically.

Throws [`UnknownAppException`](/asp-net-auth/exceptions#unknownappexception) when app scoping is on and this request's host maps to no configured application, resolved before the user is inserted, so an unmapped host creates no account at all, and [`UsernameTakenException`](../exceptions#usernametakenexception) or [`EmailTakenException`](../exceptions#emailtakenexception) as `CreateUserAsync` does, also when a concurrent registration claims the value first. Build the entity from a [`RegisterRequest`](../requests/register-request) rather than binding a client payload onto it: `Role` and `Permissions` are ordinary properties on the entity, so anything a client can set there becomes claims in its own access token.

```csharp
using Microsoft.AspNetCore.Mvc;
using AlmightyShogun.AspNet.Auth;
using AlmightyShogun.AspNet.Auth.Credentials;

public sealed class RegisterController(IAuthUserService<AppUser> authUsers) : ControllerBase
{
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        AppUser user = new()
        {
            Email = request.Email,
            Username = request.Username
        };

        AuthSessionResult<AppUser> result = await authUsers.RegisterAsync(user, request.Password, HttpContext);

        Response.SetRefreshTokenCookie(result.RefreshToken, 30);

        return Ok(new { accessToken = result.AccessToken });
    }
}
```

### Type signature

```csharp
public Task<AuthSessionResult<TUser>> RegisterAsync(
    TUser user,
    string password,
    HttpContext context,
    CancellationToken cancellationToken = default
);
```
