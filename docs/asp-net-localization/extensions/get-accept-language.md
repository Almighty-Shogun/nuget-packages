---
returns: The preferred language, always matching the language-tag shape; `null` when the header is absent or leaves no usable entry.
---

# GetAcceptLanguage

Reads the highest-ranked language from the request `Accept-Language` header after the quality values are applied, so `nl;q=0.2,fr;q=0.9` yields `fr` rather than `nl`. It returns the first entry of [`GetAcceptLanguages`](./get-accept-languages), so the `*` wildcard, entries weighted `0`, and anything that does not match the language-tag shape are skipped first.

## Usage

```csharp
using Microsoft.AspNetCore.Mvc;
using AlmightyShogun.AspNet.Localization;

[ApiController]
[Route("preferences")]
public sealed class PreferencesController : ControllerBase
{
    [HttpGet("language")]
    public IActionResult Get() => Ok(Request.GetAcceptLanguage() ?? "en");
}
```

::: warning
The returned value is used as a directory name when message files are resolved, so only a value matching the language-tag shape is returned: two or three letters, then `-` separated parts of two to eight letters or digits. An entry the ASP.NET Core header parser reads only partly contributes the part it read, so `../en` yields `en`, never a path.
:::

<FrontmatterDocs/>

## Type signature

```csharp
public string? GetAcceptLanguage();
```
