using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.AspNet.Auth.Credentials;

/// <summary>
/// Creates instances of the application's database context type, separate from the scope's own instance.
/// </summary>
///
/// <typeparam name="TDbContext">The application's authentication database context.</typeparam>
/// <typeparam name="TUser">The application's user entity.</typeparam>
/// <param name="serviceProvider">The scope's service provider, which supplies the context's constructor arguments.</param>
///
/// <remarks>
/// The context's options and other constructor arguments come from the scope, so an instance works with options that
/// <c>AddDbContext</c> registers as scoped and <c>AddDbContextPool</c> registers as a singleton.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
internal sealed class AuthDbContextFactory<TDbContext, TUser>(
    IServiceProvider serviceProvider
) : IAuthDbContextFactory<TUser> where TDbContext : AuthDbContext<TUser> where TUser : AuthUser
{
    /// <inheritdoc />
    public AuthDbContext<TUser> Create() => ActivatorUtilities.CreateInstance<TDbContext>(serviceProvider);
}
