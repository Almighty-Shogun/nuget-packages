# AuthSessionService

Creates, refreshes, and revokes the refresh-token sessions behind a signed-in user. Application code depends on `IAuthSessionService<TUser>`. Only the hash of a refresh token is ever stored, so the value returned to the caller is the only copy; treat it as an opaque string and keep it whole.

## CreateSessionAsync

Issues both of a session's tokens and stores the session they belong to, recording the IP address, the User-Agent, and the browser, OS, and device parsed from it. Sessions of that user already past their expiry are deleted first. The session is written through a context of the package's own, so it is never tracked by the application's context nor added to the `Sessions` of a tracked user, and none of that context's pending changes are saved with it. `app` scopes the session and narrows the permissions the access token carries, so passing the wrong one mints a token for the wrong audience. The session expires [`RefreshTokenDays`](/asp-net-auth/configuration) from now, or at the [`AbsoluteSessionLifetimeDays`](../configuration) ceiling when that falls sooner.

Nothing is checked here: the account being active, not locked out, and past whatever second factor it owes are all the caller's to establish first. [`RegisterAsync`](./auth-user-service#registerasync), [`LoginAsync`](./auth-user-service#loginasync), and [`CompleteTwoFactorLoginAsync`](./auth-user-service#completetwofactorloginasync) already do that and call this, so call it directly only for a sign-in path this package does not own, such as an SSO callback that has established the user some other way.

```csharp
using Microsoft.AspNetCore.Http;
using AlmightyShogun.AspNet.Core;
using AlmightyShogun.AspNet.Auth;
using AlmightyShogun.AspNet.Auth.Credentials;

public sealed class SsoSignInService(IAppHostResolver appHostResolver, IAuthSessionService<AppUser> sessions)
{
    public Task<AuthSessionResult<AppUser>> SignInAsync(AppUser user, HttpContext httpContext)
        => sessions.CreateSessionAsync(user, appHostResolver.Resolve(), httpContext.GetClientContext());
}
```

### Type signature

```csharp
public Task<AuthSessionResult<TUser>> CreateSessionAsync(
    TUser user,
    string? app,
    ClientContext context,
    CancellationToken cancellationToken = default
);
```

## RefreshSessionAsync

Matches the submitted token against a live session, rotates it, refreshes the recorded request metadata, and returns a new access token. The new expiry is held to the same [`AbsoluteSessionLifetimeDays`](../configuration) ceiling the session was opened under, so refreshing extends a session but cannot keep it alive forever.

Rotation keeps the session's key, the part of the token before the `.`, of which the session stores only the hash, and records the token it replaced. Presenting that replaced token again more than 30 seconds after the rotation revokes every session belonging to that user; within those 30 seconds it is refused without revoking anything, so a retried request does no harm. Presenting any older token of the session, two or more rotations back and recognised by its key, gets no such grace: it revokes every session of the user even seconds after a rotation, so a stolen token is caught however often it was rotated before the real client refreshes. Either detection clears the session's key and replaced-token hash, so it revokes once: presenting the same token again, or any other older token of that session, is refused as unknown and revokes nothing. A session that has since been signed out or revoked still counts, so a token stolen shortly before a logout is caught. A session whose token carries no key gets one at its next refresh; until then only its replaced token is recognised, and an older one is refused as unknown.

Throws [`InvalidSessionException`](../exceptions#invalidsessionexception) when the token matches no usable session, whether unknown, expired, revoked, or scoped to a different application, when the session has reached the absolute lifetime measured from when it was created, when the token is a replaced or older token of a session, and when a concurrent refresh rotated the session first. Throws [`UnknownAppException`](/asp-net-auth/exceptions#unknownappexception) when app scoping is on and this request's host maps to no configured application, and [`AccountDisabledException`](../exceptions#accountdisabledexception) for a disabled account, so deactivating a user takes effect on their next refresh. A [lockout](../configuration) does not stop a refresh, so a locked account keeps the sessions it already has. A refresh the database rolls back as a deadlock victim starts over, and throws [`ConcurrentSessionUpdateException`](../exceptions#concurrentsessionupdateexception) once a bounded number of retries are all lost, leaving the token unrotated so the same request can be sent again.

::: danger
`result.User` is the database entity. Never return it from an endpoint: it serializes with the password hash, the surrogate key, and any loaded sessions. Map it to a DTO that exposes only the fields the client needs.
:::

```csharp
using AlmightyShogun.AspNet.Auth;
using AlmightyShogun.AspNet.Auth.Credentials;

string refreshToken = httpContext.Request.GetRefreshTokenCookie();
AuthSessionResult<AppUser> result = await sessions.RefreshSessionAsync(refreshToken, httpContext);

httpContext.Response.SetRefreshTokenCookie(result.RefreshToken, 30);
```

### Type signature

```csharp
public Task<AuthSessionResult<TUser>> RefreshSessionAsync(
    string refreshToken,
    HttpContext httpContext,
    CancellationToken cancellationToken = default
);
```

## RevokeSessionAsync

Revokes the one session the token belongs to, leaving the user's other sessions alone, which is what a logout endpoint calls before deleting the cookie. An unknown or already revoked token is not an error and nothing is written, so logout stays idempotent.

```csharp
using AlmightyShogun.AspNet.Auth;
using AlmightyShogun.AspNet.Auth.Credentials;

string refreshToken = httpContext.Request.GetRefreshTokenCookie();

await sessions.RevokeSessionAsync(refreshToken);

httpContext.Response.DeleteAuthCookies();
```

### Type signature

```csharp
public Task RevokeSessionAsync(string refreshToken, CancellationToken cancellationToken = default);
```
