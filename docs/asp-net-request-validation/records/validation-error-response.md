---
fields:
    - name: Errors
      description: One entry per field that failed, keyed by the field name a client sees and holding that field's first failure as a [`ValidationRuleError`](./validation-rule-error). A rule failure or a JSON conversion failure on a property renamed with `[JsonPropertyName]` is keyed under that name, and a model-binding failure inside a nested object keeps its full path, such as `billingAddress.street` or `items[0].name`. Empty for a request body that could not be read at all, such as one that is not JSON.
      type: 'IReadOnlyDictionary<string, ValidationRuleError>'
---

# ValidationErrorResponse

Represents the standardized validation error response body returned by ASP.NET Request Validation. It extends ASP.NET Core [`HttpErrorResponse`](/asp-net-core/records/http-error-response) with field-level validation errors grouped under `Errors`, so the outer three fields are the error body every package shares and `Errors` is what this package adds. The responses this package writes for a rule failure, a model-binding failure, or an unreadable body all have this shape, its `Error` being `validation_error` on a `422` and `bad_request`, `payload_too_large`, or `unsupported_media_type` on a `400`, `413`, or `415`, while the framework's own responses listed on [`UseAspNetValidation`](../extensions/use-asp-net-validation) do not; the [Localization](../localization#response-descriptions) page shows a full response.

<FrontmatterDocs/>

## Type signature

```csharp
public sealed record ValidationErrorResponse : HttpErrorResponse
{
    public required IReadOnlyDictionary<string, ValidationRuleError> Errors { get; init; }
}
```
