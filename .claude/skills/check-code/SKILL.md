---
name: check-code
description: Check the changed C# code of this repository for its style, its tests and its XML documentation, and fix what is wrong. Always use it before a commit, a push or a pull request with code in `packages/` or `tests/`, and when the user asks to check the code or its style.
argument-hint: "[--branch]"
---

# Check the code

Do the steps in this order. The documentation comes last, because the steps before it can still change the code.

## 1. The files

```sh
sh .claude/skills/check-code/scripts/check.sh list
```

It lists the changed files, the members without XML documentation or without `<author>` and `<since>`, the XML
documentation lines over 140 columns, and the types that no test names. Add `--branch` for every file of the branch:
when the user gives it, and before a pull request. Run the script with Git Bash.

The list helps, but it does not see everything: read each file completely.

## 2. The style

Read `.claude/rules/csharp.md` and the `CLAUDE.md` of each changed package. Go through the rules one by one for every
file, and fix each deviation in the whole file, also in lines that did not change. Change only the style, never what the
code does.

## 3. The tests

Every new or changed behaviour has a test, whenever that is possible. For each changed file in `packages/`:

1. Name what the code now does differently: each branch, each refused value and each fixed bug.
2. Find the test in `tests/<package>/` that fails when that behaviour breaks. A test that only names the type is not
   enough.
3. Write the missing tests, by the rules for tests.

No test is needed for a type without logic, such as options, a DTO or an enum, or for code that only registers or
connects other code. When a behaviour cannot be tested, tell the user which one and why.

Run `dotnet test --project tests/<package>` for every changed package, and for the packages that reference it. All
tests must pass.

## 4. The XML documentation

Use the `csharp-docs` skill for the changed files in `packages/`. Document every new type and member, and correct what
the change made wrong. When that skill is not installed, stop: `CLAUDE.md` has the install command.

- Give every new block, except an `<inheritdoc />`, an `<author>` with the GitHub username of the person you work for
  (`gh api user --jq .login`; `Almighty-Shogun` for the owner) and `<since>Unreleased</since>`. Never change an
  `<author>` or a `<since>` that is already there.
- Keep every XML documentation line at most 140 columns, indentation and `///` included:

  ```sh
  awk 'length($0)>140 && /^[ \t]*\/\/\//' packages/<package>/*.cs
  ```

Build afterwards with `dotnet build packages.slnx`. The build fails on missing documentation and broken `cref`s.

## 5. The documentation site

When the public API of a package changed, update its pages under `docs/<package-slug>/` by the rules in
`docs/CLAUDE.md`, and run `bun run docs:build`.

## 6. Verify

```sh
sh .claude/skills/check-code/scripts/check.sh verify
```

Use `--branch` here too when you used it in step 1. The script fails on a member without XML documentation, `<author>`
or `<since>`, on an XML documentation line over 140 columns, and on a type that no test names. Only when step 3 says
that such a type needs no test, give `--untested <file>` for it.

Verify only after steps 1 to 5 are done for every file.

## 7. The answer

No answer may scroll sideways: follow "Answers to the user" in the root `CLAUDE.md`. Name a change by its file and line
instead of showing the diff.

Tell the user, per point and only when there is something to say:

- which style you fixed, and where;
- which tests you added, and that all tests pass;
- what has no test, and why;
- that the documentation and the site pages are written.

When you changed code here, let the user look at it before the commit. Do not commit unless the user asked for it.
