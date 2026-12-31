---
fields:
    - name: Id
      description: The surrogate key. Never leaves the server; the refresh token is the only handle a client has on a session.
      type: int

    - name: UserId
      description: The owning user. Sessions cascade with the user, so deleting an account takes its sessions with it.
      type: int

    - name: TokenKey
      description: The [`TokenHasher`](../utilities/token-hasher) hash of the key every refresh token of the session starts with, 64 characters and uniquely indexed; the key itself is never stored. The key stays with the session through every rotation, so presenting an older token of the session is recognised as reuse and revokes every session for the user, with no grace period, even seconds after a rotation. Cleared when reuse is detected, so it revokes once. Null on a session whose token carries no key, until its next refresh gives it one.
      type: string?
      default: 'null'

    - name: RefreshTokenHash
      description: Hash of the current refresh token, uniquely indexed. The token itself is never stored, so a database copy cannot be used to refresh.
      type: string

    - name: PreviousRefreshTokenHash
      description: Hash of the token this one replaced, indexed but not unique. Presenting it again after the grace period revokes every session for the user, and within it is only refused. Cleared together with `TokenKey` as that fires, so it revokes once; older tokens are recognised by `TokenKey` instead.
      type: string?
      default: 'null'

    - name: App
      description: The application audience this session belongs to. Refresh only matches sessions for the currently resolved application, so a token from one app cannot refresh another.
      type: string?
      default: 'null'

    - name: ExpiresAt
      description: When the session stops refreshing. Set [`RefreshTokenDays`](/asp-net-auth/configuration) ahead when the session opens and again on each refresh rather than accumulating, and never past the [`AbsoluteSessionLifetimeDays`](../configuration) ceiling.
      type: DateTimeOffset

    - name: CreatedAt
      description: When the session began. The absolute lifetime cap is measured from here, not from the last refresh.
      type: DateTimeOffset

    - name: LastActiveAt
      description: When the session last refreshed. Also what the reuse grace period is measured against.
      type: DateTimeOffset

    - name: IsRevoked
      description: Whether the session was ended deliberately, by logout, a password change, a password reset, an email change, or reuse detection. Revoked rows are kept rather than deleted.
      type: bool
      default: 'false'

    - name: IpAddress
      description: The address of the most recent request on this session, truncated to 45 characters, which holds any IPv6 address in its longest plain form but not one carrying a scope id.
      type: string?
      default: 'null'

    - name: UserAgent
      description: The raw User-Agent header truncated to 512 characters, or null when the request sent none, kept alongside the parsed values for auditing.
      type: string?
      default: 'null'

    - name: Device
      description: The device parsed from the User-Agent, for showing a user their own session list.
      type: string?
      default: 'null'

    - name: Browser
      description: The browser parsed from the User-Agent, for showing a user their own session list.
      type: string?
      default: 'null'

    - name: Os
      description: The operating system parsed from the User-Agent, for showing a user their own session list.
      type: string?
      default: 'null'

    - name: IsExpired
      description: Whether the expiry has passed. Computed, not mapped, so it cannot be used in a query.
      type: bool

    - name: IsActive
      description: Whether the session would still refresh, meaning neither revoked nor expired. Computed, not mapped.
      type: bool
---

# UserSession

One refresh-token session. Created at login and registration, rotated on refresh, and revoked by logout, a password change, a password reset, an email change, or reuse detection.

::: danger
`UserSession` is a database entity. Never return it from an endpoint: it carries the session key hash, the current and previous refresh-token hashes, and the surrogate keys. Map it to a DTO that exposes only the fields the client needs, such as `Device`, `Browser`, `Os`, and `LastActiveAt` for a session list.
:::

## Usage

```csharp
using Microsoft.EntityFrameworkCore;
using AlmightyShogun.AspNet.Auth.Credentials;

public sealed class SessionAuditService(AppDbContext database)
{
    public Task<List<UserSession>> GetActiveSessionsAsync(int userId)
        => database.UserSessions
            .Where(session => !session.IsRevoked)
            .Where(session => session.UserId == userId)
            .Where(session => session.ExpiresAt > DateTimeOffset.UtcNow)
            .ToListAsync();
}
```

<FrontmatterDocs/>

## Type signature

```csharp
public sealed class UserSession
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string? TokenKey { get; set; }
    public string RefreshTokenHash { get; set; } = string.Empty;
    public string? App { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset LastActiveAt { get; set; } = DateTimeOffset.UtcNow;
    public bool IsRevoked { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public string? Device { get; set; }
    public string? Browser { get; set; }
    public string? Os { get; set; }
    public string? PreviousRefreshTokenHash { get; set; }
    public bool IsExpired { get; }
    public bool IsActive { get; }
}
```
