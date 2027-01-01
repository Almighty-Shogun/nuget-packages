using System.Reflection;
using AlmightyShogun.Utils;
using System.Runtime.CompilerServices;

namespace AlmightyShogun.ConsoleCommands;

/// <summary>
/// Discovers console commands and exposes their metadata.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>1.0.0</since>
public static class ConsoleCommandDiscovery
{
    /// <summary>
    /// Retrieves console command metadata from the calling assembly.
    /// </summary>
    ///
    /// <returns>The discovered console commands.</returns>
    ///
    /// <exception cref="ArgumentException">
    /// Thrown when a command or sub-command attribute declares a blank name or alias, one with whitespace, or the same alias twice.
    /// </exception>
    /// <exception cref="ArgumentNullException">
    /// Thrown when a command or sub-command attribute declares a <c>null</c> name, alias or example.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// Thrown when a discovered command or its example is invalid.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static IReadOnlyList<ConsoleCommand> GetAllCommands() => GetAllCommands([Assembly.GetCallingAssembly()]);

    /// <summary>
    /// Retrieves console command metadata from the specified assemblies.
    /// </summary>
    ///
    /// <param name="assemblies">The assemblies to scan.</param>
    ///
    /// <returns>The discovered console commands.</returns>
    ///
    /// <exception cref="ArgumentException">
    /// Thrown when a command or sub-command attribute declares a blank name or alias, one with whitespace, or the same alias twice.
    /// </exception>
    /// <exception cref="ArgumentNullException">
    /// Thrown when a command or sub-command attribute declares a <c>null</c> name, alias or example.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// Thrown when a discovered command or its example is invalid.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>1.0.0</since>
    public static IReadOnlyList<ConsoleCommand> GetAllCommands(Assembly[] assemblies)
        => [.. GetConsoleCommandTypes(assemblies).Select(CommandMetadata.Describe).Select(Describe)];

    /// <summary>
    /// Formats the usage text of a handler's console arguments.
    /// </summary>
    ///
    /// <param name="handlerMethod">The <c>ExecuteAsync</c> or sub-command method, or <c>null</c> when there is none.</param>
    ///
    /// <returns>The argument placeholders, or an empty string when there are none.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static string FormatUsage(MethodInfo? handlerMethod)
    {
        if (handlerMethod is null)
            return string.Empty;

        ParameterInfo[] parameters = CommandMetadata.GetArgumentParameters(handlerMethod.GetParameters());

        bool hasVariadicTail = CommandArgumentBinder.HasVariadicTail(parameters);

        return string.Join(
            " ",
            parameters.Select((parameter, index) => hasVariadicTail && index == parameters.Length - 1
                ? $"<{parameter.Name}:{parameter.ParameterType.GetElementType()!.Name}...>"
                : $"<{parameter.Name}:{parameter.ParameterType.Name}>")
        );
    }

    /// <summary>
    /// Finds console command implementation types in the specified assemblies.
    /// </summary>
    ///
    /// <param name="assemblies">The assemblies to scan.</param>
    ///
    /// <returns>The discovered command types.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>3.0.0</since>
    internal static IEnumerable<Type> GetConsoleCommandTypes(Assembly[] assemblies)
        => TypeDiscovery.FindAssignableTypes<IConsoleCommand>(assemblies);

    /// <summary>
    /// Builds public metadata for a console command type.
    /// </summary>
    ///
    /// <param name="descriptor">The validated command descriptor.</param>
    ///
    /// <returns>
    /// The console command metadata.
    /// </returns>
    ///
    /// <remarks>
    /// A trailing <see cref="CancellationToken"/> is dropped, because the command loop supplies it. A token in any other
    /// position never reaches this method: command validation rejects it.
    ///
    /// The array tail is recognized after the token has been dropped, so a handler ending in an array followed by a
    /// <see cref="CancellationToken"/> is rendered as the variadic one it binds as.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    internal static ConsoleCommand Describe(ConsoleCommandDescriptor descriptor)
    {
        ConsoleSubCommand[] subCommands =
        [
            .. descriptor.SubCommands.Select(subCommand => new ConsoleSubCommand(
                descriptor.Name,
                subCommand.Name,
                subCommand.Description,
                subCommand.Aliases,
                FormatUsage(subCommand.HandlerMethod),
                subCommand.Example
            ))
        ];

        return new ConsoleCommand(
            descriptor.Name,
            descriptor.Description,
            descriptor.Aliases,
            FormatUsage(descriptor.HandlerMethod),
            descriptor.Example,
            subCommands
        );
    }
}
