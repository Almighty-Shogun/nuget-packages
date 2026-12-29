namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Defines matching modes for positive and negated validation rules.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal enum StringMatchMode
{
    /// <summary>
    /// Checks whether text or a collection contains a configured value.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Contain,

    /// <summary>
    /// Checks whether text ends with a configured value.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    EndWith,

    /// <summary>
    /// Checks whether text starts with a configured value.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    StartWith
}
