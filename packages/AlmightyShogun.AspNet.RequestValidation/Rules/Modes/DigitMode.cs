namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Defines digit count validation modes.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal enum DigitMode
{
    /// <summary>
    /// Requires the exact configured digit count.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Exact,

    /// <summary>
    /// Requires the digit count to be within the configured inclusive bounds.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Between,

    /// <summary>
    /// Requires at least the configured digit count.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Min,

    /// <summary>
    /// Requires no more than the configured digit count.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Max
}
