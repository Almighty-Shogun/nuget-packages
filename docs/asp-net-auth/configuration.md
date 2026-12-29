---
fields:
    - name: AuthOptions
      description: The `Auth` section, bound by [`AddAuth`](./extensions/add-auth) and validated while the host starts, so a missing `Issuer` or `Secret`, a short secret, an out-of-range value, a `Hosts` entry without an audience, or a missing `DefaultApp` while `Hosts` is empty stops the application there with an `OptionsValidationException` naming the problem. `Issuer` and `Secret` have no defaults, so the section must be present.
      fields:
          - name: Issuer
            description: The issuer written into minted tokens and required of incoming ones.
            type: string

          - name: Secret
            description: The symmetric signing secret. Must be at least 32 characters, which covers the 32 bytes HMAC-SHA256 requires; a shorter one fails validation at startup.
            type: string

          - name: AccessTokenMinutes
            description: How long a minted access token stays valid, in minutes, from 1 to 1440. Kept short, because an access token cannot be revoked once issued.
            type: int
            default: '60'

          - name: RefreshTokenDays
            description: How long a refresh token stays valid, in days, from 1 to 365, which is how long a returning user stays signed in without re-entering credentials. This package applies it nowhere itself; pass it to [`SetRefreshTokenCookie`](./extensions/set-refresh-token-cookie) so the cookie expires with the token, as [ASP.NET Auth Credentials](/asp-net-auth-credentials/) does for its sessions.
            type: int
            default: '30'

          - name: ClockSkewSeconds
            description: Tolerance applied when checking expiry, in seconds, from 0 to 300, absorbing small clock differences between the machine that minted a token and the one validating it.
            type: int
            default: '30'

          - name: DefaultApp
            description: The audience minted tokens carry when `Hosts` is empty, and a valid audience whenever it is set. Must be set when `Hosts` is empty, or startup fails with `Auth:DefaultApp must be set when Auth:Hosts is empty`. With `Hosts` set it is never a fallback, so generating a token without an explicit audience on an unmapped host throws [`UnknownAppException`](./exceptions#unknownappexception).
            type: string?
            default: 'null'

          - name: LocalhostApp
            description: The audience for a request on `localhost` or a loopback address such as `127.0.0.1` or `::1` that no `Hosts` entry maps. Request resolution applies it only when `Hosts` has entries, while [`ResolveAppFromHost`](./services/app-host-resolver#resolveappfromhost) and [`TryResolveAppFromHost`](./services/app-host-resolver#tryresolveappfromhost) apply it either way. When set, it is always a valid audience, also with `Hosts` empty; without it, a local request is refused like any unmapped host when `Hosts` has entries, and accepted for `DefaultApp` when `Hosts` is empty.
            type: string?
            default: 'null'

          - name: Hosts
            description: Request host to audience mapping. The request's host name, without its port, is matched case-insensitively. A non-empty mapping turns on host-based scoping, so a token's audience must match the app resolved from the request host. An entry with a blank audience stops the application at startup with `Every Auth:Hosts entry must have an audience value.`
            type: 'IReadOnlyDictionary<string, string>'
            default: '{}'

          - name: SameSite
            description: The `SameSite` mode applied to the refresh token cookie. The cookie is `Secure` in every mode, so a browser never sends it over plain HTTP.
            type: SameSiteMode
            default: Lax
---

# Configuration

The `Auth` section sets the token issuer and signing secret, the token lifetimes, and the audiences tokens are minted for and validated against. Durations are plain integers in the unit each name carries.

```json
{
    "Auth": {
        "Issuer": "https://auth.example.com",
        "Secret": "replace-with-a-secret-of-at-least-32-bytes",
        "AccessTokenMinutes": 60,
        "RefreshTokenDays": 30,
        "ClockSkewSeconds": 30,
        "DefaultApp": "api",
        "LocalhostApp": "localhost",
        "SameSite": "Lax",
        "Hosts": {
            "api.example.com": "api",
            "admin.example.com": "admin"
        }
    }
}
```

::: warning
`Hosts` decides whether app scoping is on at all. Leave it empty and a token is accepted for `DefaultApp`, which then becomes required, or `LocalhostApp`; fill it in and a token's audience must match the app the request host resolves to.
:::

<FrontmatterDocs/>
