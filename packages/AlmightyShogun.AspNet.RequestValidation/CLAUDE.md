# AlmightyShogun.AspNet.RequestValidation

Validates ASP.NET Core requests with attribute and fluent rules, and writes every failure as a
`ValidationErrorResponse`.

## Rules

- **Every error body is a `ValidationErrorResponse`.** It derives from Core's `HttpErrorResponse` and only adds
  `errors`, so the base fields stay the same as every other error of the app. Build every body with
  `ValidationErrorResponseFactory`, also for 400, 413 and 415.
- **The top-level `error` is `validation_error` only on 422.** A 400, 413 or 415 body uses Core's name
  (`bad_request`, `payload_too_large`, `unsupported_media_type`), whether or not rules ran. Core's
  `HttpErrorCodes` is internal, so `ValidationErrorResponseFactory.ToErrorCode` repeats those three names: keep
  them equal to Core's.
- **Message keys are public contract.** Consumers translate them in their message files, and
  `docs/asp-net-request-validation/localization.md` lists them. A field error's `code` (the first 32 bits of the key's
  SHA-256) and `error` (the key in snake case) come from the key (`Models/ValidationError.cs`), so renaming a key
  changes all three.
- **MVC and minimal APIs answer the same request with the same status and body.** MVC goes through
  `RequestBodyValidationFilter`, `RequestValidationFilter` and `ModelStateValidationResponseFactory`; minimal APIs
  through `InvalidRequestBodyMiddleware` and `EndpointValidationFilter`. Change both sides together, and keep the
  shared helpers shared: `ValidationErrorResponseFactory.CreateInvalidBody`, `ModelStateValidationExtractor` and
  `RequestBodySizeLimit`. `docs/asp-net-request-validation/localization.md` lists the documented differences: add any
  new one there.
- **Leave the application's own responses alone.** `PostConfigure<ApiBehaviorOptions>` replaces only a missing or
  MVC's own `InvalidModelStateResponseFactory`, and the middleware rewrites only the bare 413 and 415 that the
  framework writes.
- **Presence rules decide with `ValidationValue.IsBlank`, value rules skip with `IsEmpty`.** Whitespace-only text is no
  value for `Required`, `Filled`, `Prohibited`, the `*If`/`*Unless`/`*With*` rules and `Prohibits`, but the value
  rules still check it. `Present` and `Missing` test only for `null`.
- **Rules are built once per request type and shared by every request** (`ValidationRuleCache` is a singleton). Keep
  a rule immutable after its constructor.
- **Deduplication compares every instance field of a rule by reflection** (`ValidationRuleIdentity`). Exclude a field
  that is derived from the configuration there, as `_normalizedValues` is, or equal rules stop merging.
- **Never take `IMessageResolver` or `ValidationResponseWriter` in a singleton.** A consumer may register the resolver
  as scoped, so the writer is scoped too, and `InvalidRequestBodyMiddleware` takes it as an `InvokeAsync` parameter.
- **Named exceptions to the DI rules of `.claude/rules/csharp.md`:**
  - Rules are built once and cached, so `ValidateAsync` takes the request's `IServiceProvider` (`RequestValidator`
    injects it), and `CustomValidationRuleAdapter` resolves the consumer's rule type from it per request, or activates
    it with `ActivatorUtilities`.
  - `ModelStateValidationResponseFactory.Create` resolves `IMessageResolver` from `HttpContext.RequestServices`: it is
    MVC's `InvalidModelStateResponseFactory`, a framework callback that receives only the `ActionContext`.
  - `ValidationErrorResponseFactory` and `ValidationBag.ToErrorDictionary` are static and take an `IMessageResolver`,
    because the public static `ValidationErrorResult.Create(IMessageResolver, …)` builds the same body. Keep that
    signature: changing it breaks consumers.
- **The image readers read at most the first 1 MiB of an upload, plus each top-level box header of an ISO base-media
  file, each top-level chunk header of a WebP and the 2 bytes after a BMP's pixel data or ICC profile, and never throw
  on its bytes.** The docs promise the limit, and a crafted header must give no dimensions, not a 500: check every
  offset and size against the bytes left before adding them, and bound every loop by those bytes.

## How it works

- `AddAspNetValidation` sets `RouteHandlerOptions.ThrowOnBadRequest`, so a minimal-API binding failure reaches
  `InvalidRequestBodyMiddleware` as a `BadHttpRequestException`. A JSON error at a property becomes a field error;
  any other unreadable body becomes `validation.invalid-body`, or `http-error.413`/`http-error.415` at that status.
- The middleware recognises routing's 415 endpoint by its display name `415 HTTP Unsupported Media Type`, and rewrites
  a bare 413 only when the declared `Content-Length` exceeds the server's limit; a `BadHttpRequestException` with 413
  is always rewritten.
- `AddEndpointFilter<EndpointValidationFilter>` activates the filter per call from the request's services, so the
  filter needs no registration of its own.
