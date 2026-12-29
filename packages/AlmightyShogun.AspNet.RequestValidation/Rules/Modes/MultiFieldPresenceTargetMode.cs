namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Defines presence requirements for multi-field validation.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal enum MultiFieldPresenceTargetMode
{
    /// <summary>
    /// Requires a non-empty target value when the condition applies.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Required,

    /// <summary>
    /// Requires a non-null target value when the condition applies.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Present,

    /// <summary>
    /// Requires a null target value when the condition applies.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Missing,

    /// <summary>
    /// Requires related fields to be empty when the target value is non-empty.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Prohibits
}
