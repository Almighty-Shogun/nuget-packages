---
fields:
    - name: LocalizationOptions
      description: The optional `Localization` section, bound by [`AddMessageLocalization`](./extensions/add-message-localization). Every value has a default, so an application can register the services without adding the section at all.
      fields:
          - name: DefaultLanguage
            description: Language used when the request does not ask for one, and the last [negotiation](./localization#language-negotiation) candidate, tried after every accepted language and its shorter forms. Validated at startup against the shape a message directory must have, two or three letters then `-` separated parts of two to eight letters or digits, so a malformed value fails the host. Point it at a language that actually has message files, since it ends the fallback chain and a key missing there reaches the client verbatim.
            type: string
            default: en

          - name: AutomaticReload
            description: Watches the `messages/` directories that exist when the watchers are installed, normally at the first message lookup, and clears the cache when a `.json` file in them changes, so edits apply without a restart. A `messages/` directory created after the watchers are installed is not watched. When installing the watchers fails, a warning is logged, messages are still served without reloading, and a lookup at least a minute later tries again.
            type: bool
            default: 'false'
---

# Configuration

The `Localization` section decides which language a message resolves in and whether message files are watched for changes. It is optional, and adding it is only worth doing to change one of the defaults below.

```json
{
    "Localization": {
        "DefaultLanguage": "en",
        "AutomaticReload": false
    }
}
```

::: warning
`AutomaticReload` uses a file watcher, which does not fire reliably on container bind mounts or network filesystems. On those, an edit may go unnoticed until the process restarts.
:::

<FrontmatterDocs/>
