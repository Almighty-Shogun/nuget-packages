namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Defines comparison modes for measurable values.
/// </summary>
///
/// <remarks>
/// Compares numeric values, string lengths, collection counts, or file sizes.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal enum ComparableSizeMode
{
    /// <summary>
    /// Requires a measurement at or above the configured minimum.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Min,

    /// <summary>
    /// Requires a measurement at or below the configured maximum.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Max,

    /// <summary>
    /// Requires a measurement within the configured inclusive bounds.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Between,

    /// <summary>
    /// Requires a measurement equal to the configured size.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Size,

    /// <summary>
    /// Requires a measurement greater than the configured value.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    GreaterThan,

    /// <summary>
    /// Requires a measurement greater than or equal to the configured value.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    GreaterThanOrEqual,

    /// <summary>
    /// Requires a measurement less than the configured value.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    LessThan,

    /// <summary>
    /// Requires a measurement less than or equal to the configured value.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    LessThanOrEqual
}
