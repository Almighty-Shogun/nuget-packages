# ValidationErrorResult

Builds the standardized validation error result for a single field. The helper exists for controller actions that need to return the same response shape produced by automatic request validation, for a failure the rules cannot express, such as a uniqueness check against the database.

## Create

Creates an [`HttpErrorResult`](/asp-net-core/types/http-error-result) with status code `422`, the top-level `validation_error` identifier, and a single field error resolved from the supplied validation message key. Nothing here converts the field name, since this path has no property to read a serialization name from, so spell it the way the client sees it. A key outside the package catalog, such as `validation.unique` below, needs an entry in your own [message files](../localization).

::: code-group

```csharp [Program.cs]
using AlmightyShogun.AspNet.Localization;
using AlmightyShogun.AspNet.RequestValidation;

builder.Services.AddControllers();

builder.Services
    .AddMessageLocalization(builder.Configuration)
    .AddAspNetValidation()
    .AddSingleton<InvitationStore>();
```

```csharp [InvitationsController.cs]
using Microsoft.AspNetCore.Mvc;
using AlmightyShogun.AspNet.Core;
using AlmightyShogun.AspNet.Localization;
using AlmightyShogun.AspNet.RequestValidation;

[ApiController]
[Route("invitations")]
public sealed class InvitationsController(IMessageResolver messageResolver, InvitationStore invitationStore) : ControllerBase
{
    [HttpPost]
    public IActionResult Create(CreateInvitationRequest request)
    {
        if (invitationStore.Exists(request.Email))
            return ValidationErrorResult.Create(messageResolver, "email", "validation.unique");

        invitationStore.Add(request.Email);

        return NoContent();
    }
}
```

```csharp [InvitationStore.cs]
public sealed class InvitationStore
{
    private readonly HashSet<string> _emails = new(StringComparer.OrdinalIgnoreCase);

    public bool Exists(string email) => _emails.Contains(email);

    public void Add(string email) => _emails.Add(email);
}
```

```csharp [CreateInvitationRequest.cs]
using AlmightyShogun.AspNet.RequestValidation;

public sealed class CreateInvitationRequest
{
    [Email]
    [Required]
    public string Email { get; init; } = string.Empty;
}
```

:::

### Type signature

```csharp
public static HttpErrorResult Create(IMessageResolver messageResolver, string field, string key, params object?[] parameters);
```
