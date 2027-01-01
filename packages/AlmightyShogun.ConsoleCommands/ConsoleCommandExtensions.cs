using System.Reflection;
using AlmightyShogun.Utils;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AlmightyShogun.ConsoleCommands;

/// <summary>
/// Provides dependency injection registration for console commands.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>2.1.0</since>
public static class ConsoleCommandExtensions
{
    /// <param name="serviceCollection">The service collection to register console commands with.</param>
    extension(IServiceCollection serviceCollection)
    {
        /// <summary>
        /// Registers the console command handler.
        /// </summary>
        ///
        /// <returns>The service collection.</returns>
        ///
        /// <author>Almighty-Shogun</author>
        /// <since>1.0.0</since>
        public IServiceCollection AddConsoleCommands()
        {
            serviceCollection.TryAddSingleton<ConsoleCommandDispatcher>();
            serviceCollection.TryAddSingleton<IConsoleCommandHandler, ConsoleCommandHandler>();

            return serviceCollection;
        }

        /// <summary>
        /// Registers console commands from the calling assembly.
        /// </summary>
        ///
        /// <returns>The service collection.</returns>
        ///
        /// <exception cref="ArgumentException">
        /// Thrown when a command attribute declares a blank name or alias, one that contains whitespace, or the same alias twice.
        /// </exception>
        /// <exception cref="ArgumentNullException">
        /// Thrown when a command attribute declares a <c>null</c> name, alias or example.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// Thrown when a discovered command or its example is invalid or when a command name or alias is claimed by multiple
        /// commands.
        /// </exception>
        ///
        /// <author>Almighty-Shogun</author>
        /// <since>4.0.0</since>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public IServiceCollection RegisterConsoleCommands() => serviceCollection.RegisterConsoleCommands([Assembly.GetCallingAssembly()]);

        /// <summary>
        /// Discovers and registers console commands from the specified assemblies.
        /// </summary>
        ///
        /// <param name="assemblies">The assemblies to scan for console commands.</param>
        ///
        /// <returns>The service collection.</returns>
        ///
        /// <exception cref="ArgumentException">
        /// Thrown when a command attribute declares a blank name or alias, one that contains whitespace, or the same alias twice.
        /// </exception>
        /// <exception cref="ArgumentNullException">
        /// Thrown when a command attribute declares a <c>null</c> name, alias or example.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// Thrown when a discovered command or its example is invalid or when a command name or alias is claimed by multiple
        /// commands.
        /// </exception>
        ///
        /// <author>Almighty-Shogun</author>
        /// <since>1.1.0</since>
        public IServiceCollection RegisterConsoleCommands(Assembly[] assemblies)
        {
            IEnumerable<Type> commandTypes = ConsoleCommandDiscovery.GetConsoleCommandTypes(assemblies)
                .Where(type => !type.IsDefined(typeof(SkipAutoRegistrationAttribute), false));

            ConsoleCommandDescriptor[] existingDescriptors =
            [
                .. serviceCollection
                    .Where(descriptor => descriptor.ServiceType == typeof(ConsoleCommandDescriptor))
                    .Select(descriptor => descriptor.ImplementationInstance)
                    .OfType<ConsoleCommandDescriptor>()
            ];

            HashSet<Type> registeredTypes =
            [
                .. existingDescriptors
                    .Select(descriptor => descriptor.ImplementationType)
            ];

            Dictionary<string, Type> claimedNames = new(StringComparer.OrdinalIgnoreCase);

            foreach (ConsoleCommandDescriptor descriptor in existingDescriptors)
            {
                Claim(descriptor.Name, descriptor.ImplementationType, claimedNames);

                foreach (string alias in descriptor.Aliases)
                {
                    Claim(alias, descriptor.ImplementationType, claimedNames);
                }
            }

            List<ConsoleCommandDescriptor> commands = [];

            foreach (Type commandType in commandTypes)
            {
                if (registeredTypes.Contains(commandType)) continue;

                ConsoleCommandDescriptor descriptor = CommandMetadata.Describe(commandType);

                // Describing the public metadata validates the [Example], so an invalid example stops startup too.
                _ = ConsoleCommandDiscovery.Describe(descriptor);

                Claim(descriptor.Name, commandType, claimedNames);

                foreach (string alias in descriptor.Aliases)
                {
                    Claim(alias, commandType, claimedNames);
                }

                commands.Add(descriptor);
            }

            foreach (ConsoleCommandDescriptor command in commands)
            {
                serviceCollection.TryAdd(new ServiceDescriptor(
                    command.ImplementationType,
                    command.ImplementationType,
                    ServiceLifetime.Transient
                ));

                serviceCollection.AddSingleton(command);
            }

            return serviceCollection;
        }
    }

    /// <summary>
    /// Claims a command name or alias for a command type.
    /// </summary>
    ///
    /// <param name="name">The command name or alias.</param>
    /// <param name="implementationType">The command implementation type.</param>
    /// <param name="claimedNames">The names claimed so far, mapped to their command types.</param>
    ///
    /// <exception cref="InvalidOperationException">
    /// Thrown when another command type already claimed the name.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static void Claim(string name, Type implementationType, Dictionary<string, Type> claimedNames)
    {
        if (!claimedNames.TryAdd(name, implementationType) && claimedNames[name] != implementationType)
        {
            throw new InvalidOperationException(
                $"Command name or alias '{name}' is claimed by both {claimedNames[name].Name} and {implementationType.Name}."
            );
        }
    }
}
