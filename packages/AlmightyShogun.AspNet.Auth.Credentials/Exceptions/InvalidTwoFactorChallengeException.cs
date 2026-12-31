namespace AlmightyShogun.AspNet.Auth.Credentials;

/// <summary>
/// Thrown when a two-factor challenge is invalid, expired, used, or belongs to another application.
/// </summary>
///
/// <remarks>
/// A password change or reset and a later sign-in of the same user retire every unused challenge.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.1.0</since>
public sealed class InvalidTwoFactorChallengeException : Exception;
