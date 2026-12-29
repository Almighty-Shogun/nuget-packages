namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Defines target field requirements for state-conditional validation.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal enum ConditionalStateTargetMode
{
    /// <summary>
    /// Requires a non-empty target value when the condition applies.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Required,

    /// <summary>
    /// Requires an empty target value when the condition applies.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Prohibited
}
