namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Defines the controlling field states for conditional validation.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal enum ConditionalStateMode
{
    /// <summary>
    /// Applies the condition when the controlling field is accepted.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Accepted,

    /// <summary>
    /// Applies the condition when the controlling field is declined.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Declined
}
