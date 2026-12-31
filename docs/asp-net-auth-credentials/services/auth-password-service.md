# AuthPasswordService

Changes a signed-in user's password and runs the forgot-password flow. Application code depends on `IAuthPasswordService`, which is not generic: it works from the public identifier or the reset token rather than from a user entity. Both flows revoke the user's sessions, spend the outstanding reset token, retire every sign-in still waiting on a second factor and every unused email-change link, and refuse a sign-in still running against the old password, so a password that has just changed leaves no old session, reset link, email-change link, or half-finished sign-in working.

## ChangePasswordAsync

Verifies the current password, then replaces it. Passing the caller's own refresh token as `currentRefreshToken` leaves that one session alive, so the user stays signed in on the browser they changed it from; passing nothing ends every session. The outstanding reset token is spent as well. While [lockout](../configuration) is enabled, the attempt is counted against the same budget sign-ins use before the current password is verified: a wrong current password stays counted, a locked account is refused even for the correct password, and a completed change clears the run.

Throws [`InvalidCredentialsException`](../exceptions#invalidcredentialsexception) when no user has that identifier or the current password is wrong, [`PasswordMismatchException`](../exceptions#passwordmismatchexception) when the confirmation differs from the new password, which request validation already rejects when it is wired in, [`PasswordReusedException`](../exceptions#passwordreusedexception) when the new password verifies against the one already stored, and [`AccountLockedException`](../exceptions#accountlockedexception) while a lockout is in force. Every failure except a wrong current password gives the counted attempt back.

A concurrency conflict with another write to the user's rows, such as a refresh on one of their other sessions, makes the change start over. It is retried a bounded number of times and then throws [`ConcurrentSessionUpdateException`](../exceptions#concurrentsessionupdateexception), having written nothing; with lockout enabled it is also thrown when concurrent attempts kept the attempt from being counted. Another request writing the password itself is recognised the same way, and the attempt that follows verifies against the hash then stored: a sign-in that only rehashed the same password lets it succeed, while a password changed to another value ends in `InvalidCredentialsException`.

```csharp
using Microsoft.AspNetCore.Mvc;
using AlmightyShogun.AspNet.Auth;
using AlmightyShogun.AspNet.Auth.Credentials;

[ApiController]
[Route("auth/password")]
public sealed class PasswordController(IAuthPasswordService passwords) : ControllerBase
{
    [HttpPost("change")]
    public async Task<IActionResult> Change(ChangePasswordRequest request)
    {
        Guid identifier = User.GetCurrentUserId();
        string currentRefreshToken = Request.GetRefreshTokenCookie();

        await passwords.ChangePasswordAsync(identifier, request, currentRefreshToken);

        return NoContent();
    }
}
```

### Type signature

```csharp
public Task ChangePasswordAsync(
    Guid identifier,
    ChangePasswordRequest request,
    string? currentRefreshToken = null,
    CancellationToken cancellationToken = default
);
```

## RequestForgotPasswordAsync

Issues a reset token for the account with that email address and returns it in plain text for the application to email. Only its hash is stored, so this return value is the single opportunity to send it. A user holds one reset token at a time, so issuing a new one replaces the previous link, and the token is written in a serializable transaction of its own, retried a bounded number of times on a concurrency conflict.

Returns `null` when no account has that address, and also when a database failure kept the token from being written, which is logged as an error and answers exactly as an unknown address does; any other exception propagates. Every outcome is held to [`ForgotPasswordMinimumMilliseconds`](../configuration), so the time taken says nothing about whether the address exists. The token expires after [`PasswordResetMinutes`](../configuration). `requestIpAddress` is stored on the [`PasswordResetToken`](../types/password-reset-token) for auditing.

::: danger
The endpoint must answer identically whether or not the address existed. Returning `NotFound()` for `null` and `Ok()` for a token tells an attacker which addresses are registered, so reply with the same status and body in both cases, such as `Ok()` and a message saying a link has been sent if the address is registered.
:::

```csharp
using AlmightyShogun.AspNet.Core;
using AlmightyShogun.AspNet.Auth.Credentials;

string? resetToken = await passwords.RequestForgotPasswordAsync(request, httpContext.GetIpAddress());

if (resetToken is not null)
    await passwordResetMailer.SendAsync(request.Email, resetToken);
```

### Type signature

```csharp
public Task<string?> RequestForgotPasswordAsync(
    ForgotPasswordRequest request,
    string? requestIpAddress = null,
    CancellationToken cancellationToken = default
);
```

## CompleteForgotPasswordAsync

Redeems a reset token, sets the new password, and marks the token spent. Every session is revoked, and every sign-in still waiting on a second factor and every unused email-change link retired. The token identifies the user, so no signed-in caller is needed.

Throws [`InvalidPasswordResetTokenException`](../exceptions#invalidpasswordresettokenexception) when the token is unknown, already spent, expired, or replaced by a newer request, and also when a concurrent request spends or replaces it first, since the token is claimed with a guarded update rather than on the strength of the read that found it. [`PasswordMismatchException`](../exceptions#passwordmismatchexception) covers a confirmation that differs when request validation is not wired in, and [`PasswordReusedException`](../exceptions#passwordreusedexception) a new password that is the one already stored.

A concurrency conflict with another write to the user's rows, such as a refresh on one of their sessions, makes the reset start over. It is retried a bounded number of times and then throws [`ConcurrentSessionUpdateException`](../exceptions#concurrentsessionupdateexception), leaving the token unspent and the link still usable.

```csharp
using AlmightyShogun.AspNet.Auth.Credentials;

await passwords.CompleteForgotPasswordAsync(request);
```

### Type signature

```csharp
public Task CompleteForgotPasswordAsync(CompleteForgotPasswordRequest request, CancellationToken cancellationToken = default);
```
