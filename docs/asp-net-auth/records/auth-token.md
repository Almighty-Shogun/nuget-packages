---
fields:
    - name: Token
      description: The encoded JWT to return to the client.
      type: string

    - name: ExpiresAt
      description: The absolute expiry, in UTC, so a client can refresh before it rather than waiting for a `401`. The token's `exp` claim holds the same moment, truncated to whole seconds.
      type: DateTimeOffset
---

# AuthToken

A minted access token and when it expires, returned by [`IAuthTokenGenerator.Generate`](../services/auth-token-generator#generate). `ExpiresAt` is exposed so the caller does not have to decode the token to read its expiry.

<FrontmatterDocs/>

## Type signature

```csharp
public sealed record AuthToken
{
    public required string Token { get; init; }
    public required DateTimeOffset ExpiresAt { get; init; }
}
```
