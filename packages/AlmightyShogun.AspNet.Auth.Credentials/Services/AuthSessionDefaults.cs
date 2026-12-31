namespace AlmightyShogun.AspNet.Auth.Credentials;

/// <summary>
/// Defines shared timing and retry limits for authentication services.
/// </summary>
///
/// <remarks>
/// Non-generic to avoid duplicating static fields for each user type.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal static class AuthSessionDefaults
{
    /// <summary>
    /// The maximum attempts to persist session revocations after token reuse.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.1.0</since>
    internal const int RevocationSaveAttempts = 5;

    /// <summary>
    /// The maximum attempts for credential updates and token redemption.
    /// </summary>
    ///
    /// <remarks>
    /// Lower than <see cref="RevocationSaveAttempts"/> due to password hashing costs.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    internal const int CredentialWriteAttempts = 3;

    /// <summary>
    /// The wrong two-factor codes in a row that block the user's codes.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    internal const int TwoFactorFailedAttempts = 5;

    /// <summary>
    /// The grace period before a reused refresh token triggers session revocation.
    /// </summary>
    ///
    /// <remarks>
    /// Reuse within this period is rejected without revoking sessions.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    internal static readonly TimeSpan RotationGrace = TimeSpan.FromSeconds(30);

    /// <summary>
    /// How long the user's two-factor codes stay refused after the last allowed wrong code.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    internal static readonly TimeSpan TwoFactorBlockDuration = TimeSpan.FromMinutes(15);
}
