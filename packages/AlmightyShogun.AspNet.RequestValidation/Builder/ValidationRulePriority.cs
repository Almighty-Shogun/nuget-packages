namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Defines validation rule execution priorities.
/// </summary>
///
/// <remarks>
/// Rules within the same priority execute in declaration order.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal enum ValidationRulePriority
{
    /// <summary>
    /// Executes before normal-priority rules.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Required,

    /// <summary>
    /// The default validation rule priority.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Normal
}
