namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Defines numeric validation modes.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal enum NumberMode
{
    /// <summary>
    /// Accepts numeric values and numeric strings.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Numeric,

    /// <summary>
    /// Accepts integral values and strings representing integers.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Integer,

    /// <summary>
    /// Requires exactly the configured number of decimal places.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    DecimalPlaces,

    /// <summary>
    /// Requires the value to be a multiple of the configured number.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    MultipleOf
}
