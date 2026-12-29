using System.ComponentModel.DataAnnotations;

namespace AlmightyShogun.AspNet.Auth;

/// <summary>
/// Validates that every host mapping has a non-blank application audience.
/// </summary>
///
/// <remarks>
/// A <c>null</c> value is valid.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
[AttributeUsage(AttributeTargets.Property)]
internal sealed class HostAudiencesAttribute : ValidationAttribute
{
    /// <inheritdoc />
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        bool isValid = value is not IReadOnlyDictionary<string, string?> hosts
                       || hosts.Values.All(audience => !string.IsNullOrWhiteSpace(audience));

        if (isValid)
            return ValidationResult.Success;

        return new ValidationResult(
            "Every Auth:Hosts entry must have an audience value.",
            validationContext.MemberName is { } memberName ? [memberName] : null
        );
    }
}
