# ASP.NET Request Validation

Validates request models through attributes, fluent rules, or both, on MVC controllers and minimal API endpoints alike. Rule failures are collected per field, keeping each field's first failure, and returned as a single `422` response with localized messages, so a client sees every invalid field at once.

A request the framework cannot read or bind is answered in the same shape. A JSON body that fails at a property, such as a value that does not convert to its property's type, is reported as a field error on that property in the same `422` response, and a request body that cannot be read at all is answered with the same `422`, except a body of an unsupported content type, which keeps its `415`, and a body whose declared `Content-Length` is over the size limit, which keeps its `413`. A query, route, or header value a minimal API endpoint cannot bind keeps its `400`, while a controller reports it as a field error in the `422` response.

Adopting it is one registration and one middleware call next to [ASP.NET Localization](/asp-net-localization/), plus an endpoint filter for each minimal API endpoint or route group; validators are found without registering them. The rules for a request type are built on its first validation and cached, so later requests cost a dictionary lookup rather than a reflection pass.

## Categories

- [Localization](./localization) &mdash; where validation messages come from and how keys are named.
- [Fluent Validation](./fluent-validation) &mdash; declaring rules in code instead of attributes.
- [Custom Rules](./custom-rules) &mdash; writing a rule with its own dependencies.
- [Extensions](./extensions/add-asp-net-validation) &mdash; registration and pipeline setup.
- [Validation Rules](./validation-rules/presence) &mdash; the full rule catalogue, grouped by family.
- [Services](./services/validation-rule-describer) &mdash; reading the declared rules at runtime.
- [Utilities](./utilities/validation-error-result) &mdash; returning a validation failure from a controller action.
- [Types](./types/comparison-target) &mdash; how a date comparison rule reads its target.
- [Records](./records/validation-error-response) &mdash; the response shapes and the result of a custom rule.

## Quick Example

::: code-group

```csharp [Program.cs]
using AlmightyShogun.AspNet.Core;
using AlmightyShogun.AspNet.Localization;
using AlmightyShogun.AspNet.RequestValidation;

builder.Services.AddControllers();

builder.Services
    .AddMessageLocalization(builder.Configuration)
    .AddExceptionHandling()
    .AddAspNetValidation();

WebApplication app = builder.Build();

app.UseHttpErrorResponses();
app.UseAspNetValidation();
app.MapControllers();

app.Run();
```

```csharp [SignupController.cs]
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("signup")]
public sealed class SignupController : ControllerBase
{
    [HttpPost]
    public IActionResult Post(SignupRequest request) => Ok();
}
```

```csharp [SignupRequest.cs]
using AlmightyShogun.AspNet.RequestValidation;

public sealed record SignupRequest
{
    [Email]
    [Required]
    public string Email { get; init; } = "";

    [Min(12)]
    [Required]
    public string Password { get; init; } = "";

    [RequiredWith(nameof(Password))]
    public string PasswordConfirmation { get; init; } = "";
}
```

```json [messages/en/validation.json]
{
    "email": "This field must be a valid email address.",
    "min": {
        "string": "This field must be at least {0} characters."
    },
    "required": {
        "default": "This field is required.",
        "with": "This field is required when {0} is present."
    }
}
```

:::
