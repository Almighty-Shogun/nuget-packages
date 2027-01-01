using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.ConsoleCommands.Tests;

internal sealed class CommandHost : IDisposable
{
    public ServiceProvider Services { get; }

    public CommandProbe Probe { get; } = new();

    public RecordingLogger<ConsoleCommandHandler> Logger { get; } = new();

    public IConsoleCommandHandler Handler => Services.GetRequiredService<IConsoleCommandHandler>();

    public ConsoleCommandDispatcher Dispatcher => Services.GetRequiredService<ConsoleCommandDispatcher>();

    public CommandHost(params Type[] commandTypes)
        : this([.. commandTypes.Select(CommandMetadata.Describe)]) { }

    public CommandHost(params ConsoleCommandDescriptor[] descriptors)
    {
        ServiceCollection services = new();

        services.AddSingleton(Probe);
        services.AddSingleton<ILogger<ConsoleCommandHandler>>(Logger);
        services.AddScoped<ScopedDependency>();

        foreach (ConsoleCommandDescriptor descriptor in descriptors)
        {
            services.AddTransient(descriptor.ImplementationType);
            services.AddSingleton(descriptor);
        }

        services.AddConsoleCommands();

        Services = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    public void Dispose() => Services.Dispose();
}
