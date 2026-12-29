namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Defines presence and emptiness validation modes.
/// </summary>
///
/// <remarks>
/// Evaluates bound property values rather than their presence in the original request payload.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal enum PresenceMode
{
    /// <summary>
    /// Requires a non-empty value.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Required,

    /// <summary>
    /// Requires a non-empty value when the value is non-null.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Filled,

    /// <summary>
    /// Requires a non-null value, allowing empty values.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Present,

    /// <summary>
    /// Requires a null value.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Missing,

    /// <summary>
    /// Requires a null or empty value.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Prohibited
}
