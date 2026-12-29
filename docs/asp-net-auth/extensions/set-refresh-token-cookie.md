---
params:
    - name: token
      description: Refresh token value to store in the cookie.
      type: string

    - name: days
      description: Number of days before the refresh-token cookie expires, counted from the current time of the registered `TimeProvider`, or of the system clock when none is registered, from 1 to 365. A value outside that range throws `ArgumentOutOfRangeException`.
      type: int
---

# SetRefreshTokenCookie

Writes the refresh-token cookie named by [`CookieNames.RefreshToken`](../constants/cookie-names) after issuing or rotating one. It is `HttpOnly` and scoped to `/`, the `SameSite` mode comes from [`Auth:SameSite`](../configuration), and it is always `Secure`, so a browser sends it only over HTTPS. Pass [`RefreshTokenDays`](../configuration) as the lifetime so the cookie expires with the token it carries.

## Usage

```csharp
using Microsoft.AspNetCore.Http;
using AlmightyShogun.AspNet.Auth;
using Microsoft.Extensions.Options;

public sealed class RefreshTokenCookieWriter(IOptions<AuthOptions> authOptions)
{
    public void Write(HttpResponse response, string token) => response.SetRefreshTokenCookie(token, authOptions.Value.RefreshTokenDays);
}
```

<FrontmatterDocs/>

## Type signature

```csharp
public void SetRefreshTokenCookie(string token, int days);
```
