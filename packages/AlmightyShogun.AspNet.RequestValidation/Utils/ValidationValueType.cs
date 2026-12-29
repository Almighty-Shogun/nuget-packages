namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Identifies the value type used in size comparisons.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal enum ValidationValueType
{
    /// <summary>
    /// The string length in UTF-16 code units.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    String,

    /// <summary>
    /// The numeric value itself.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Numeric,

    /// <summary>
    /// The number of elements in a collection.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Array,

    /// <summary>
    /// The file size in kilobytes (1024 bytes each).
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    File
}
