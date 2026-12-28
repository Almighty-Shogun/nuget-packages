---
paths:
  - "**/*.cs"
  - "**/*.csproj"
---

# C# rules

These rules hold for all C# code and project files in `packages/` and `tests/`. The `check-code` skill checks them
before every commit.

When you see code that does not follow these rules, fix it, also when the user wrote it and did not ask for it. Change
only the style, never the behaviour, and tell the user what you fixed. Do not touch generated code. In a package that
the feature or fix does not touch, report the code instead of changing it.

## File structure

- Give every class, interface, struct, record and enum its own file. A generic and a non-generic type with the same
  name (`Name` and `Name<T>`) may share one file. Do not use nested types.
- Give every new type one responsibility. Split a type that does several things into one type per responsibility,
  each in its own file. Do not use partial types for this unless the user asks.
- Every file declares its package's namespace (`namespace AlmightyShogun.AspNet.Auth;`), whatever its folder. Folders
  group files by feature (`Rules/`, `Services/`, `Middleware/`, ...).
- Order the members of a file in three groups: properties, constants, fields and events together; then constructors;
  then methods. In each group, order by access: public, protected, private, internal. An explicit interface
  implementation counts as public. Within one access level of the first group, sort from shortest to longest line,
  whatever the kind. An indexer counts as a property; a multi-line member is measured by its first line; attribute
  lines do not count. Exception: the properties of a database entity keep the column order. Example:

  ```csharp
  public abstract class QuestTracker
  {
      public const int MaxActive = 30;

      public event Action<Quest>? Started;

      public int ActiveCount => _active.Count;

      protected ILogger Logger { get; }

      private const string _logCategory = "Quest";

      private readonly Dictionary<uint, Quest> _active = [];

      private static readonly TimeSpan _timeout = TimeSpan.FromMinutes(5);

      internal IReadOnlyCollection<Quest> Active => _active.Values;

      protected QuestTracker(ILogger logger)
      {
          Logger = logger;
      }

      public bool TryStart(Quest quest) { ... }

      protected virtual void OnStarted(Quest quest) { ... }

      private void Log(Quest quest) { ... }

      internal void Finish(uint id) { ... }
  }
  ```

- When an interface belongs to one implementation (`AppHostResolver` and `IAppHostResolver`), declare the properties
  and methods in the same order in both.

## Code style

- Align new and changed code with the standards and code style the package already uses.
- Keep each package's public surface minimal: make public only what a consumer needs, everything else internal. A
  member of an internal type may be public.
- Name private fields, private constants included, in `_camelCase`.
- Pass arguments without parameter names: `Flush(false)`, not `Flush(flush: false)`. Exception: name an argument when
  you skip an optional one before it (`registerAsBaseType: false`).
- Prefer patterns over `==` and `!=`: `x is null`, `x is not null`, `x is 0`, `x is { }`, or a combined range such as
  `x is >= 0 and < 10`. A single comparison stays an operator: `x < 2`, not `x is < 2`.
- Do not let a tuple type such as `(T1 X1, T2 X2)` cross a file boundary. A tuple that stays in one file (for example
  the return of a private method used only there) is allowed; otherwise use a struct or record.
- Sort the attributes on a property or class from shortest to longest whole line, arguments included:

  ```csharp
  [Key]
  [Required]
  [MaxLength(64)]
  public string Name { get; set; }
  ```

- Give variables and parameters descriptive names. Short names such as `i` or `x` are only for the counter of a `for`
  or `while` loop, or a lambda parameter that is such a counter (`Parallel.For(0, count, i => ...)`). A `foreach`
  variable and any other lambda parameter get a descriptive name: `quest.SubQuests.ForEach(subQuest => ...)`. A
  parameter of an override keeps the base member's name (`Equals(object? obj)`).
- Always brace the body of an `if`. Omit the braces only for a one-line `return`, `continue`, `break` or `throw`:
  - A bare `return;`, `continue;`, `break;` or `throw;` goes on the same line as the `if`.
  - A `return` with a value or a `throw` with an exception goes on its own line below the `if`.

  Each branch of an `if`/`else if`/`else` chain follows these rules on its own (`else return;` after a braced branch
  is fine). A body that spans more than one line gets braces, also a `return` or `throw` the formatter wraps:

  ```csharp
  if (item is null) continue;

  if (count is 0)
      return Array.Empty<Quest>();

  if (count > limit)
      throw new InvalidOperationException("Limit exceeded.");

  if (cached is not null)
  {
      return cached.Values
          .Where(value => value.IsActive)
          .ToList();
  }
  ```
- Always brace the body of a `for`, `foreach`, `while` or `do` loop, also when it is one line:

  ```csharp
  for (var i = 0; i < count; i++)
  {
      totals[i] += other[i];
  }
  ```

- The 140-column limit binds XML documentation lines (see the root `CLAUDE.md`). A code line longer than 140 columns
  that the user wrote is intentional: do not wrap it or report it.

## Dependency injection

- A class gets its services through its constructor. Never pass a service as a method argument, and never keep one
  only to hand it on.
- When an owner would take a service only to pass it on to an object it creates with `new`, move the construction into
  a `<Type>Factory` singleton whose `Create(...)` takes the run-time values and calls `new`, as `IHttpContextFactory`
  and `IDbContextFactory` do.
- Never build or find a service at run time: no `IServiceProvider`, `ActivatorUtilities`, `ObjectFactory` or keyed
  lookup. Only these exceptions are allowed:
  - a framework callback that receives a provider (`AddDbContext<TContext>((provider, builder) => ...)`);
  - a framework singleton, such as middleware, an `IExceptionHandler` or a filter, that resolves scoped services from
    the request (`HttpContext.RequestServices`) or from one scope it creates;
  - activating a type that the consumer supplies, with `ActivatorUtilities`.

  Any other exception is named in the `CLAUDE.md` of its package.
- A singleton never takes a scoped service.
- `static` is only for pure helpers without dependencies. A static helper takes values, never a service. A class that
  needs a service or a `TimeProvider` is a DI service.
- Register by type (`AddSingleton<TService, TImplementation>()`). A class that loads a file or reads options does it
  in its constructor. Only three other forms are allowed:
  - `provider => provider.GetRequiredService<T>()`, to make a second service type resolve to the same instance;
  - an instance registration for an object without dependencies that needs no disposal (`TimeProvider.System`);
  - a framework options callback (`AddDbContext<TContext>((provider, builder) => ...)`).
- Never register a property of another service (`provider => provider.GetRequiredService<Owner>().Part`), and never
  register one implementation type twice.

## Options

- Name an options class `<Name>Options`, never `<Name>Settings`.
- Validate options with data-annotation attributes and bind them with `AddConfiguration<T>`, so invalid configuration
  stops the consumer's application at startup.

## Comments

- Write a `//` comment only when the code does something intentional or something a reader must know:

  ```csharp
  catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
  {
      // Shutdown owns cancellation; it is not a failure.
  }
  ```

- Keep tool comments such as `// ReSharper disable once ConvertIfStatementToSwitchStatement`. Change or
  remove one only when it no longer applies.

## Project files

- In a `.csproj`, put the `<PropertyGroup>` first, then one `<ItemGroup>` per kind of item, in this order: other items
  (such as `EmbeddedResource`), `FrameworkReference`, `PackageReference`, `ProjectReference`.

## Tests

- Give every new or changed behaviour a test, whenever that is possible. A fixed bug gets a test that failed before the
  fix.
- Each package has its own test project, `tests/<package>/<package>.Tests.csproj`, with its test files next to it.
  Each test makes clear what it tests and how, and its failure states clearly what went wrong.
- Tests may use the internals of their package: `InternalsVisibleTo` is set for `<package>.Tests`.
- A test fixture may nest a type when the nesting itself is what the test checks (for example a type nested in a
  generic type).
- Use xunit.v3 on Microsoft.Testing.Platform; run a package's tests with `dotnet test --project tests/<package>`.
- Follow the standard .NET conventions:
  - Generally one test class (and file) per production class, not one file per test.
  - One test method per scenario or behavior.
  - `[Theory]` with `[InlineData]` for the same behavior with different inputs.
  - Several assertions in one test are fine when they verify the same behavior or outcome.
  - Independent tests: no reliance on execution order or shared mutable state.
  - Names follow `MethodName_WhenCondition_ExpectedResult`.
