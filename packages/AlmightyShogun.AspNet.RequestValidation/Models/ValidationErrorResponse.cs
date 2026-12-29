using AlmightyShogun.AspNet.Core;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Represents an HTTP error response containing validation errors.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
public sealed record ValidationErrorResponse : HttpErrorResponse
{
    /// <summary>
    /// The validation errors keyed by field name, with one error per field.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public required IReadOnlyDictionary<string, ValidationRuleError> Errors { get; init; }
}
