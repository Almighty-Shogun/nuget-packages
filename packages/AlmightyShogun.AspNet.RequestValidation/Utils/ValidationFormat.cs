using System.ComponentModel.DataAnnotations;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Provides shared format validation helpers.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal static class ValidationFormat
{
    /// <summary>
    /// The shared email address validator.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static readonly EmailAddressAttribute _emailAddressAttribute = new();

    /// <summary>
    /// Validates an email address using <see cref="EmailAddressAttribute"/>.
    /// </summary>
    ///
    /// <param name="value">The email address to validate.</param>
    ///
    /// <returns><c>true</c> if the address is accepted; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static bool IsEmail(string value) => _emailAddressAttribute.IsValid(value);
}
