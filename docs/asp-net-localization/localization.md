# Localization

Messages are JSON files under `messages/{language}/`, loaded per language on first use and cached for the life of the process unless `AutomaticReload` from the [`Localization`](./configuration) section is on. Each request negotiates one language from `Accept-Language` and resolves every key from that language.

## Message files

Every `.json` file in a language directory is loaded, and its keys are built like this:

- The file name is the first key segment, and nested objects flatten into dot-separated keys, so `"login": { "failed": "..." }` in `auth.json` is `auth.login.failed`.
- A top-level property named like the file collapses into the file's key, so `"auth"` in `auth.json` is `auth` rather than `auth.auth`.
- A trailing `.default` segment is removed, so an object can carry a message for its own key next to more specific ones.
- Only string values become messages. Keys and language directory names are matched case-insensitively.

```json
{
    "auth": "Authentication is required.",
    "login": {
        "failed": "Authentication failed",
        "locked": {
            "default": "Your account is locked.",
            "until": "Your account is locked until {0}."
        }
    }
}
```

The content root, the application's output folder, and the working directory are searched in that order, each one once. Within one root, files load in alphabetical order and a later file overwrites a key an earlier one defined; across roots, the first root to define a key keeps it. A file that is not valid JSON or cannot be read is skipped with a logged warning, and the rest of the language still loads.

A language with no messages is remembered as missing in a store bounded at 1024 tags, so a request naming an absent language does not search the disk again while its tag is in that store. With `AutomaticReload` on, the `messages/` directories that exist when the watchers are installed, normally at the first lookup, are watched, including their language subdirectories, and any change to a `.json` file in them clears every cached language and every remembered miss; a `messages/` directory created after the watchers are installed is not watched. When installing the watchers fails, a warning is logged, messages are still served without reloading, and a lookup at least a minute later tries again.

## Language negotiation

Every accepted language is tried in the client's preference order, each followed directly by its progressively shorter forms, with `DefaultLanguage` last. The first candidate that has any messages at all wins, and every key for that call is resolved from it alone. When no candidate has messages, the language is `DefaultLanguage` and every key comes back as itself.

For `Accept-Language: nl-BE,fr;q=0.9` with `DefaultLanguage` of `en`, the resolver tries:

```text
nl-BE  ->  nl  ->  fr  ->  en
```

So an application with `messages/nl/` but no `messages/nl-BE/` serves Dutch, and an application with neither serves French before English. A tag is shortened one subtag at a time, so `Accept-Language: zh-Hant-TW` tries:

```text
zh-Hant-TW  ->  zh-Hant  ->  zh  ->  en
```

Quality values decide the order between languages, so `nl-BE;q=0.2,fr;q=0.9` tries `fr` first, and each candidate is tried once even when the header repeats it. An entry weighted `0` is refused by the client and never tried.

A key the winning language does not define is returned as itself, and a warning naming the key and the language is logged. It is not looked up in the next candidate, so a partly translated language directory serves its own gaps.

::: warning
Each language is combined into a filesystem path when message files are resolved, so only a value matching the language-tag shape is ever a candidate: two or three letters, then `-` separated parts of two to eight letters or digits. The `*` wildcard and entries that do not match are dropped, and an entry the ASP.NET Core header parser reads only partly contributes the part it read, so `../en` becomes `en`, never a path outside `messages/`.
:::
