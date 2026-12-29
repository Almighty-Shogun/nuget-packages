# Localization

Auth resolves the message for each of its [exceptions](./exceptions) through [ASP.NET Localization](/asp-net-localization/localization), which loads JSON files from `messages/{language}` and uses each file name as the message group. Every message this package's exceptions produce lives in the `auth` group, while a request refused by authorization is described by the `http-error.401` and `http-error.403` [messages of ASP.NET Core](/asp-net-core/http-error-messages). The exception messages reach the client only once [`UseHttpErrorResponses`](/asp-net-core/extensions/use-http-error-responses) is in the pipeline, since without it the exceptions still map but nothing writes the response they map to.

## Auth Messages

Create `messages/{language}/auth.json` for every language the API should support. The package ships no message files, so a missing key reaches the client as itself, such as `auth.unknown-app`.

::: warning
The `auth` file is shared with [ASP.NET Auth Credentials](/asp-net-auth-credentials/localization) when both packages are installed. Add these keys alongside the ones that page lists rather than replacing the file, or that package's messages resolve to their raw keys.
:::

::: code-group

```json [messages/en/auth.json]
{
    "missing-user-id": "The request is not associated with a signed-in user.",
    "missing-refresh-token": "This request requires a refresh token.",
    "unknown-app": "This application is not available on this address."
}
```

```json [messages/nl/auth.json]
{
    "missing-user-id": "De aanvraag is niet gekoppeld aan een ingelogde gebruiker.",
    "missing-refresh-token": "Deze aanvraag vereist een vernieuwingstoken.",
    "unknown-app": "Deze applicatie is niet beschikbaar op dit adres."
}
```

```json [messages/fr/auth.json]
{
    "missing-user-id": "La requête n'est associée à aucun utilisateur connecté.",
    "missing-refresh-token": "Cette requête nécessite un jeton de rafraîchissement.",
    "unknown-app": "Cette application n'est pas disponible à cette adresse."
}
```

:::
