# Monorepo

This repository contains the `AlmightyShogun.*` NuGet packages, their tests, and the VitePress documentation site that describes them. Package source lives under `packages/`, the test projects under `tests/`, documentation under `docs/`, and `packages.slnx` is the solution that contains every package and test project.

```text
nuget-packages/
    packages/
        AlmightyShogun.AspNet.Auth/
        AlmightyShogun.AspNet.Auth.Credentials/
        AlmightyShogun.AspNet.Core/
        AlmightyShogun.AspNet.Localization/
        AlmightyShogun.AspNet.MaintenanceMode/
        AlmightyShogun.AspNet.RequestValidation/
        AlmightyShogun.ConsoleCommands/
        AlmightyShogun.EntityFrameworkCore.ModelBuilding/
        AlmightyShogun.Hangfire.RecurringJobs/
        AlmightyShogun.Hosting.ConsoleLifetime/
        AlmightyShogun.Mail.Resend/
        AlmightyShogun.RemoteCommands/
        AlmightyShogun.Serilog/
        AlmightyShogun.Utils/
    tests/
        AlmightyShogun.*/
        Directory.Build.props
        Directory.Packages.props
    docs/
        .vitepress/
        guide/
        index.md
    .github/
        actions/
            collect-projects/
        workflows/
            ci.yml
            docs.yml
            release.yml
        CONTRIBUTING.md
    Directory.Build.props
    Directory.Packages.props
    global.json
    nuget.config
    package.json
    packages.slnx
    wrangler.toml
```

## Package groups

The packages are small on purpose. Each owns one application concern and can be installed on its own when an application needs only that concern.

- ASP.NET packages cover the shared web layer, authentication, credential login, localization, request validation, and maintenance mode.
- Operations packages cover console commands, recurring Hangfire jobs, host lifetime behavior, transactional email, remote command handling, and logging.
- The data package covers Entity Framework Core model building.
- `AlmightyShogun.Utils` provides the shared configuration, dependency-injection, JSON, and reflection helpers the others build on.

## Package dependencies

Project references are explicit in each `.csproj`. The arrows point from a package to the packages in this repository it depends on.

```text
AlmightyShogun.AspNet.Core
    -> AlmightyShogun.AspNet.Localization

AlmightyShogun.AspNet.Auth.Credentials
    -> AlmightyShogun.Utils
    -> AlmightyShogun.AspNet.Core
    -> AlmightyShogun.AspNet.Auth
    -> AlmightyShogun.AspNet.Localization
    -> AlmightyShogun.AspNet.RequestValidation

AlmightyShogun.AspNet.Auth
    -> AlmightyShogun.Utils
    -> AlmightyShogun.AspNet.Core
    -> AlmightyShogun.AspNet.Localization

AlmightyShogun.AspNet.Localization
    -> AlmightyShogun.Utils

AlmightyShogun.AspNet.MaintenanceMode
    -> AlmightyShogun.Utils
    -> AlmightyShogun.AspNet.Core

AlmightyShogun.AspNet.RequestValidation
    -> AlmightyShogun.AspNet.Core
    -> AlmightyShogun.AspNet.Localization

AlmightyShogun.ConsoleCommands
    -> AlmightyShogun.Utils

AlmightyShogun.Hangfire.RecurringJobs
    -> AlmightyShogun.Utils

AlmightyShogun.Hosting.ConsoleLifetime
    -> AlmightyShogun.Utils

AlmightyShogun.Mail.Resend
    -> AlmightyShogun.Utils

AlmightyShogun.RemoteCommands
    -> AlmightyShogun.Utils
```

`AlmightyShogun.Utils`, `AlmightyShogun.EntityFrameworkCore.ModelBuilding`, and `AlmightyShogun.Serilog` reference no other package here; they depend only on framework and NuGet references.

## Building and testing

Build the full solution from the repository root:

```sh
dotnet build packages.slnx
```

Build and test one package when working inside it:

```sh
dotnet build packages/AlmightyShogun.Utils/AlmightyShogun.Utils.csproj
dotnet test --project tests/AlmightyShogun.Utils
```

The tests of a package are in `tests/<package>/<package>.Tests.csproj` and use xUnit v3. `.github/workflows/ci.yml` runs every test project on Linux and Windows for each pull request that changes the packages, the tests, or the shared build files.

`Directory.Build.props` sets the target framework (`net11.0`), nullable reference types, implicit usings, the XML documentation file, and the shared package metadata for every package. NuGet package versions are declared centrally in `Directory.Packages.props`, so a `.csproj` lists a `PackageReference` without a version. The release workflow builds and packs every project under `packages/` before publishing to NuGet; local work should build and validate, never publish.

## Documentation

The documentation site is a Bun workspace under `docs/`. Install dependencies from the repository root and run the docs scripts through the root package scripts. The root `wrangler.toml` holds the Cloudflare deployment configuration that `.github/workflows/docs.yml` uses.

```sh
bun install
bun run docs:dev
bun run docs:build
```

Package documentation lives directly under `docs/{package-slug}/`. For example, `AlmightyShogun.AspNet.Auth` is documented under `docs/asp-net-auth/`.

## Versioning

Packages are versioned together. A GitHub release tag becomes the package version `.github/workflows/release.yml` uses when it builds, packs, and publishes every package. New XML documentation added during normal development uses `<since>Unreleased</since>` until the release process replaces it with the release version.
