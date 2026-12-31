---
fields:
    - name: Token
      description: The token from the reset link. It identifies the user on its own, so nothing else about the account is submitted with it.
      type: string

    - name: NewPassword
      description: The replacement, at least 8 characters and subject to the `[PasswordSecure]` rule. Raises `PasswordReusedException` when it verifies against the password already stored.
      type: string

    - name: ConfirmPassword
      description: The new password typed again, at least 8 characters and required to equal `NewPassword` through `[SameAs(nameof(NewPassword))]`, so request validation rejects a mismatch. The service compares the two again and raises `PasswordMismatchException` when validation is not wired in.
      type: string
---

# CompleteForgotPasswordRequest

What [`CompleteForgotPasswordAsync`](../services/auth-password-service#completeforgotpasswordasync) takes to finish a reset. No signed-in caller is needed, because the token is what proves who is asking. Its `ToString()` writes `***` in place of `Token`, `NewPassword`, and `ConfirmPassword`, so logging the record does not leak them.

<FrontmatterDocs/>

## Type signature

```csharp
public sealed record CompleteForgotPasswordRequest
{
    public string Token { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
    public string ConfirmPassword { get; set; } = string.Empty;
}
```
