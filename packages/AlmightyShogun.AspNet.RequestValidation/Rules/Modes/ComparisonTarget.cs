namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Defines how a comparison target is interpreted.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
public enum ComparisonTarget
{
    /// <summary>
    /// Uses the target as a literal comparison value.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Value,

    /// <summary>
    /// Uses the target as the name of another request field.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Field
}
