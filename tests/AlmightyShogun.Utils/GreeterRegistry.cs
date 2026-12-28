using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.Utils.Tests;

public sealed class GreeterRegistry : IServiceRegistry
{
    public void ConfigureService(IServiceCollection serviceCollection)
        => serviceCollection.AddSingleton<IGreeter, EnglishGreeter>();
}
