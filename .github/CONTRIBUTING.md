# 🤝 Contributing

All commit messages, branches, issues and pull requests are in English.

## 🪵 Git

### Branches

- **Main**: the `main` branch holds the latest merged work. The packages are built from it and published to
  [nuget.org](https://www.nuget.org/) when a GitHub release is published, so `main` can be ahead
  of the latest release.
- **Work branches**: every change to the code in `packages/` or `tests/` goes on its own branch and reaches `main`
  through a pull request, together with the tests, documentation pages, README, `CLAUDE.md` and XML documentation
  that belong to it. Any other change is committed to `main` directly: instructions, configuration, the documentation
  site, and a change that is only text inside a package (its README, its `CLAUDE.md` or XML documentation).

The prefix of a work branch says what kind of change it holds:

- `feat/*`: something is added, such as a package or a capability.
- `fix/*`: something was wrong, such as a bug or broken behaviour.
- `improvement/*`: behaviour that already worked is reworked, with nothing added and nothing fixed.
- `chore/*`: maintenance that changes neither what a consumer can do nor how the code runs, such as a removal, a rename
  or a dependency update.
- `docs/*`: documentation only.
- `test/*`: tests only.

### Commit messages

Commit messages are bound to the following template:

- `<type>: <message>`
- `<type>(feature): <message>`
- `<type>(feature): <message> [<issue-number>]`

The type is `feat`, `fix`, `improvement`, `chore`, `docs` or `test`, with the same meaning as the branch prefixes, and
the message starts in lowercase: `fix: correct cycle detection in validation rule identities`.

### Pull requests

- A pull request covers one package: its code, its tests, and its pages under `docs/`. A change to the public API updates
  those pages in the same pull request. Shared changes that a package needs go into their own pull request first.
- The title is `<Kind>: <summary>`, where the kind matches the branch prefix: `Feature`, `Bugfix`, `Improvement`,
  `Chore`, `Docs` or `Test`.
- The tests run on Linux and Windows for every pull request that is not a draft and changes `packages/`, `tests/`, the
  test workflow `.github/workflows/ci.yml`, its actions in `.github/actions/` or one of the shared build files in the
  root: `Directory.Build.props`, `Directory.Packages.props`, `global.json`, `packages.slnx` and `nuget.config`. Both
  must pass before it is merged.
- After the merge, `.github/workflows/pr-branch.yml` deletes the branch on GitHub. It keeps the branch when commits
  were pushed to it after the merge, or when another open pull request uses it.

## 🔨 Building and testing

- **[.NET](https://dotnet.microsoft.com/)**: >= 11

Build every package with `dotnet build packages.slnx`, or one with `dotnet build packages/<package>/<package>.csproj`.
Each package has its own test project in `tests/<package>/`, which runs with `dotnet test --project tests/<package>`.

The documentation site in `docs/` needs [Bun](https://bun.sh/). Run `bun install` once, then `bun run docs:dev` to edit
the pages with a live preview and `bun run docs:build` to check them. The rules for the pages are in
[`docs/CLAUDE.md`](../docs/CLAUDE.md).

## 📏 Code rules

The C# rules are in [`.claude/rules/csharp.md`](../.claude/rules/csharp.md): file structure, member order, code style,
dependency injection, options, tests and project files. The root [`CLAUDE.md`](../CLAUDE.md) holds the rules for XML
documentation, and each package adds its own rules in its `CLAUDE.md`. Every member needs XML documentation with an
`<author>` and a `<since>`; the build fails when a public one has none.
