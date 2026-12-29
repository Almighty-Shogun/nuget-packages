namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Defines password composition requirements.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal enum PasswordRequirement
{
    /// <summary>
    /// Requires at least one letter.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Letters,

    /// <summary>
    /// Requires both uppercase and lowercase letters.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Mixed,

    /// <summary>
    /// Requires at least one number.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Numbers,

    /// <summary>
    /// Requires at least one symbol.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Symbols,

    /// <summary>
    /// Requires uppercase and lowercase letters, at least one number, and at least one symbol.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Secure
}
