---
fields:
    - name: AuthCredentialsOptions
      description: The `AuthCredentials` section itself. Every value has a default, so the section may be absent. Values are validated while the host starts, the nested `Lockout` and `TwoFactor` objects included, so an out-of-range value stops the application there.
      fields:
          - name: Lockout
            description: The nested `Lockout` object, bound to `LockoutOptions`.
            type: LockoutOptions

          - name: TwoFactor
            description: The nested `TwoFactor` object, bound to `TwoFactorOptions`.
            type: TwoFactorOptions

          - name: AbsoluteSessionLifetimeDays
            description: Ceiling on a session's total life in days, from 1 to 36500, measured from creation. It bounds the expiry written when a session opens and on every refresh, and a session already that old is refused its next refresh. An explicit `null` removes the cap; an absent key keeps 30 days.
            type: int?
            default: '30'

          - name: PasswordResetMinutes
            description: How long a password reset token stays usable after it is issued, at least 1 minute.
            type: int
            default: '60'

          - name: EmailVerificationMinutes
            description: How long a verification token stays redeemable after it is issued, at least 1 minute. One value covers both confirming a sign-up address and confirming a change of address.
            type: int
            default: '1440'

          - name: ForgotPasswordMinimumMilliseconds
            description: The minimum duration of a forgot-password request, at least 1 millisecond, so issuing a token and finding no account take the same time. Set it above the slower of the two paths on your own hardware, or the difference stays measurable.
            type: int
            default: '200'

    - name: LockoutOptions
      description: The nested `AuthCredentials:Lockout` section. Disabled by default; with it enabled, anyone who knows an account name can lock that account by failing logins against it. A failed sign-in for an existing account writes lockout data and only an existing account can answer with `AccountLockedException`, so repeated failures tell an attacker which accounts exist.
      fields:
          - name: Enabled
            description: Whether repeated login, two-factor, and password-change failures lock the account.
            type: bool
            default: 'false'

          - name: MaxFailedAttempts
            description: Consecutive failures before the account locks, at least 1, counting wrong two-factor codes and the wrong current passwords of a password change alongside wrong sign-in passwords. Every attempt is counted before the password or code it presents is checked, so this bounds concurrent guesses as well as sequential ones. The counter resets on any completed sign-in or password change, and a correct password that only issues a two-factor challenge neither clears the run nor adds to it.
            type: int
            default: '5'

          - name: DurationMinutes
            description: How long the account stays locked, at least 1 minute. The expiry is carried on the lockout failure so a client can say when to try again.
            type: int
            default: '15'

    - name: TwoFactorOptions
      description: The nested `AuthCredentials:TwoFactor` section, describing the codes this package generates and accepts.
      fields:
          - name: Issuer
            description: The name an authenticator app shows above the code. When null or blank, the issuer passed to [`BeginEnrolmentAsync`](./services/auth-two-factor-service#beginenrolmentasync) is used.
            type: string?
            default: 'null'

          - name: RecoveryCodeCount
            description: How many single-use recovery codes are issued when enrolment completes, from 1 to 50. They are shown once and stored only as hashes.
            type: int
            default: '10'

          - name: Digits
            description: The length of a generated code, from 6 to 8. Six is what authenticator apps assume; eight is accepted by most but not all of them.
            type: int
            default: '6'

          - name: PeriodSeconds
            description: How long one code stays valid, from 15 to 120 seconds. The adjacent windows are also accepted, so the real tolerance is roughly three times this value.
            type: int
            default: '30'

          - name: PendingSecretMinutes
            description: How long a secret offered by an enrolment stays confirmable before it is refused, from 1 to 60 minutes. An enrolment left unfinished expires without touching the secret already in use, so an interrupted setup cannot cost a user their working authenticator.
            type: int
            default: '10'

          - name: ChallengeMinutes
            description: How long the challenge a sign-in hands back stays redeemable, at least 1 minute, which is what bounds the code prompt. Past it the user has to send their password again.
            type: int
            default: '5'
---

# Configuration

The optional `AuthCredentials` section is bound to `AuthCredentialsOptions`, with lockout and two-factor values on nested objects. The token issuer and secret, the access token lifetime, and the `RefreshTokenDays` refresh window every session expiry starts from live in the [`Auth`](/asp-net-auth/configuration) section instead.

```json
{
    "AuthCredentials": {
        "AbsoluteSessionLifetimeDays": 30,
        "PasswordResetMinutes": 60,
        "EmailVerificationMinutes": 1440,
        "ForgotPasswordMinimumMilliseconds": 200,
        "Lockout": {
            "Enabled": false,
            "MaxFailedAttempts": 5,
            "DurationMinutes": 15
        },
        "TwoFactor": {
            "Issuer": null,
            "RecoveryCodeCount": 10,
            "Digits": 6,
            "PeriodSeconds": 30,
            "PendingSecretMinutes": 10,
            "ChallengeMinutes": 5
        }
    }
}
```

::: danger
Changing `Digits` or `PeriodSeconds` invalidates every existing enrolment. An authenticator was set up from the values in force when the user scanned the code, and it keeps generating codes to those, so every enrolled user has to enrol again after the change.
:::

<FrontmatterDocs/>
