# LanguageProvider

Decides which languages a request wants. The default implementation reads the `Accept-Language` header, falling back to `DefaultLanguage` from [`LocalizationOptions`](../configuration) when there is no request or the header leaves no usable language tag.

## GetLanguage

Returns the single best language for the current request, ignoring any lower-ranked alternative the caller would accept. Never blank: with nothing to negotiate from it returns the configured default, since the result is looked up as-is.

```csharp
using System.Globalization;
using AlmightyShogun.AspNet.Localization;

public sealed class CurrencyFormatter(ILanguageProvider languageProvider)
{
    public string Format(decimal amount) => amount.ToString("C", new CultureInfo(languageProvider.GetLanguage()));
}
```

::: warning
The returned value is used as a directory name when message files are resolved, so the message provider accepts only a well-formed language tag: two or three letters, then any number of `-` separated parts of two to eight letters or digits. A replacement implementation that returns raw user input therefore resolves no messages for that value, with a logged warning, rather than reading elsewhere on disk.
:::

### Type signature

```csharp
public string GetLanguage();
```

## GetLanguages

Returns every language the caller accepts, in preference order, so [`MessageResolver`](./message-resolver) can try a lower-ranked language before falling back to the configured default. Never empty, and a provider with nothing to rank returns a single entry.

It has a default implementation returning just `GetLanguage()`, so a custom provider that only knows one language implements `GetLanguage` alone and inherits this.

```csharp
using AlmightyShogun.AspNet.Localization;

public sealed class ArticleService(ILanguageProvider languageProvider)
{
    public string? FindBestTranslation(IReadOnlyDictionary<string, string> byLanguage)
        => languageProvider.GetLanguages()
            .Select(language => byLanguage.GetValueOrDefault(language))
            .FirstOrDefault(translation => translation != null);
}
```

### Type signature

```csharp
public IReadOnlyList<string> GetLanguages() => [GetLanguage()];
```
