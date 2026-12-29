---
returns: The caller's public identifier.
---

# GetCurrentUserId

Reads the caller's public identifier from a `ClaimsPrincipal`, from the [`userId`](../constants/auth-claim-types#userid) claim or, when that claim is absent, from `ClaimTypes.NameIdentifier`. If neither claim is present, or the value read is not a well-formed `Guid`, it throws [`MissingUserIdClaimException`](../exceptions#missinguseridclaimexception) rather than returning a default, which reaches the client as `401`. Use [`TryGetCurrentUserId`](./try-get-current-user-id) where an anonymous caller is expected.

## Usage

```csharp
using System.Security.Claims;
using AlmightyShogun.AspNet.Auth;

Guid identifier = principal.GetCurrentUserId();
```

<FrontmatterDocs/>

## Type signature

```csharp
public Guid GetCurrentUserId();
```
