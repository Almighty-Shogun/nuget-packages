namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Defines type validation modes for bound property values.
/// </summary>
///
/// <remarks>
/// Empty-value handling depends on the selected mode.
/// None of these modes requires a value to be present.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal enum TypeMode
{
    /// <summary>
    /// Accepts strings and null values.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    String,

    /// <summary>
    /// Accepts boolean values and strings parseable as booleans.
    /// </summary>
    ///
    /// <remarks>
    /// Also accepts null values, empty strings, and empty collections.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Boolean,

    /// <summary>
    /// Requires non-empty values to be enumerable and not strings.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Array,

    /// <summary>
    /// Requires non-empty values to be arrays or list-like collections.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    List,

    /// <summary>
    /// Requires non-empty values to be uploaded files or collections of uploaded files.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    File
}
