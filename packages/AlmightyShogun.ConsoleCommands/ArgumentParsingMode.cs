namespace AlmightyShogun.ConsoleCommands;

/// <summary>
/// Specifies how console command arguments are parsed.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
public enum ArgumentParsingMode
{
    /// <summary>
    /// Splits arguments on any whitespace.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    Spaces,

    /// <summary>
    /// Splits arguments on any whitespace outside double quotes.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    Quotes
}
