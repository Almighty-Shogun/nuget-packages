namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Represents a validation error returned to the client.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
public sealed record ValidationRuleError
{
    /// <summary>
    /// The deterministic numeric error code derived from the message key.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public required long Code { get; init; }

    /// <summary>
    /// The machine-readable error name.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public required string Error { get; init; }

    /// <summary>
    /// The localized, human-readable error description, if available.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public required string? ErrorDescription { get; init; }
}
