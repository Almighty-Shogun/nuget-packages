using System.Text;
using AlmightyShogun.AspNet.RequestValidation;

namespace AlmightyShogun.AspNet.Auth.Credentials;

/// <summary>
/// Represents a public user registration request.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
public sealed record RegisterRequest
{
    /// <summary>
    /// The new user's email address.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    [Email]
    [Required]
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// The new user's username.
    /// </summary>
    ///
    /// <remarks>
    /// Does not allow assigning roles or permissions.
    /// Use <see cref="CreateUserRequest"/> for administrative user creation.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    [Required]
    public string Username { get; set; } = string.Empty;

    /// <summary>
    /// The new user's password.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    [Min(8)]
    [Required]
    [PasswordSecure]
    public string Password { get; set; } = string.Empty;

    /// <summary>
    /// Appends the members to the record's string form, masking the password.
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
        builder.Append("Email = ").Append(Email);
        builder.Append(", Username = ").Append(Username);
        builder.Append(", Password = ***");

        return true;
    }
}
