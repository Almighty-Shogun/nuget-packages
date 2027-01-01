using System.ComponentModel.DataAnnotations;

namespace AlmightyShogun.AspNet.MaintenanceMode;

/// <summary>
/// Validates that every entry in a string list is a single IP address.
/// </summary>
///
/// <remarks>
/// A null value is valid. CIDR ranges, IPv4 entries not in canonical dotted-quad form, IPv6 entries whose scope does not
/// resolve and other non-address entries fail, and the error message names them.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
[AttributeUsage(AttributeTargets.Property)]
internal sealed class IpAddressListAttribute : ValidationAttribute
{
    /// <inheritdoc />
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value is not IEnumerable<string?> entries)
            return ValidationResult.Success;

        IReadOnlyList<string?> invalid = MaintenanceIpAddress.FindInvalid(entries);

        if (invalid.Count is 0)
            return ValidationResult.Success;

        return new ValidationResult(
            $"{validationContext.DisplayName} accepts single IP addresses only; "
            + $"invalid entries: {MaintenanceIpAddress.Describe(invalid)}.",
            validationContext.MemberName is { } memberName ? [memberName] : null
        );
    }
}
