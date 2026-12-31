# AuthEmailService

Owns the address on an account: it issues and redeems the tokens that prove an address belongs to the user holding it, and writes a new address once the user has proved it. Application code depends on `IAuthEmailService`, which is not generic: it works from the public identifier or the token rather than from a user entity. Nothing here sends mail, and redemption records the proof on [`EmailVerifiedAt`](../types/auth-user) without ever acting on it, so whether an unverified account may sign in stays your own check.

## RequestVerificationAsync

Issues a [`Registration`](../types/email-verification-purpose) token for the address the user already holds and returns it in plain text for the application to email. Only its hash is stored, so this return value is the single opportunity to send it. Issuing for an account that is already verified is allowed, so offering a resend needs no state check first.

Issuing it deletes the user's other registration tokens and every used or expired token of the user, in the same transaction, so requests made one after another leave a single live link; two arriving at once can leave both, since no index enforces the limit. The token expires after [`EmailVerificationMinutes`](../configuration). Throws [`InvalidCredentialsException`](../exceptions#invalidcredentialsexception) when the identifier matches no account.

```csharp
using Microsoft.AspNetCore.Mvc;
using AlmightyShogun.AspNet.Auth;
using AlmightyShogun.AspNet.Auth.Credentials;

[ApiController]
[Route("auth/email")]
public sealed class EmailController(IAuthEmailService emails, VerificationMailer mailer) : ControllerBase
{
    [HttpPost("verify")]
    public async Task<IActionResult> Verify()
    {
        Guid identifier = User.GetCurrentUserId();

        string token = await emails.RequestVerificationAsync(identifier);

        await mailer.SendAsync(identifier, token);

        return NoContent();
    }
}
```

### Type signature

```csharp
public Task<string> RequestVerificationAsync(Guid identifier, CancellationToken cancellationToken = default);
```

## RequestEmailChangeAsync

Issues an [`EmailChange`](../types/email-verification-purpose) token for an address the user asked to move to and returns it in plain text. The address is stored on the token and written onto the user only when the token is redeemed, so nothing about the account changes here. As with a registration token, issuing it deletes the user's other change tokens and every used or expired token of the user. Asking for the address the account already holds is accepted.

Whatever an application demands before allowing a change, such as a current password, a second factor, or a cooling-off period, is checked by the caller beforehand: this method trusts that the request was allowed. Throws [`InvalidCredentialsException`](../exceptions#invalidcredentialsexception) when the identifier matches no account, and [`EmailTakenException`](../exceptions#emailtakenexception) when the address is already another account's email address or username, compared under the database's collation.

::: warning
Email this token to `newEmail`, not to the address the account holds now. Redeeming it moves the account to `newEmail`, so a link sent elsewhere moves the account to an address nobody confirmed.
:::

```csharp
using AlmightyShogun.AspNet.Auth.Credentials;

string token = await emails.RequestEmailChangeAsync(identifier, request.NewEmail);

await mailer.SendAsync(request.NewEmail, token);
```

### Type signature

```csharp
public Task<string> RequestEmailChangeAsync(Guid identifier, string newEmail, CancellationToken cancellationToken = default);
```

## CompleteVerificationAsync

Redeems the registration token carried by a [`CompleteEmailVerificationRequest`](../requests/complete-email-verification-request) and stamps the user as verified, without touching the address. The token identifies the user, so no signed-in caller is needed. Spending the token and stamping the user happen in one transaction, so a token is never consumed without its effect landing, and a second click on the same link is refused the way an expired one is.

The address the token names has to still be the account's, compared under the database's collation, so a link issued before the address moved cannot stamp the address it moved to as proved. Throws [`InvalidEmailVerificationTokenException`](../exceptions#invalidemailverificationtokenexception) when the token is unknown, already spent, expired, was issued for a change of address, or names an address the account no longer holds, and also when a concurrent request spends it first, since the token is claimed with a guarded update rather than on the strength of the read that found it.

A concurrency conflict the database reports on the token or the user, such as a serialization failure or a deadlock, makes the redemption start over. It is retried a bounded number of times and then throws [`ConcurrentSessionUpdateException`](../exceptions#concurrentsessionupdateexception), leaving the token unspent and the link still usable. A fresh link issued meanwhile deletes the token instead, so the redemption fails with `InvalidEmailVerificationTokenException`.

```csharp
using AlmightyShogun.AspNet.Auth.Credentials;

await emails.CompleteVerificationAsync(request);
```

### Type signature

```csharp
public Task CompleteVerificationAsync(CompleteEmailVerificationRequest request, CancellationToken cancellationToken = default);
```

## CompleteEmailChangeAsync

Redeems a change token, moves the user to the address it carries, and stamps them as verified. Passing the caller's own refresh token as `currentRefreshToken` leaves that one session alive; passing nothing ends every session. The other sessions are revoked whenever a change is redeemed, also one that writes the address already held. The user's unspent registration links and outstanding password reset token are retired in the same transaction, including a registration link naming the address the account has just moved to, so no reset link sent to the old address still works.

Throws [`InvalidEmailVerificationTokenException`](../exceptions#invalidemailverificationtokenexception) on a token that is unknown, spent, expired, or was issued for a registration, and [`EmailTakenException`](../exceptions#emailtakenexception) when another account claimed the address between the request and the redemption, also when a concurrent registration or email change claims it while this redemption writes it.

A concurrency conflict the database reports on the rows the redemption writes, such as a serialization failure or a deadlock against a refresh on another of the user's sessions, makes it start over. It is retried a bounded number of times and then throws [`ConcurrentSessionUpdateException`](../exceptions#concurrentsessionupdateexception), leaving the token unspent and the link still usable.

```csharp
using AlmightyShogun.AspNet.Auth;
using AlmightyShogun.AspNet.Auth.Credentials;

string currentRefreshToken = Request.GetRefreshTokenCookie();

await emails.CompleteEmailChangeAsync(request, currentRefreshToken);
```

### Type signature

```csharp
public Task CompleteEmailChangeAsync(
    CompleteEmailVerificationRequest request,
    string? currentRefreshToken = null,
    CancellationToken cancellationToken = default
);
```
