namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Defines trigger conditions for multi-field presence validation.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal enum MultiFieldPresenceTriggerMode
{
    /// <summary>
    /// Triggers when at least one related field satisfies the presence check.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    WithAny,

    /// <summary>
    /// Triggers when all related fields satisfy the presence check.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    WithAll,

    /// <summary>
    /// Triggers when at least one related field fails the presence check.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    WithoutAny,

    /// <summary>
    /// Triggers when all related fields fail the presence check.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    WithoutAll,

    /// <summary>
    /// Applies prohibition checks to related fields when the target value is non-empty.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Prohibits
}
