# Exceptions

The package throws three plain exceptions. [`AddAuth`](./extensions/add-auth) registers an exception handler that answers each with a standardized error response worded through [Localization](./localization), and logs it as a warning. Pass `registerExceptionHandler: false` and register your own handler to answer them differently.

| Exception                      | Status | error code              |
|--------------------------------|--------|-------------------------|
| `MissingUserIdClaimException`  | `401`  | `missing_user_id_claim` |
| `MissingRefreshTokenException` | `401`  | `missing_refresh_token` |
| `UnknownAppException`          | `403`  | `unknown_app`           |

## MissingUserIdClaimException

Thrown by [`GetCurrentUserId`](./extensions/get-current-user-id) when the principal has no usable user identifier claim, or the claim value is not a well-formed `Guid`.

In practice this means the endpoint was reached without authentication, or a token was minted with neither a [`UserId`](./constants/auth-claim-types#userid) claim nor a `ClaimTypes.NameIdentifier` one.

### Type signature

```csharp
public sealed class MissingUserIdClaimException : Exception;
```

## MissingRefreshTokenException

Thrown by [`GetRefreshTokenCookie`](./extensions/get-refresh-token-cookie) when the cookie is absent or blank. Use [`TryGetRefreshTokenCookie`](./extensions/try-get-refresh-token-cookie) when absence is an expected outcome rather than an error.

### Type signature

```csharp
public sealed class MissingRefreshTokenException : Exception;
```

## UnknownAppException

Thrown by [`AppHostResolver`](./services/app-host-resolver) and, through it, by [`AuthTokenGenerator`](./services/auth-token-generator) when no application can be resolved. [`Resolve`](./services/app-host-resolver#resolve) throws it when host scoping is active and the request host maps to no configured application, or when there is no request to read a host from at all, as when a background job mints a token; [`ResolveAppFromHost`](./services/app-host-resolver#resolveappfromhost) throws it for a blank or unmapped host whether scoping is active or not. Carries the offending `Host`, `null` when there was no request, which is what you want in the log line.

A `403` from this usually means a new domain was added at the proxy but not to `Auth:Hosts`.

### Type signature

```csharp
public sealed class UnknownAppException(string? host) : Exception
{
    public string? Host { get; } = host;
}
```
