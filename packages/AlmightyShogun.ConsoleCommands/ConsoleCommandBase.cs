namespace AlmightyShogun.ConsoleCommands;

/// <summary>
/// Base class for console commands.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>1.0.0</since>
public abstract class ConsoleCommandBase : IConsoleCommand
{
    /// <inheritdoc />
    string IConsoleCommand.Name => Name;

    /// <inheritdoc />
    string? IConsoleCommand.Description => Description;

    /// <inheritdoc />
    IReadOnlyList<string> IConsoleCommand.Aliases => Aliases;

    /// <summary>
    /// Gets the primary command name.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>1.0.0</since>
    protected string Name { get; }

    /// <summary>
    /// Gets the command description, if any.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>1.0.0</since>
    protected string? Description { get; }

    /// <summary>
    /// Gets the command aliases.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>1.0.0</since>
    protected IReadOnlyList<string> Aliases { get; }

    /// <summary>
    /// Initializes and validates a console command.
    /// </summary>
    ///
    /// <exception cref="ArgumentException">
    /// Thrown when a command or sub-command attribute declares a blank name or alias, one with whitespace, or the same alias twice.
    /// </exception>
    /// <exception cref="ArgumentNullException">
    /// Thrown when a command or sub-command attribute declares a <c>null</c> name or alias.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the derived command does not satisfy the required command shape.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>1.0.0</since>
    protected ConsoleCommandBase()
    {
        if (!CommandMetadata.TryDescribe(GetType(), out ConsoleCommandDescriptor? descriptor, out string? error))
            throw new InvalidOperationException(error);

        Name = descriptor.Name;
        Description = descriptor.Description;
        Aliases = descriptor.Aliases;
    }
}
