namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Defines target field requirements for value-conditional validation.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal enum ConditionalTargetMode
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
    /// Requires an empty target value when the condition applies.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Prohibited,

    /// <summary>
    /// Requires an accepted target value when the condition applies.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Accepted,

    /// <summary>
    /// Requires a declined target value when the condition applies.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Declined
}
