---
fields:
    - name: CurrentPassword
      description: The password in force now. A wrong value raises `InvalidCredentialsException`, the same failure a wrong login password produces.
      type: string

    - name: NewPassword
      description: The replacement, at least 8 characters and subject to the `[PasswordSecure]` rule. Raises `PasswordReusedException` when it verifies against the password already stored.
      type: string

    - name: ConfirmPassword
      description: The new password typed again, at least 8 characters and required to equal `NewPassword` through `[SameAs(nameof(NewPassword))]`, so request validation rejects a mismatch. The service compares the two again and raises `PasswordMismatchException` when validation is not wired in.
      type: string
---

# ChangePasswordRequest

What [`ChangePasswordAsync`](../services/auth-password-service#changepasswordasync) takes from a signed-in user. Validation checks shape, strength, and that the confirmation matches; the current password and reuse checks are made by the service against the stored hash.

<FrontmatterDocs/>

## Type signature

```csharp
public sealed class ChangePasswordRequest
{
    public string CurrentPassword { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
    public string ConfirmPassword { get; set; } = string.Empty;
}
```
