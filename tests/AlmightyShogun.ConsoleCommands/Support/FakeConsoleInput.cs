using System.Collections.Concurrent;

namespace AlmightyShogun.ConsoleCommands.Tests;

public sealed class FakeConsoleInput : TextReader
{
    public Task WaitingForInput => _waiting.Task;

    private readonly Exception? _fault;

    private readonly bool _endsAfterLines;

    private readonly TextReader _previous;

    private readonly ConcurrentQueue<string> _lines;

    // Not disposed: a reader thread may still be waking from it after the test ends.
    private readonly ManualResetEventSlim _released = new();

    private readonly TaskCompletionSource _waiting = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private FakeConsoleInput(string[] lines, bool endsAfterLines, Exception? fault)
    {
        _lines = new ConcurrentQueue<string>(lines);
        _endsAfterLines = endsAfterLines;
        _fault = fault;
        _previous = Console.In;
    }

    public static FakeConsoleInput EndingAfter(params string[] lines) => Install(new FakeConsoleInput(lines, true, null));

    public static FakeConsoleInput BlockingAfter(params string[] lines) => Install(new FakeConsoleInput(lines, false, null));

    public static FakeConsoleInput FaultingAfter(Exception fault, params string[] lines) => Install(new FakeConsoleInput(lines, true, fault));

    public override string? ReadLine()
    {
        if (_lines.TryDequeue(out string? line))
            return line;

        if (_fault is not null)
            throw _fault;

        if (_endsAfterLines)
            return null;

        _waiting.TrySetResult();
        _released.Wait();

        return null;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Console.SetIn(_previous);
            _released.Set();
        }

        base.Dispose(disposing);
    }

    private static FakeConsoleInput Install(FakeConsoleInput input)
    {
        Console.SetIn(input);

        return input;
    }
}
