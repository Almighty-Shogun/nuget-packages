using System.ComponentModel.DataAnnotations;

namespace AlmightyShogun.AspNet.MaintenanceMode;

/// <summary>
/// Validates that no entry in a path prefix list is the root path.
/// </summary>
///
/// <remarks>
/// A null value is valid. An entry that normalizes to <c>/</c> fails, since it would allow every request.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
[AttributeUsage(AttributeTargets.Property)]
internal sealed class PathPrefixListAttribute : ValidationAttribute
{
    /// <inheritdoc />
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value is not IEnumerable<string?> entries || !entries.Any(MaintenancePath.IsRoot))
            return ValidationResult.Success;

        return new ValidationResult(
            $"{validationContext.DisplayName} must not contain the root path '/', which would allow every request.",
            validationContext.MemberName is { } memberName ? [memberName] : null
        );
    }
}
