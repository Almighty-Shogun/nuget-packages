# Contributing

Contributions should stay focused on one package or one documentation area at a time. The source code is authoritative, so public API changes should be made in the package first and then reflected in the docs. The full Git rules are in [CONTRIBUTING.md](https://github.com/Almighty-Shogun/nuget-packages/blob/main/.github/CONTRIBUTING.md), and the code rules are in the root [CLAUDE.md](https://github.com/Almighty-Shogun/nuget-packages/blob/main/CLAUDE.md).

## Local setup

Clone the repository, install the documentation dependencies, and build the package solution once before making changes.

```sh
git clone https://github.com/Almighty-Shogun/nuget-packages.git
cd nuget-packages
bun install
dotnet build packages.slnx
```

Package work needs a .NET 11 SDK as the local `dotnet`. Bun is used for the VitePress documentation site.

## Package changes

Work package by package and keep namespaces aligned with the package name. Do not expose implementation-only classes or members just because they are useful internally. A package `.csproj` inherits the target framework, nullable and implicit-usings settings, documentation file, and package metadata from the root `Directory.Build.props`, so it declares only what is specific to the package.

When adding or changing public APIs:

- Add or update XML documentation on the source API, keeping each line within 140 columns, counting the indentation and the `///` prefix.
- Use `<since>Unreleased</since>` for new XML documentation during normal development.
- Keep `/// <inheritdoc />` as the only XML documentation block when inherited docs are used.
- Update the matching package docs under `docs/{package-slug}/`.
- Test the change in `tests/<package>/`, and run those tests before opening the pull request.
- Build the solution before handing off the change.

```sh
dotnet build packages.slnx
dotnet test --project tests/AlmightyShogun.AspNet.Auth
```

For a single-package check during active work, build that package directly:

```sh
dotnet build packages/AlmightyShogun.AspNet.Auth/AlmightyShogun.AspNet.Auth.csproj
```

List the lines in a package that exceed the 140-column limit:

```sh
awk 'length($0)>140 {print FILENAME":"FNR}' packages/<Package>/*.cs
```

## Documentation changes

Documentation is written manually after inspecting the current package source. Do not generate API docs from scripts or document private/internal implementation details.

Run the docs site locally while editing:

```sh
bun run docs:dev
```

Build the static VitePress site before handing off documentation changes:

```sh
bun run docs:build
```

When a public package API changes, update its page, sidebar entry, examples, type signatures, configuration pages, and dependency notes where relevant.

## Pull requests

A change to the code in `packages/` or `tests/` goes on its own branch and reaches `main` through a pull request, together with its tests and documentation pages. A pull request covers one package; a shared change that a package needs goes into its own pull request first. Documentation, configuration, and instruction changes are committed to `main` directly.

Keep pull requests scoped and easy to review. Prefer more focused commits over one large commit that mixes package source, docs, project metadata, and workflow changes.

Before opening a pull request:

- Build the package solution when source or project files changed.
- Build the docs when documentation, VitePress config, or docs theme files changed.
- Keep unrelated dirty work out of the branch.
- Do not publish NuGet packages locally.
- Do not edit release metadata unless preparing an approved release.

`.github/workflows/ci.yml` runs the tests on Linux and Windows for every pull request that is not a draft and changes `packages/`, `tests/`, or one of the shared build files in the root: `Directory.Build.props`, `Directory.Packages.props`, `global.json`, `nuget.config`, and `packages.slnx`. Both must pass before it is merged.

## Release flow

Publishing is CI-driven, so never publish a package or the site by hand. Publishing a GitHub release starts two workflows:

- `release.yml` &mdash; checks that the release tag is a semantic version, builds and packs every package with the tag as the package version, and pushes the `.nupkg` files to NuGet.
- `docs.yml` &mdash; builds and deploys this site. It can also be started from the Actions tab, which updates the site without a package release.

Release preparation replaces `<since>Unreleased</since>` markers in package XML documentation with the release version. That metadata change should be committed separately from normal feature or fix work.
