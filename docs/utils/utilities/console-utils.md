# ConsoleUtils

Console primitives for a command-line application: naming the window, prompting for input, erasing a line, and taking over what `Ctrl+C` means. All members are static and none is registered in the container. Only the cursor rewrite checks for redirected output and skips itself; everything else runs either way, so a redirected stream still receives the prompt text.

## Title

Sets the console window title through `Console.Title`, catching nothing. A Unix terminal without title support ignores the value, Windows throws `IOException` when setting it fails, and Android, iOS, tvOS, and browser throw `PlatformNotSupportedException`.

```csharp
using AlmightyShogun.Utils;

ConsoleUtils.Title("Importer");
```

### Type signature

```csharp
public static void Title(string title);
```

## RemoveLastLine

Erases the line above the cursor and parks the cursor at its start, so a prompt or a progress line can be replaced instead of scrolling away.

Does nothing when output is redirected or the cursor is already at the top. A host that refuses cursor movement even when output is not reported as redirected fails silently too, because erasing a line is cosmetic and never worth taking down a process for.

```csharp
using AlmightyShogun.Utils;

Console.WriteLine("Connecting...");
ConsoleUtils.RemoveLastLine();
Console.WriteLine("Connected.");
```

### Type signature

```csharp
public static void RemoveLastLine();
```

## AskQuestionAsync

Prompts on the console and waits for an answer, repeating the prompt until one is available. The typed input is colored, and the prompt line is erased once answered, so a sequence of questions does not fill the screen with what was already asked.

Passing no `defaultValue` makes the question mandatory: an empty line re-asks rather than returning, and only a typed answer or a closed input stream ends the loop. The result is null only for a mandatory question whose input stream ended.

`Console.In` reads synchronously whatever is asked of it, so awaiting this yields no thread back while a reader is typing. The asynchronous shape is for composing with asynchronous callers, not for scaling. The cancellation token is checked only when a read starts, so it never interrupts a line part way through typing: a submitted answer is still returned, and the token throws `OperationCanceledException` at the next read.

```csharp
using AlmightyShogun.Utils;

string? environment = await ConsoleUtils.AskQuestionAsync("What is the environment?", "staging");
string? name = await ConsoleUtils.AskQuestionAsync("Service name", cancellationToken: cancellationToken);
```

::: tip
A redirected or closed input stream ends the prompt rather than looping on it. With a `defaultValue` the default is returned, and without one the result is null, so give a default to anything that might run outside an interactive terminal and treat null as "nobody was there to answer".
:::

### Type signature

```csharp
public static Task<string?> AskQuestionAsync(string question, string? defaultValue = null, CancellationToken cancellationToken = default);
```

## PreventCancellation

Stops `Ctrl+C` from terminating the process, so a console application can handle shutdown itself.

Safe to call from any thread and any number of times; only the first call attaches a handler, so calling this from several entry points does not stack them. There is no matching method to restore the default behavior, so once cancellation is prevented it stays prevented until the process exits.

```csharp
using AlmightyShogun.Utils;

ConsoleUtils.PreventCancellation();
```

### Type signature

```csharp
public static void PreventCancellation();
```
