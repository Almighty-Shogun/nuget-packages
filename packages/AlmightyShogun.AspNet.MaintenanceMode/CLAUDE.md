# AlmightyShogun.AspNet.MaintenanceMode

Adds a file-backed maintenance mode to ASP.NET Core: middleware that blocks requests during a window and a service
that enables and disables it.

## Rules

- **The configuration section is `Maintenance`.** Consumers' `appsettings.json` depend on the name.
- **The state file is `maintenance.json` in the content root, with no option to move it.** Operators and other
  instances edit or watch that file.
- **Fail closed.** A state file that exists but is corrupt or cannot be read keeps maintenance enabled: with the last
  known enabled state when the file cannot be read and that state has not expired, else with the configured defaults.
  While the file is unreadable, remember the time of the last attempt and serve the fail-closed result without touching
  the disk until the interval has passed; never treat the unreadable outcome as the file's content. Never show a
  visitor the parse error; it goes to the log.
- **The state file means enabled until it expires.** Expiry is decided at read time (`AutoDisableWhenExpired` and
  `EndsAt` at or before now). Only `DisableAsync` deletes the file; never delete it on expiry.
- **A `/` path prefix is invalid.** It would allow every request: configuration fails startup, `EnableAsync` throws and
  the state file entry is skipped.

## How it works

- `FileMaintenanceStore` caches the last read for one second, then opens the file again and parses it only when its
  bytes differ from the cached bytes, so other instances' changes show within about a second. Its own writes update
  the cache at once. It reads with `FileShare.ReadWrite | FileShare.Delete`, and retries a read, replace or delete
  that another process blocks.
- `MaintenanceService` resolves each read state once into a `MaintenanceSnapshot` (normalized paths, parsed address
  set) and reuses it until the store returns another state. Time, the retry delays included, comes from the registered
  `TimeProvider`; the middleware reads it once per request.
- IPv4 entries are accepted only in canonical dotted-quad form. An IPv6 entry without a scope matches every scope; one
  with a scope matches only that scope. A scope that does not resolve to a non-zero ID makes the entry invalid.
