namespace AlmightyShogun.ConsoleCommands;

/// <summary>
/// Describes a sub-command of a discovered console command.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
public sealed class ConsoleSubCommand
{
    /// <summary>
    /// Gets the primary sub-command name.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public string Name { get; }

    /// <summary>
    /// Gets the sub-command usage text, starting with the command name.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public string Usage { get; }

    /// <summary>
    /// Gets the example invocation, starting with the command name, if one is declared.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public string? Example { get; }

    /// <summary>
    /// Gets the sub-command description, if any.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public string? Description { get; }

    /// <summary>
    /// Gets the sub-command aliases.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public IReadOnlyList<string> Aliases { get; }

    /// <summary>
    /// Creates console sub-command metadata.
    /// </summary>
    ///
    /// <param name="commandName">The primary name of the command that owns the sub-command.</param>
    /// <param name="name">The primary sub-command name.</param>
    /// <param name="description">The sub-command description, if any.</param>
    /// <param name="aliases">The sub-command aliases.</param>
    /// <param name="usage">The usage text without the command and sub-command names.</param>
    /// <param name="example">The example arguments without the command and sub-command names, if any.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    internal ConsoleSubCommand(
        string commandName,
        string name,
        string? description,
        IReadOnlyList<string> aliases,
        string usage,
        string? example
    )
    {
        Name = name;
        Description = description;
        Aliases = aliases;
        Usage = string.IsNullOrWhiteSpace(usage) ? $"{commandName} {name}" : $"{commandName} {name} {usage}";
        Example = string.IsNullOrWhiteSpace(example) ? null : $"{commandName} {name} {example}";
    }
}
