# AlmightyShogun.AspNet.Auth.Credentials

Adds username or email password sign-in, TOTP two-factor authentication, refresh-token sessions, password reset and
email verification on top of `AlmightyShogun.AspNet.Auth`, stored through the consumer's `AuthDbContext<TUser>`.

## Rules

- **The configuration section is `AuthCredentials`.** Consumers' `appsettings.json` depend on the name.
- **The error codes and message keys in `AuthCredentialsExceptionMapper` are public contract.** Consumers translate the
  keys in their message files.
- **Never change the data-protection purpose `AlmightyShogun.Auth.Credentials.TwoFactor` or the `TokenHasher` output.**
  Stored TOTP secrets and every stored token, session and recovery-code hash depend on them.
- **Lockout reservations and two-factor guesses run outside a transaction.** `AuthLockoutGuard` reserves, releases and
  clears in their own statements, and `AuthTwoFactorAttemptGuard` counts two-factor guesses the same way: inside a
  transaction a rollback would undo a counted guess, and a failed first-attempt insert can abort the transaction on some
  providers. Sign-ins and password changes reserve before their transaction and clear after it commits. With
  `EnableRetryOnFailure`, a lost acknowledgment can run such an update twice; this is accepted.
- **Every lockout and two-factor-guess `ExecuteUpdate` assigns only constants or a column from its own value.** MySQL
  and MariaDB evaluate `SET` assignments left to right, so an assignment that reads a column set earlier in the same
  statement changes meaning there.
- **Every sign-in commit starts with `GuardPasswordAsync`.** The guarded update on the user row makes the sign-in and a
  password change or reset run one after the other, and takes the user row before any other, in the order password
  changes take it. Do not move it later in the transaction or replace it with a tracked `Password` write.
- **The package reads and writes only through its own instances of the consumer's context type.**
  `AuthDbContextFactory` creates each one with `ActivatorUtilities`: an exception to the DI rules, since the context is
  the consumer's type and its options can be scoped (`AddDbContext`) or singleton (`AddDbContextPool`), so the factory is
  scoped. This keeps the consumer's pending changes and transaction out of every package write. Only `AuthUserTracker`
  and `AuthCallerTransactionGuard` touch the consumer's scoped context: after commit, the tracker reads the users the
  package returns there by a tracking query and marks the entities it inserted for the caller unchanged, but never
  saves through it; never insert a package row into a context that tracks such a user, or fixup puts the row in its
  navigations.
- **Every public method that writes starts with `AuthCallerTransactionGuard.EnsureNoTransaction`.** The package's own
  connection would wait for locks the caller's open transaction holds, until the database's lock timeout.
- **Every transaction runs through `AuthTransactionRunner`.** A retrying execution strategy (`EnableRetryOnFailure`)
  refuses a transaction begun outside it and replays the whole unit, so the runner gives every attempt a fresh context.
  A unit that inserts the caller's entities, as `RegisterAsync` does, resets their generated keys when the attempt
  fails. Lockout reservations and releases stay outside every unit, and `ConflictRetry` runs inside the strategy, not
  around it.
- **A conflict catch that treats the write as lost excludes deadlocks** (`IsConflict && !IsDeadlock`). A deadlock
  rolled the whole transaction back, so it must reach the transaction retry instead.
- **`AuthUserService` takes the concrete `AuthTwoFactorService<TUser>` and `AuthSessionService<TUser>`.** It needs their
  internal steps that run on its unit's context; the interfaces resolve to the same scoped instances.
- **This package builds on `AlmightyShogun.AspNet.Auth`.** It takes `IOptions<AuthOptions>`, `IAppHostResolver` and
  `IAuthTokenGenerator`: build it after every change to them.

## How it works

- A sign-in reserves a lockout attempt before it checks the password or code. A failure keeps it; a success clears the
  counter after commit; a correct credential that still fails (two-factor pending, disabled account, failed session)
  gives back only its own attempt.
- Session and challenge writes run in `AuthTransactionRunner.CommitWithRetryAsync` or `ConflictRetry`, which retry a
  concurrency conflict a few times and then throw `ConcurrentSessionUpdateException` (409).
- Every two-factor code check (`CompleteTwoFactorLoginAsync`, `VerifyAsync`) first reserves a guess on the user's
  `UserTwoFactor`, also with lockout off, so new sign-ins and challenges get no new guesses. A wrong code keeps it, and
  one that leaves `AuthSessionDefaults.TwoFactorFailedAttempts` taken blocks the codes for `TwoFactorBlockDuration`; any
  other failure gives it back, and a correct code clears the count after commit. Taking the last guess starts no block,
  so concurrent wrong codes never refuse a correct code that reserved earlier.
- A refresh token is `<key>.<secret>`; the key stays with the session through every rotation, stored as its
  `TokenHasher` hash, and a session from before keys gets one at its next refresh. Reuse of the previous token after
  `AuthSessionDefaults.RotationGrace` since the last refresh revokes every session of the user; within it, it is only
  refused. An older token of a session (its key, another hash) gets no grace, since a thief who keeps refreshing keeps
  the last refresh recent: it always revokes. Either detection clears the session's key and previous hash, so it
  revokes only once.
- `AuthCredentialsExceptionHandler` returns `false` for any exception the mapper does not know, so a later handler takes
  it. `AddAuthCredentials` therefore goes before `AddExceptionHandling`.
