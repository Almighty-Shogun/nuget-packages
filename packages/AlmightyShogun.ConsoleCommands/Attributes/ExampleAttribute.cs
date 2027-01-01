using System.Globalization;

namespace AlmightyShogun.ConsoleCommands;

/// <summary>
/// Declares example arguments for a console command or sub-command.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>1.0.0</since>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = false)]
public sealed class ExampleAttribute : Attribute
{
    /// <summary>
    /// Gets the formatted example arguments as a single space-separated string.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>1.0.0</since>
    public string Example { get; }

    /// <summary>
    /// Gets the individually formatted example arguments.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    internal string[] Arguments { get; }

    /// <summary>
    /// Creates an example from the supplied argument values.
    /// </summary>
    ///
    /// <param name="args">
    /// The example argument values.
    /// </param>
    ///
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="args"/> is <c>null</c>.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>1.0.0</since>
    public ExampleAttribute(params object[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        Arguments =
        [
            .. args.Select(static argument => argument switch
            {
                null => string.Empty,
                IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
                _ => argument.ToString() ?? string.Empty
            })
        ];

        Example = string.Join(" ", Arguments);
    }
}
