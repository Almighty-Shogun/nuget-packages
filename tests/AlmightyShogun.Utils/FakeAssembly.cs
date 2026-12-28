using System.Reflection;

namespace AlmightyShogun.Utils.Tests;

// An assembly whose types the test chooses, and which counts how often they are read.
public sealed class FakeAssembly(Func<Type[]> getTypes) : Assembly
{
    public int GetTypesCalls { get; private set; }

    public FakeAssembly(params Type[] types) : this(() => types) { }

    public override Type[] GetTypes()
    {
        GetTypesCalls++;

        return getTypes();
    }
}
