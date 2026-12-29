namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Defines string character and casing validation modes.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal enum StringCharacterMode
{
    /// <summary>
    /// Requires alphabetic characters only.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Alpha,

    /// <summary>
    /// Requires alphabetic or numeric characters only.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    AlphaNumeric,

    /// <summary>
    /// Allows alphabetic characters, numeric characters, hyphens, and underscores only.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    AlphaDash,

    /// <summary>
    /// Requires ASCII characters only.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Ascii,

    /// <summary>
    /// Requires at least one cased character and all cased characters to be lowercase.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Lowercase,

    /// <summary>
    /// Requires at least one cased character and all cased characters to be uppercase.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Uppercase
}
