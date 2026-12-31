---
fields:
    - name: Token
      description: The token from the verification email, submitted in the form it was sent rather than decoded or trimmed. It identifies the user on its own, so nothing else about the account is submitted with it.
      type: string
---

# CompleteEmailVerificationRequest

What [`CompleteVerificationAsync`](../services/auth-email-service#completeverificationasync) and [`CompleteEmailChangeAsync`](../services/auth-email-service#completeemailchangeasync) both take to redeem a token. The endpoint receiving it decides which flow is being completed, so the record carries no field naming one; a token presented on the endpoint of the other [purpose](../types/email-verification-purpose) is refused. Its `ToString()` writes `***` in place of `Token`, so logging the record does not leak it.

<FrontmatterDocs/>

## Type signature

```csharp
public sealed record CompleteEmailVerificationRequest
{
    public string Token { get; set; } = string.Empty;
}
```
