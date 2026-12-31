# Exceptions

Every exception the package throws is a plain exception carrying no message of its own. [`AddAuthCredentials`](./extensions/add-auth-credentials) registers an exception handler that answers each with a standardized error response, carrying the status and `error` value below and a message worded through [Localization](./localization), and logs it as a warning. Pass `registerExceptionHandler: false` and register your own handler to answer them differently; the mapping behind this table is internal, so that handler maps the exceptions itself.

| Exception                                | Status | error code                         |
|------------------------------------------|--------|------------------------------------|
| `InvalidCredentialsException`            | `401`  | `invalid_credentials`              |
| `InvalidSessionException`                | `401`  | `invalid_session`                  |
| `InvalidTwoFactorCodeException`          | `401`  | `invalid_two_factor_code`          |
| `InvalidTwoFactorChallengeException`     | `401`  | `invalid_two_factor_challenge`     |
| `AccountDisabledException`               | `403`  | `account_disabled`                 |
| `ConcurrentSessionUpdateException`       | `409`  | `concurrent_session_update`        |
| `InvalidPasswordResetTokenException`     | `410`  | `invalid_password_reset_token`     |
| `InvalidEmailVerificationTokenException` | `410`  | `invalid_email_verification_token` |
| `PasswordMismatchException`              | `422`  | `password_mismatch`                |
| `PasswordReusedException`                | `422`  | `password_reused`                  |
| `UsernameTakenException`                 | `422`  | `username_taken`                   |
| `EmailTakenException`                    | `422`  | `email_taken`                      |
| `AccountLockedException`                 | `423`  | `account_locked_out`               |

## InvalidCredentialsException

Thrown for every credential failure: an unknown identifier or a wrong password at login, a password change that commits while a sign-in or a two-factor completion runs, a wrong current password during a password change, and a public identifier, token, session, or challenge whose user no longer exists, across the user, session, password, email, and two-factor services.

An unknown account and a wrong password raise this same exception, so the response does not tell a caller which usernames and addresses are registered. Keep it that way in your own handler rather than translating it into something more specific.

### Type signature

```csharp
public sealed class InvalidCredentialsException : Exception;
```

## AccountLockedException

Thrown while a lockout is in force, on [`LoginAsync`](./services/auth-user-service#loginasync), [`CompleteTwoFactorLoginAsync`](./services/auth-user-service#completetwofactorloginasync), [`VerifyAsync`](./services/auth-two-factor-service#verifyasync), and [`ChangePasswordAsync`](./services/auth-password-service#changepasswordasync), even for a correct password or code, and by `CompleteTwoFactorLoginAsync` and `VerifyAsync` while the user's codes are blocked after five wrong codes in a row, without the code being checked. A refresh is never refused for a lockout. Carries `LockoutEnd`, the end of the lockout or of the 15-minute block, which is passed to the message as `{0}` so the text can say when to try again.

Thrown for a lockout only when [lockout](./configuration) is enabled, for a block of the codes also when it is not, and only for an existing account.

### Type signature

```csharp
public sealed class AccountLockedException(DateTimeOffset lockoutEnd) : Exception
{
    public DateTimeOffset LockoutEnd { get; } = lockoutEnd;
}
```

## AccountDisabledException

Thrown when credentials are correct but `IsActive` is `false`, when [`CompleteTwoFactorLoginAsync`](./services/auth-user-service#completetwofactorloginasync) finds the account deactivated since the password verified, and when refreshing a session for a disabled account.

Checked after the password, so it does not confirm that an account exists to someone who does not know the password.

### Type signature

```csharp
public sealed class AccountDisabledException : Exception;
```

## InvalidSessionException

Thrown when a refresh token matches no usable session, whether it is unknown, expired, revoked, or scoped to a different application, when the session it names has reached the [`AbsoluteSessionLifetimeDays`](./configuration) ceiling measured from when it was created, when it is a replaced or older token of a session, which can also revoke every session of the user as [`RefreshSessionAsync`](./services/auth-session-service#refreshsessionasync) describes, and when a concurrent refresh rotated the session first.

### Type signature

```csharp
public sealed class InvalidSessionException : Exception;
```

## ConcurrentSessionUpdateException

Thrown by [`ChangePasswordAsync`](./services/auth-password-service#changepasswordasync), [`CompleteForgotPasswordAsync`](./services/auth-password-service#completeforgotpasswordasync), [`CompleteVerificationAsync`](./services/auth-email-service#completeverificationasync), [`CompleteEmailChangeAsync`](./services/auth-email-service#completeemailchangeasync), [`LoginAsync`](./services/auth-user-service#loginasync), and [`CompleteTwoFactorLoginAsync`](./services/auth-user-service#completetwofactorloginasync) when every attempt at the operation lost to a concurrency conflict the database reported, such as a serialization failure or a deadlock, by [`CompleteEnrolmentAsync`](./services/auth-two-factor-service#completeenrolmentasync) on the same conflicts, by [`BeginEnrolmentAsync`](./services/auth-two-factor-service#beginenrolmentasync) when concurrent first requests keep the enrolment from being written, and by [`RefreshSessionAsync`](./services/auth-session-service#refreshsessionasync) and [`VerifyAsync`](./services/auth-two-factor-service#verifyasync) when every attempt was rolled back as a deadlock victim. The two password methods also start over when another request rewrote the stored password hash first, such as a sign-in rehashing it, and with [lockout](./configuration) enabled the sign-in methods, `VerifyAsync`, and `ChangePasswordAsync` also throw it when concurrent attempts kept the lockout attempt from being reserved. `CompleteTwoFactorLoginAsync` and `VerifyAsync` also throw it, with lockout enabled or not, when concurrent changes to the enrolment kept the guess from being counted.

Nothing was written: no attempt took effect, so the credential still stands, a refresh token is still unrotated, a reset token, verification link, or two-factor challenge and code are still unspent, no session or challenge was issued, and the same request can be sent again. A sign-in, code verification, or password change also gives back the lockout attempt it reserved, and a two-factor completion or code verification the guess it counted against the user's codes. The database failure the last attempt lost to is kept as the inner exception, which is `null` when that attempt lost to a guarded update matching no row rather than to a failed statement.

### Type signature

```csharp
public sealed class ConcurrentSessionUpdateException(Exception? innerException = null) : Exception;
```

## InvalidPasswordResetTokenException

Thrown when a reset token is unknown, already used, expired, or replaced by a newer request, and when a concurrent request spends or replaces it first.

### Type signature

```csharp
public sealed class InvalidPasswordResetTokenException : Exception;
```

## InvalidEmailVerificationTokenException

Thrown when a verification token is unknown, already spent, expired, issued for the other purpose, or a registration token naming an address the account no longer holds, and when a concurrent request spends it first.

All of these causes answer identically, so the endpoint cannot be used to learn which tokens once existed, which flow one belongs to, or what address the account is on.

### Type signature

```csharp
public sealed class InvalidEmailVerificationTokenException : Exception;
```

## InvalidTwoFactorCodeException

Thrown when completing enrolment with a wrong code, without an unexpired pending secret, or after a concurrent completion enabled it first, when a user with no enrolment at all is asked to verify one, and by [`CompleteTwoFactorLoginAsync`](./services/auth-user-service#completetwofactorloginasync) for a code the verification refused, replayed codes and spent recovery codes included, or an enrolment disabled since the challenge was issued. [`VerifyAsync`](./services/auth-two-factor-service#verifyasync) itself returns `false` for a refused code rather than throwing.

The challenge is left unspent, so a mistyped code can be corrected without sending the password again. Five wrong codes in a row block the user's codes for 15 minutes, and every code is then refused with [`AccountLockedException`](#accountlockedexception) instead.

### Type signature

```csharp
public sealed class InvalidTwoFactorCodeException : Exception;
```

## InvalidTwoFactorChallengeException

Thrown by [`CompleteTwoFactorLoginAsync`](./services/auth-user-service#completetwofactorloginasync) when the challenge cannot be redeemed, whether it is unknown, already spent, past its expiry, or issued through a different application than the one completing it, or retired by a password change or reset or by a later sign-in, and when another request claims it first. Wrong codes never retire it.

All of these causes answer identically, so the endpoint cannot be used to learn which challenges once existed.

### Type signature

```csharp
public sealed class InvalidTwoFactorChallengeException : Exception;
```

## PasswordMismatchException

Thrown when the new password and its confirmation differ, on both [`ChangePasswordAsync`](./services/auth-password-service#changepasswordasync) and [`CompleteForgotPasswordAsync`](./services/auth-password-service#completeforgotpasswordasync). The request models carry `[SameAs(nameof(NewPassword))]` on `ConfirmPassword`, so with [request validation](/asp-net-request-validation/) wired in a mismatch is rejected before the service runs and this exception is not reached.

### Type signature

```csharp
public sealed class PasswordMismatchException : Exception;
```

## PasswordReusedException

Thrown by [`ChangePasswordAsync`](./services/auth-password-service#changepasswordasync) and [`CompleteForgotPasswordAsync`](./services/auth-password-service#completeforgotpasswordasync) when the new password verifies against the password already stored.

### Type signature

```csharp
public sealed class PasswordReusedException : Exception;
```

## UsernameTakenException

Thrown by [`CreateUserAsync`](./services/auth-user-service#createuserasync) and [`RegisterAsync`](./services/auth-user-service#registerasync) when the username is already another account's username or email address, compared under the database's collation, since login matches its identifier against both, and when a concurrent registration or user creation claims it first.

### Type signature

```csharp
public sealed class UsernameTakenException : Exception;
```

## EmailTakenException

Thrown by [`CreateUserAsync`](./services/auth-user-service#createuserasync) and [`RegisterAsync`](./services/auth-user-service#registerasync) when the email address is already another account's email address or username, compared under the database's collation, since login matches its identifier against both, and when a concurrent registration or user creation claims it first.

Also thrown, with the same check, by [`RequestEmailChangeAsync`](./services/auth-email-service#requestemailchangeasync) and again by [`CompleteEmailChangeAsync`](./services/auth-email-service#completeemailchangeasync), since the check made when the change was requested does not reserve the address until it is redeemed, and by `CompleteEmailChangeAsync` when a concurrent email change or registration claims the address while it writes it.

### Type signature

```csharp
public sealed class EmailTakenException : Exception;
```
