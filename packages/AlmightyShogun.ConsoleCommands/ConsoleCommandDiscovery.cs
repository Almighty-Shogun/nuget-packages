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
    /// Thrown when a command attribute declares a blank name or alias, one that contains whitespace, or the same alias twice.
    /// </exception>
    /// <exception cref="ArgumentNullException">
    /// Thrown when a command attribute declares a <c>null</c> name, alias or example.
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
    /// Thrown when a command attribute declares a blank name or alias, one that contains whitespace, or the same alias twice.
    /// </exception>
    /// <exception cref="ArgumentNullException">
    /// Thrown when a command attribute declares a <c>null</c> name, alias or example.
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
    /// Formats example arguments according to the configured parsing mode.
    /// </summary>
    ///
    /// <param name="commandType">The command type declaring the example.</param>
    /// <param name="arguments">The individual example arguments.</param>
    /// <param name="parsingMode">The parsing mode used by the command.</param>
    ///
    /// <returns>The formatted example.</returns>
    ///
    /// <exception cref="InvalidOperationException">
    /// Thrown when the parsing mode is unknown or the example cannot be represented by it.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static string FormatExample(Type commandType, string[] arguments, ArgumentParsingMode parsingMode) => parsingMode switch
    {
        ArgumentParsingMode.Spaces => FormatSpaceExample(commandType, arguments),
        ArgumentParsingMode.Quotes => FormatQuotedExample(commandType, arguments),
        _ => throw new InvalidOperationException($"{commandType.Name} declares the unknown argument parsing mode '{parsingMode}'.")
    };

    /// <summary>
    /// Formats an example for space-delimited argument parsing.
    /// </summary>
    ///
    /// <param name="commandType">The command type declaring the example.</param>
    /// <param name="arguments">The individual example arguments.</param>
    ///
    /// <returns>The formatted example.</returns>
    ///
    /// <exception cref="InvalidOperationException">
    /// Thrown when an argument is empty or contains whitespace.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static string FormatSpaceExample(Type commandType, string[] arguments)
        => arguments.Any(static argument => argument.Length is 0 || argument.Any(char.IsWhiteSpace))
            ? throw new InvalidOperationException($"{commandType.Name} declares an empty example argument or one containing "
                                                  + $"whitespace, which {nameof(ArgumentParsingMode.Spaces)} parsing cannot represent.")
            : string.Join(" ", arguments);

    /// <summary>
    /// Formats an example for quote-aware argument parsing.
    /// </summary>
    ///
    /// <param name="commandType">The command type declaring the example.</param>
    /// <param name="arguments">The individual example arguments.</param>
    ///
    /// <returns>The formatted example.</returns>
    ///
    /// <exception cref="InvalidOperationException">
    /// Thrown when an argument contains a quote that cannot be represented by the parser.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static string FormatQuotedExample(Type commandType, string[] arguments)
    {
        if (arguments.Any(static argument => argument.Contains('"')))
        {
            throw new InvalidOperationException($"{commandType.Name} declares an example argument containing a quote, which "
                                                + $"{nameof(ArgumentParsingMode.Quotes)} parsing cannot represent.");
        }

        return string.Join(" ", arguments.Select(static argument => argument.Length is 0 || argument.Any(char.IsWhiteSpace)
            ? $"\"{argument}\""
            : argument)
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
    /// <exception cref="InvalidOperationException">Thrown when the example cannot be represented by the parsing mode.</exception>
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
        ParameterInfo[] parameters = CommandMetadata.GetArgumentParameters(descriptor.HandlerMethod.GetParameters());

        bool hasVariadicTail = CommandArgumentBinder.HasVariadicTail(parameters);

        string usage = string.Join(
            " ",
            parameters.Select((parameter, index) => hasVariadicTail && index == parameters.Length - 1
                ? $"<{parameter.Name}:{parameter.ParameterType.GetElementType()!.Name}...>"
                : $"<{parameter.Name}:{parameter.ParameterType.Name}>")
        );

        Type commandType = descriptor.ImplementationType;
        var exampleAttribute = commandType.GetCustomAttribute<ExampleAttribute>();

        string? example = exampleAttribute is null ? null : FormatExample(commandType, exampleAttribute.Arguments, descriptor.ArgumentParsing);

        return new ConsoleCommand(descriptor.Name, descriptor.Description, descriptor.Aliases, usage, example);
    }
}
