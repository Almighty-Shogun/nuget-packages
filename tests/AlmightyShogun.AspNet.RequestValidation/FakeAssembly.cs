using System.Reflection;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

// An assembly that holds only the types a test names, so each test scans exactly the validators it declares.
public sealed class FakeAssembly(params Type[] types) : Assembly
{
    public override Type[] GetTypes() => types;
}
