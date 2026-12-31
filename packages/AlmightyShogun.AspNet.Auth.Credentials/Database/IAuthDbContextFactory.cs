namespace AlmightyShogun.AspNet.Auth.Credentials;

/// <summary>
/// Defines the creation of the package's own instances of the application's authentication database context.
/// </summary>
///
/// <typeparam name="TUser">The application's user entity.</typeparam>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
internal interface IAuthDbContextFactory<TUser> where TUser : AuthUser
{
    /// <summary>
    /// Creates a new instance of the application's authentication database context.
    /// </summary>
    ///
    /// <returns>The new context, which the caller disposes.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    AuthDbContext<TUser> Create();
}
