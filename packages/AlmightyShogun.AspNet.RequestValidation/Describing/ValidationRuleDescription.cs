namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Represents a validation rule description exposed to clients.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
public sealed record ValidationRuleDescription
{
    /// <summary>
    /// The rule name derived from the attribute type without its generic arity and trailing <c>Attribute</c> suffix, if present.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public required string Rule { get; init; }

    /// <summary>
    /// The attribute argument values in constructor order.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public required IReadOnlyList<object?> Arguments { get; init; }
}
