# AlmightyShogun.AspNet.Localization

Negotiates a request language from `Accept-Language` and resolves message keys from JSON files under
`messages/{language}/`.

## Rules

- **A language tag is validated before it touches the filesystem.** `GetAcceptLanguages` and
  `JsonMessageProvider.GetMessages` both check `LanguageTag.IsValid`, the second for a custom `ILanguageProvider`. The
  docs promise this as the guard against directory traversal, so keep both checks.
- **Consumer registrations win.** `ILanguageProvider`, `IMessageResolver`, `IMessageProvider` and `TimeProvider` are
  added with `TryAddSingleton`, so an earlier registration or a second `AddMessageLocalization` call is kept. The
  middleware takes `IMessageResolver` in `InvokeAsync`, not its constructor, because a consumer may register a scoped
  resolver.
- **Each cache entry is tagged with the version read before loading.** `GetMessages` reads `_cacheVersion` before it
  loads and tags the result (or the miss) with it, so an entry loaded during a file change is stale at once. The
  re-check before storing only stops a stale entry from overwriting a newer one.
- **`_watching` turns true only once the watchers are installed.** A failed setup disposes what it created, logs a
  warning and does not throw; a later lookup retries it once a minute of elapsed time has passed
  (`_setupFailureTimestamp`, a monotonic timestamp from the injected `TimeProvider`, so a clock change cannot delay it).
  `Dispose` sets `_watching` to stop watching after disposal.
- **`JsonMessageProvider` loads message files on lookup, not in its constructor.** This is the named exception to the
  `.claude/rules/csharp.md` rule that a class loads a file in its constructor: each language loads on its first lookup
  and reloads after a change. Options are still read in the constructors.
- **The configuration section is `Localization`.** Consumers' `appsettings.json` depend on the name.

## How it works

- `JsonMessageResolver` tries each accepted language, then its shorter forms (`nl-BE` → `nl`), then `DefaultLanguage`.
  The first language with any messages serves every key; a key missing there is returned as itself.
- `JsonMessageProvider` searches the content root, `AppContext.BaseDirectory` and the working directory, each once.
  Within a root, files load in alphabetical order and a later file overwrites a key; across roots, the first root
  keeps it. A language without messages is remembered in a size-bounded miss cache.
- With `AutomaticReload`, watchers on the `messages/` directories that exist at the first successful setup bump
  `_cacheVersion` when a `*.json` file in them or their subdirectories changes, or a watcher reports an error, which
  invalidates every cached language and miss. A directory change, such as a new `fr/`, raises no event until a `.json`
  file in it changes. While the setup fails, lookups serve messages without reload and the setup is retried at most
  once per minute.
