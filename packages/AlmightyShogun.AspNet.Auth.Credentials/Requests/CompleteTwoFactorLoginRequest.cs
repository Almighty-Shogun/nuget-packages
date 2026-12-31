using System.Text;
using AlmightyShogun.AspNet.RequestValidation;

namespace AlmightyShogun.AspNet.Auth.Credentials;

/// <summary>
/// Represents a request to complete a two-factor login.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.1.0</since>
public sealed record CompleteTwoFactorLoginRequest
{
    /// <summary>
    /// The authenticator or recovery code used to complete login.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.1.0</since>
    [Required]
    public string Code { get; set; } = string.Empty;

    /// <summary>
    /// The challenge token issued during sign-in.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.1.0</since>
    [Required]
    public string Challenge { get; set; } = string.Empty;

    /// <summary>
    /// Appends the members to the record's string form, masking the code and the challenge.
    /// </summary>
    ///
    /// <param name="builder">The string builder of <see cref="ToString"/>.</param>
    ///
    /// <returns>True, since members were appended.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Code = ***");
        builder.Append(", Challenge = ***");

        return true;
    }
}
