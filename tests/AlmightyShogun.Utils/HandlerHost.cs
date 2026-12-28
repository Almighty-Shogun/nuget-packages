namespace AlmightyShogun.Utils.Tests;

// Holds the one nested test type: a non-generic class nested in a generic one still has the host's type parameter open.
public static class HandlerHost<T>
{
    public sealed class NestedHandler : IHandler
    {
        public string Handle() => typeof(T).Name;
    }
}
