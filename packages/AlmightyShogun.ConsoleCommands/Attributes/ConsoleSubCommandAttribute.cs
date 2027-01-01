namespace AlmightyShogun.ConsoleCommands;

/// <summary>
/// Marks a method of a console command as a sub-command and defines its metadata.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class ConsoleSubCommandAttribute : Attribute
{
    /// <summary>
    /// Gets the primary sub-command name.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public string Name { get; }

    /// <summary>
    /// Gets the sub-command description, if any.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public string? Description { get; }

    /// <summary>
    /// Gets whether arguments beyond the declared method parameters are ignored.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public bool IgnoreExtraArgs { get; }

    /// <summary>
    /// Creates a console sub-command declaration.
    /// </summary>
    ///
    /// <param name="name">The primary sub-command name.</param>
    /// <param name="description">The sub-command description, if any.</param>
    /// <param name="ignoreExtraArgs">Whether arguments beyond the declared method parameters are ignored.</param>
    ///
    /// <exception cref="ArgumentException">
    /// Thrown when <paramref name="name"/> is blank or contains whitespace.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public ConsoleSubCommandAttribute(string name, string? description = null, bool ignoreExtraArgs = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        if (name.Any(char.IsWhiteSpace))
            throw new ArgumentException("Sub-command name must not contain whitespace.", nameof(name));

        Name = name;
        Description = description;
        IgnoreExtraArgs = ignoreExtraArgs;
    }
}
