# DeleteAuthCookies

Deletes the refresh-token cookie named by [`CookieNames.RefreshToken`](../constants/cookie-names), the authentication cookie this package manages, from an `HttpResponse`. Use it in logout endpoints, token-revocation flows, or any place where the API should explicitly clear that cookie. It deletes the cookie with the same path, `Secure` flag, and [`Auth:SameSite`](../configuration) mode used when the cookie is written, because a browser ignores a deletion whose attributes do not match.

## Usage

```csharp
using Microsoft.AspNetCore.Http;
using AlmightyShogun.AspNet.Auth;

httpContext.Response.DeleteAuthCookies();
```

## Type signature

```csharp
public void DeleteAuthCookies();
```
