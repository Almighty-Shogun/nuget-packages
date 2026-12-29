namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Defines when a conditional validation rule applies.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal enum ConditionMode
{
    /// <summary>
    /// Runs the rule when the condition matches.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    If,

    /// <summary>
    /// Runs the rule when the condition does not match.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Unless
}
