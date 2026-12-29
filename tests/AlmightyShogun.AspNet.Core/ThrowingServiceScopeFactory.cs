using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.AspNet.Core.Tests;

public sealed class ThrowingServiceScopeFactory : IServiceScopeFactory
{
    public IServiceScope CreateScope() => throw new InvalidOperationException("The scope cannot be created.");
}
