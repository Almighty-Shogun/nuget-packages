using System.Reflection;

namespace AlmightyShogun.ConsoleCommands;

/// <summary>
/// Represents a validated sub-command of a registered console command.
/// </summary>
///
/// <param name="Name">The primary sub-command name.</param>
/// <param name="Description">The sub-command description, if any.</param>
/// <param name="Aliases">The sub-command aliases.</param>
/// <param name="HandlerMethod">The validated sub-command method.</param>
/// <param name="IgnoreExtraArgs">Indicates whether arguments beyond the method parameters are ignored.</param>
/// <param name="Example">The formatted example arguments, or <c>null</c> when none are declared.</param>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
internal sealed record ConsoleSubCommandDescriptor(
    string Name,
    string? Description,
    IReadOnlyList<string> Aliases,
    MethodInfo HandlerMethod,
    bool IgnoreExtraArgs,
    string? Example
);
