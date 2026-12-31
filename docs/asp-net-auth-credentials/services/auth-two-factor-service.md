# AuthTwoFactorService

Enrols a user in TOTP two-factor authentication and verifies their codes. Application code depends on `IAuthTwoFactorService<TUser>`; the shared secret is encrypted with ASP.NET Core data protection and the recovery codes are stored only as hashes.

::: warning
Nothing is required of an account until [`CompleteEnrolmentAsync`](#completeenrolmentasync) turns two-factor on. From then on, [`LoginAsync`](./auth-user-service#loginasync) no longer opens a session on the password alone and demands a code through [`CompleteTwoFactorLoginAsync`](./auth-user-service#completetwofactorloginasync); there is no per-sign-in way past it other than [disabling](#disableasync) the enrolment.
:::

## BeginEnrolmentAsync

Generates a secret, stores it encrypted as a pending enrolment, and returns it alongside an `otpauth://` URI to render as a QR code. Calling it again discards the previous pending secret and offers a fresh one, so only the newest QR code can be confirmed; concurrent first requests of one user share one enrolment, whose pending secret the last of them sets.

A second factor already in force is left untouched, codes and all, until [`CompleteEnrolmentAsync`](#completeenrolmentasync) verifies a code against the pending secret, so abandoning enrolment halfway changes nothing. Re-enrolling an account that already has two-factor on does not ask for the current factor, and [`DisableAsync`](#disableasync) checks nothing itself, so an endpoint that exposes either should confirm the user first, for example by asking for the password. The pending secret stops being confirmable [`TwoFactorOptions.PendingSecretMinutes`](../configuration) after it was issued. `issuer` is the label an authenticator app shows, and is ignored when [`TwoFactorOptions.Issuer`](../configuration) is set. Throws [`InvalidCredentialsException`](../exceptions#invalidcredentialsexception) when the identifier matches no account, and [`ConcurrentSessionUpdateException`](../exceptions#concurrentsessionupdateexception) when concurrent first requests keep the enrolment from being written after a bounded number of retries.

```csharp
using Microsoft.AspNetCore.Mvc;
using AlmightyShogun.AspNet.Auth;
using Microsoft.AspNetCore.Authorization;
using AlmightyShogun.AspNet.Auth.Credentials;

[ApiController]
[Authorize]
[Route("auth/two-factor")]
public sealed class TwoFactorController(IAuthTwoFactorService<AppUser> twoFactor) : ControllerBase
{
    [HttpPost("begin")]
    public async Task<ActionResult<AuthTwoFactorResult>> Begin(CancellationToken cancellationToken)
        => Ok(await twoFactor.BeginEnrolmentAsync(User.GetCurrentUserId(), "Example", cancellationToken));
}
```

### Type signature

```csharp
public Task<AuthTwoFactorResult> BeginEnrolmentAsync(Guid identifier, string issuer, CancellationToken cancellationToken = default);
```

## CompleteEnrolmentAsync

Verifies a code against the pending secret, promotes it to the secret in force, turns two-factor on, and returns freshly generated recovery codes, replacing any earlier set. Promotion, code replacement, and enabling happen in one transaction, so a half-applied enrolment cannot leave an account with no working factor. Only hashes of the recovery codes are kept, so these are shown to the user once and cannot be produced again; how many are issued is set by [`TwoFactorOptions.RecoveryCodeCount`](../configuration).

Throws [`InvalidCredentialsException`](../exceptions#invalidcredentialsexception) when the identifier matches no account, and [`InvalidTwoFactorCodeException`](../exceptions#invalidtwofactorcodeexception) when the code is wrong, when there is no pending enrolment to complete, when the pending secret has expired, and when a concurrent completion enabled the enrolment first. A concurrency conflict the database reports is retried a bounded number of times and then throws [`ConcurrentSessionUpdateException`](../exceptions#concurrentsessionupdateexception), having written nothing.

```csharp
using AlmightyShogun.AspNet.Auth;
using AlmightyShogun.AspNet.Auth.Credentials;

IReadOnlyList<string> recoveryCodes = await twoFactor.CompleteEnrolmentAsync(User.GetCurrentUserId(), code);
```

### Type signature

```csharp
public Task<IReadOnlyList<string>> CompleteEnrolmentAsync(Guid identifier, string code, CancellationToken cancellationToken = default);
```

## VerifyAsync

Checks a submitted value as a TOTP code first and as a recovery code second, spending the recovery code when it matches. Both are claimed with a guarded update, so two requests presenting the same code at once cannot both be accepted, and a TOTP code from a time step already used is refused. A claim the database rolls back as a deadlock victim is retried a bounded number of times and then throws [`ConcurrentSessionUpdateException`](../exceptions#concurrentsessionupdateexception), and a claim that fails with any exception gives back the lockout attempt and the guess it reserved.

Returns `false` for a wrong code, an unreadable secret, a recovery code that was already spent, and an enrolment that was begun but never confirmed, so the caller decides how to report it. A user with no enrolment row at all throws [`InvalidTwoFactorCodeException`](../exceptions#invalidtwofactorcodeexception), and an unknown identifier throws [`InvalidCredentialsException`](../exceptions#invalidcredentialsexception), so call this only for a user you have already established is enrolled. [`CompleteTwoFactorLoginAsync`](./auth-user-service#completetwofactorloginasync) checks codes the same way to finish a sign-in.

Wrong codes, TOTP and recovery codes alike, count toward a limit per user that this method shares with `CompleteTwoFactorLoginAsync`, whether lockout is enabled or not. The guess is counted before the code is checked: after five wrong codes in a row every code is refused for 15 minutes with [`AccountLockedException`](../exceptions#accountlockedexception), whose `LockoutEnd` is the end of that block, without the code being checked. An accepted code resets the count, a failure other than a wrong code gives the guess back, and once the 15 minutes have passed the count starts again.

While [`LockoutOptions.Enabled`](../configuration) is set, the attempt is reserved against the same failure budget the password uses before the code is checked, so a wrong code costs a lockout attempt, repeated guesses lock the account at [`LockoutOptions.MaxFailedAttempts`](../configuration), and `AccountLockedException` is thrown while a lockout is in force, even for a valid code. Concurrent attempts that keep the lockout attempt or the guess from being reserved end in `ConcurrentSessionUpdateException` after a bounded number of retries. An accepted code clears the whole run, and an enrolment that is not enabled is refused before anything is reserved. The reservations are written in database statements of its own, through a context of the package's own, so a transaction of the application's context neither includes nor undoes them; calling this while that context has a transaction open, or inside an ambient `TransactionScope`, throws `InvalidOperationException`.

```csharp
using AlmightyShogun.AspNet.Auth.Credentials;

bool accepted = await twoFactor.VerifyAsync(identifier, code);
```

### Type signature

```csharp
public Task<bool> VerifyAsync(Guid identifier, string code, CancellationToken cancellationToken = default);
```

## DisableAsync

Deletes the enrolment along with every recovery code, returning the account to password-only sign-in; enabling it again needs a new enrolment. A user with no enrolment is not an error and nothing is written. An identifier matching no account throws [`InvalidCredentialsException`](../exceptions#invalidcredentialsexception). Nothing about the caller is checked, so confirm the user first, for example by asking for the password.

```csharp
using AlmightyShogun.AspNet.Auth;
using AlmightyShogun.AspNet.Auth.Credentials;

await twoFactor.DisableAsync(User.GetCurrentUserId());
```

### Type signature

```csharp
public Task DisableAsync(Guid identifier, CancellationToken cancellationToken = default);
```
