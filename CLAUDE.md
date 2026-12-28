# Repository Instructions

These instructions apply to the whole repository. More specific instructions in subdirectories override this file.

## Repository

The `Almighty-Shogun/nuget-packages` monorepo: C#/.NET NuGet packages under `packages/`, their tests under `tests/`,
and a VitePress documentation site under `docs/`. Packages target `.NET 11` and are versioned together, CI using the
release tag as the version for every package.

## Before you start

- Read the README.md and CLAUDE.md of a package before you work in it.
- Use the skill that fits the work, see below.
- Build with `dotnet build packages.slnx` after every change to source or project files. Test a package with
  `dotnet test --project tests/<package>`.

## Skills

Use the skill for its task, and do not do the task by hand.

| Task | Skill |
|---|---|
| Check the style, the tests and the XML documentation of changed code | `check-code` |

`check-code` is in `.claude/skills/check-code/SKILL.md`. An agent that does not load it by itself reads that file and
follows it.

## Package Workflow

- Source code is authoritative. Work package by package in dependency order: a package after every package it
  references.
- Preserve unrelated user changes. The worktree may be dirty.
- Do not document or expose private, internal, or implementation-only APIs.
- Keep package namespaces aligned with the package name unless the user explicitly asks otherwise.
- When moving experimental code out of a package, preserve it in a temporary directory instead of deleting it.

## Rules

### C# code

- The rules for file structure, code style, dependency injection, options, comments, project files and tests are in
  [`.claude/rules/csharp.md`](.claude/rules/csharp.md). Claude Code loads them when you work on a `.cs` or `.csproj`
  file. When you do not have them, for example as another agent, read the file before you write or review C#.
- Formatting follows the `.editorconfig`.

### XML documentation

- Write none while you work on the code, because the code can still change. The `check-code` skill adds it before the
  commit.
- Never commit code in `packages/` without it: every new type and member has documentation, and the change left no
  wrong documentation behind. A request to commit is also the request for this documentation. Tests get none.
- Never write or change XML documentation (`///`) without the `csharp-docs` skill, also not a single line. This holds
  for every agent and sub-agent. That skill is the single standard for every package; do not let a package drift its
  own way.
- Give every block an `<author>` and a `<since>`. The author is the GitHub username of the person you work for
  (`gh api user --jq .login`). Never change an `<author>` that is already there. Do not add either tag below an
  `/// <inheritdoc />`.
- `<since>` records when a member was **added**, never when it was last changed. A new member gets
  `<since>Unreleased</since>` until the release process replaces it; reordering parameters, changing a signature, or
  rewriting a body leaves it alone.
- A `<since>` below `2.0.0` predates this monorepo. Each package was its own repository until the `2.0.0` move, so
  those versions have no matching tag here and are correct as written.
- `max_line_length` is **140 columns** for XML documentation, counting the indentation and the `///` prefix.

Check a package with:

```sh
dotnet build packages/<package>/<package>.csproj --no-incremental
awk 'length($0)>140 && /^[ \t]*\/\/\//' packages/<package>/*.cs
```

The build covers completeness and cref resolution, since `GenerateDocumentationFile` is on with no `NoWarn`. Neither
check can read a sentence: accuracy is checked by reading. Run `/csharp-docs packages/<package> --verify` for a full
pass. At minimum, whenever a body changes, re-read that member's whole doc block and correct what the change falsified.

### Configuration

- Options are classes named `*Options`, validated with data-annotation attributes and bound with `AddConfiguration<T>`,
  so invalid configuration stops the consumer's application at startup.

### README.md and CLAUDE.md files

- Give every package its own README.md (general information) and CLAUDE.md (instructions for that package). Use
  CLAUDE.md only, no AGENTS.md: other agents are pointed at the CLAUDE.md files.
- Keep a package CLAUDE.md minimal: a one-sentence purpose, `## Rules` and a short `## How it works`. A line stays only
  if an agent would break something without it and could not see the fact from the code in a minute. No layout, no
  type or registration lists, nothing the code shows.
- Every package README.md follows this template. Add no other information; how-to information goes in `docs/`:

  ````markdown
  # 🚀 `<package>`

  <One sentence describing what the package does.>

  ## 📃 Prerequisites
  - **[.NET](https://dotnet.microsoft.com/)**: >= 11

  ## 📦 Building

  ```sh
  dotnet build packages/<package>/<package>.csproj
  ```
  ````

## Documentation

Documentation lives in `docs/` and uses VitePress. `docs/CLAUDE.md` owns all documentation structure, style, and
validation rules: read it before you write a page. High-level:

- Pages live directly under `docs/{package-slug}/`, the slug being lowercase kebab case, so
  `AlmightyShogun.AspNet.Auth.Credentials` becomes `asp-net-auth-credentials`.
- When the public API of a package changes, update its pages under `docs/{package-slug}/` in the same change.
- Write documentation manually after inspecting the current package source. Do not use a generation script.
- Every documented public API page must be reachable from the VitePress sidebar.
- Do not silently change documentation conventions. Explain broad convention changes before applying them.
- Run `bun install` once, then build the site with `bun run docs:build` after every change to the documentation, the
  VitePress config or the docs theme.

## Git

- Do not commit, push or open a pull request unless the user asks.
- Run the `check-code` skill before every commit, push and pull request with C# code.
- Open a pull request only for a change to the code in `packages/` or `tests/`, one per package, with its tests and
  everything else that belongs to that package's change: its documentation pages, its README.md, its CLAUDE.md and XML
  documentation. Commit any other change to `main` directly, without a branch or a pull request: configuration,
  instructions, the documentation site, and a change that is only text inside a package (its README.md, its CLAUDE.md
  or XML documentation).
- `.github/CONTRIBUTING.md` owns the rules for branch names, commit messages and pull requests.

## Releasing

User-level release skills should use these repository overrides.

- Publishing is CI-driven: when a GitHub release is published, `.github/workflows/release.yml` builds, packs and
  publishes every package to nuget.org. Do not run publish commands locally.
- `.github/workflows/ci.yml` runs the tests on pull requests. `.github/workflows/docs.yml` builds and deploys the
  documentation site when a release is published, and can be started from the Actions tab to update the site without a
  release.
- Before releasing, replace exact `<since>Unreleased</since>` markers under `packages/` with `<since><version></since>`,
  and commit only those with `chore: prepare release metadata for <version>`.
- Release checks: `dotnet build packages.slnx --configuration Release`, `bun run docs:build`, and
  `dotnet test --project tests/<package>` for every test project.
