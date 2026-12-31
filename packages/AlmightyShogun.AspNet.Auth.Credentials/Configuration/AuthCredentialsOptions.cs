using Microsoft.Extensions.Options;
using System.ComponentModel.DataAnnotations;

namespace AlmightyShogun.AspNet.Auth.Credentials;

/// <summary>
/// Represents the credential authentication, session lifetime, and token lifetime options.
/// </summary>
///
/// <remarks>
/// Bound from the <c>AuthCredentials</c> configuration section.
/// All options have defaults.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
public sealed record AuthCredentialsOptions
{
    /// <summary>
    /// The password reset token lifetime in minutes.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    [Range(1, int.MaxValue)]
    public int PasswordResetMinutes { get; init; } = 60;

    /// <summary>
    /// The account lockout options, disabled by default.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    [ValidateObjectMembers]
    public LockoutOptions Lockout { get; init; } = new();

    /// <summary>
    /// The two-factor authentication options.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    [ValidateObjectMembers]
    public TwoFactorOptions TwoFactor { get; init; } = new();

    /// <summary>
    /// The email verification token lifetime in minutes.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.1.0</since>
    [Range(1, int.MaxValue)]
    public int EmailVerificationMinutes { get; init; } = 1440;

    /// <summary>
    /// The maximum session lifetime in days (1–36500), or <c>null</c> for no absolute limit.
    /// </summary>
    ///
    /// <remarks>
    /// Refreshing a session cannot extend it beyond this lifetime.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    [Range(1, 36500)]
    public int? AbsoluteSessionLifetimeDays { get; init; } = 30;

    /// <summary>
    /// The minimum forgot-password request duration in milliseconds.
    /// </summary>
    ///
    /// <remarks>
    /// Helps reduce account enumeration through response timing.
    /// Configure a value above the normal duration of both request paths.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    [Range(1, int.MaxValue)]
    public int ForgotPasswordMinimumMilliseconds { get; init; } = 200;
}
