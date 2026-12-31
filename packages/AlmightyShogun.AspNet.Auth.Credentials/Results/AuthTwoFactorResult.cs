using System.Text;

namespace AlmightyShogun.AspNet.Auth.Credentials;

/// <summary>
/// Contains the details required to configure two-factor authentication.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
public sealed record AuthTwoFactorResult
{
    /// <summary>
    /// The <c>otpauth://</c> URI used to generate an authenticator QR code.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public required string Uri { get; init; }

    /// <summary>
    /// The Base32 secret used to configure an authenticator application.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public required string Secret { get; init; }

    /// <summary>
    /// Appends the members to the record's string form, masking the secret and the URI that carries it.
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
        builder.Append("Uri = ***");
        builder.Append(", Secret = ***");

        return true;
    }
}
