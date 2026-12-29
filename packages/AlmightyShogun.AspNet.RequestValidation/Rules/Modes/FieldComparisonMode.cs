namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Defines comparison modes between request fields.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal enum FieldComparisonMode
{
    /// <summary>
    /// Requires the target value to match another field value.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Same,

    /// <summary>
    /// Requires the target value to differ from another field value.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Different,

    /// <summary>
    /// Requires the target value to match its confirmation field.
    /// </summary>
    ///
    /// <remarks>
    /// Uses a confirmation-specific error message without the compared field name.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Confirmed
}
