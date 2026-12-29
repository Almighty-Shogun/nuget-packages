namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Defines key presence validation modes.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal enum ArrayKeyMode
{
    /// <summary>
    /// Requires at least one configured key to exist.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    AnyRequiredKey,

    /// <summary>
    /// Requires every configured key to exist.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    AllRequiredKeys
}
