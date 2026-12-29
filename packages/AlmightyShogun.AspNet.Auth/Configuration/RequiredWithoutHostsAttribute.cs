using System.ComponentModel.DataAnnotations;

namespace AlmightyShogun.AspNet.Auth;

/// <summary>
/// Validates that a value is set when the validated <see cref="AuthOptions"/> configure no hosts.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
[AttributeUsage(AttributeTargets.Property)]
internal sealed class RequiredWithoutHostsAttribute : ValidationAttribute
{
    /// <inheritdoc />
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        bool isValid = validationContext.ObjectInstance is not AuthOptions { Hosts.Count: 0 }
                       || (value is string text && !string.IsNullOrWhiteSpace(text));

        if (isValid)
            return ValidationResult.Success;

        return new ValidationResult(
            "Auth:DefaultApp must be set when Auth:Hosts is empty, "
            + "because every token carries an audience and it is always validated.",
            validationContext.MemberName is { } memberName ? [memberName] : null
        );
    }
}
