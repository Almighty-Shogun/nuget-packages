using System.Reflection;

namespace AlmightyShogun.ConsoleCommands;

/// <summary>
/// Describes a registered console command.
/// </summary>
///
/// <param name="Name">The primary command name.</param>
/// <param name="Description">The command description, if any.</param>
/// <param name="Aliases">The command aliases.</param>
/// <param name="ImplementationType">
/// The command implementation type.
/// </param>
/// <param name="HandlerMethod">The validated <c>ExecuteAsync</c> method, or <c>null</c> when the command has only sub-commands.</param>
/// <param name="ArgumentParsing">The way the command's arguments are parsed.</param>
/// <param name="IgnoreExtraArgs">Indicates whether arguments beyond the handler parameters are ignored.</param>
/// <param name="Example">The formatted example arguments, or <c>null</c> when none are declared.</param>
/// <param name="SubCommands">The validated sub-commands sorted by name.</param>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed record ConsoleCommandDescriptor(
    string Name,
    string? Description,
    IReadOnlyList<string> Aliases,
    Type ImplementationType,
    MethodInfo? HandlerMethod,
    ArgumentParsingMode ArgumentParsing,
    bool IgnoreExtraArgs,
    string? Example,
    IReadOnlyList<ConsoleSubCommandDescriptor> SubCommands
);
