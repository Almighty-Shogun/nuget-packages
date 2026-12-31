---
fields:
    - name: Id
      description: The surrogate key of the enrolment row.
      type: int

    - name: UserId
      description: The enrolled user, uniquely indexed so an account cannot hold two enrolments. Cascades with the user.
      type: int

    - name: IsEnabled
      description: Whether enrolment was confirmed. Set only when [`CompleteEnrolmentAsync`](../services/auth-two-factor-service#completeenrolmentasync) verifies a code against the pending secret, so a row exists while enrolment is still half-finished.
      type: bool
      default: 'false'

    - name: Secret
      description: The shared secret in force, encrypted with ASP.NET Core data protection rather than hashed, because verification needs the original value back. Empty until an enrolment is confirmed.
      type: string

    - name: PendingSecret
      description: The encrypted secret an enrolment in progress is offering, or null when none is outstanding. [`CompleteEnrolmentAsync`](../services/auth-two-factor-service#completeenrolmentasync) promotes it to `Secret` once a code proves it, so a working second factor survives an abandoned re-enrolment.
      type: string?
      default: 'null'

    - name: PendingSecretExpiresAt
      description: When the pending secret stops being confirmable, set from [`PendingSecretMinutes`](../configuration) when [`BeginEnrolmentAsync`](../services/auth-two-factor-service#beginenrolmentasync) issued it. A confirmation arriving later is refused as a wrong code.
      type: DateTimeOffset?
      default: 'null'

    - name: LastWindow
      description: The time step of the last accepted code. A code from that step or earlier is refused, so an intercepted code cannot be replayed inside its own window.
      type: long?
      default: 'null'

    - name: CreatedAt
      description: When the enrolment row was first created, which is when the user began enrolling rather than when they finished.
      type: DateTimeOffset

    - name: FailedAttempts
      description: The wrong two-factor codes in a row, TOTP and recovery codes alike, from both [`CompleteTwoFactorLoginAsync`](../services/auth-user-service#completetwofactorloginasync) and [`VerifyAsync`](../services/auth-two-factor-service#verifyasync), whether lockout is enabled or not. A guess is counted before its code is checked and given back for every failure except a wrong code; a correct code resets it, as does the next guess once a block has ended. Written by update statements that bypass the change tracker.
      type: int
      default: '0'

    - name: BlockedUntil
      description: When the block on the user's codes ends, 15 minutes after the fifth wrong code in a row, or null while codes are accepted. Until then every code is refused with [`AccountLockedException`](../exceptions#accountlockedexception) carrying this value as `LockoutEnd`, without the code being checked. Written by update statements that bypass the change tracker.
      type: DateTimeOffset?
      default: 'null'

    - name: RecoveryCodes
      description: The single-use codes issued at enrolment. One row each, so spending one is an update rather than a rewrite of the whole set.
      type: 'List<TwoFactorRecoveryCode>'
      default: '[]'
---

# UserTwoFactor

One user's TOTP enrolment, held in its own table so signing in does not load a secret and a set of recovery codes. Change it only through [`IAuthTwoFactorService<TUser>`](../services/auth-two-factor-service), and read it directly to ask whether a user is enrolled. An enabled row is what makes [`LoginAsync`](../services/auth-user-service#loginasync) demand a code.

::: danger
`UserTwoFactor` is a database entity. Never return it from an endpoint: it carries the TOTP secret, the pending secret, and the surrogate keys. Map it to a DTO that exposes only the fields the client needs, such as `IsEnabled`.
:::

## Usage

```csharp
using Microsoft.EntityFrameworkCore;
using AlmightyShogun.AspNet.Auth.Credentials;

public sealed class TwoFactorStatus(AppDbContext database)
{
    public Task<bool> IsEnrolledAsync(int userId)
        => database.UserTwoFactors
            .Where(twoFactor => twoFactor.IsEnabled)
            .AnyAsync(twoFactor => twoFactor.UserId == userId);
}
```

<FrontmatterDocs/>

## Type signature

```csharp
public sealed class UserTwoFactor
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public bool IsEnabled { get; set; }
    public string Secret { get; set; } = string.Empty;
    public string? PendingSecret { get; set; }
    public DateTimeOffset? PendingSecretExpiresAt { get; set; }
    public long? LastWindow { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public int FailedAttempts { get; set; }
    public DateTimeOffset? BlockedUntil { get; set; }
    public List<TwoFactorRecoveryCode> RecoveryCodes { get; set; } = [];
}
```
