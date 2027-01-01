namespace AlmightyShogun.ConsoleCommands.Tests;

public sealed class ScopedDependency : IDisposable
{
    public bool IsDisposed { get; private set; }

    public void Dispose() => IsDisposed = true;
}
