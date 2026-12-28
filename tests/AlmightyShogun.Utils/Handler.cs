namespace AlmightyShogun.Utils.Tests;

// A concrete class that is still an open generic type, so it cannot be instantiated.
public class Handler<T> : IHandler
{
    public string Handle() => typeof(T).Name;
}
