---
returns: The accepted languages in client preference order, without duplicates, each matching the language-tag shape, or an empty list when the header is absent or leaves no usable entry.
---

# GetAcceptLanguages

Reads every language from the request `Accept-Language` header, ordered by the quality value the client assigned, highest first, counting a missing weight as `1`. An entry weighted `0` is dropped rather than ranked last, since that is the client saying it will not accept that language, and so are the `*` wildcard, any value that does not match the language-tag shape, and a repeat of an earlier language. Use [`GetAcceptLanguage`](./get-accept-language) when only the top preference matters, and see [language negotiation](../localization#language-negotiation) for how the full list is walked.

## Usage

```csharp
using Microsoft.AspNetCore.Mvc;
using AlmightyShogun.AspNet.Localization;

[ApiController]
[Route("preferences")]
public sealed class PreferencesController : ControllerBase
{
    [HttpGet("languages")]
    public IActionResult Get()
    {
        IReadOnlyList<string> languages = Request.GetAcceptLanguages();

        return Ok(languages.Count > 0 ? languages : ["en"]);
    }
}
```

::: warning
Each value is used to build a filesystem path when message files are resolved, so only a value matching the language-tag shape is returned: two or three letters, then `-` separated parts of two to eight letters or digits. An entry the ASP.NET Core header parser reads only partly contributes the part it read, so `../en` yields `en`, never a path.
:::

<FrontmatterDocs/>

## Type signature

```csharp
public IReadOnlyList<string> GetAcceptLanguages();
```
