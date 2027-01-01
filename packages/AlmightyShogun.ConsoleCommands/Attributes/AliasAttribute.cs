namespace AlmightyShogun.ConsoleCommands;

/// <summary>
/// Declares alternative names for a console command or sub-command.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>1.0.0</since>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = false)]
public sealed class AliasAttribute : Attribute
{
    /// <summary>
    /// Gets the declared aliases.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>1.0.0</since>
    public IReadOnlyList<string> Aliases { get; }

    /// <summary>
    /// Creates an alias declaration for a console command or sub-command.
    /// </summary>
    ///
    /// <param name="aliases">The aliases to declare.</param>
    ///
    /// <exception cref="ArgumentException">
    /// Thrown when an alias is blank, contains whitespace, or is declared more than once.
    /// </exception>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="aliases"/> or one of its aliases is <c>null</c>.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>1.0.0</since>
    public AliasAttribute(params string[] aliases)
    {
        ArgumentNullException.ThrowIfNull(aliases);

        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);

        foreach (string alias in aliases)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(alias);

            if (alias.Any(char.IsWhiteSpace))
                throw new ArgumentException("Alias must not contain whitespace.", nameof(aliases));

            if (!seen.Add(alias))
                throw new ArgumentException($"Alias '{alias}' is declared more than once.", nameof(aliases));
        }

        Aliases = aliases;
    }
}
