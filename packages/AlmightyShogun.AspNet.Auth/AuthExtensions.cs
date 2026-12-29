using AlmightyShogun.Utils;
using AlmightyShogun.AspNet.Core;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AlmightyShogun.AspNet.Auth;

/// <summary>
/// Registers JWT authentication and authorization services.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>2.3.0</since>
public static class AuthExtensions
{
    /// <summary>
    /// Provides authentication service registration extensions.
    /// </summary>
    ///
    /// <param name="serviceCollection">The service collection.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>2.3.0</since>
    extension(IServiceCollection serviceCollection)
    {
        /// <summary>
        /// Registers JWT authentication, authorization, and related services.
        /// </summary>
        ///
        /// <param name="configuration">The application configuration.</param>
        /// <param name="registerExceptionHandler">Whether to register the authentication exception handler.</param>
        ///
        /// <returns>The service collection.</returns>
        ///
        /// <remarks>
        /// An existing <see cref="TimeProvider"/> registration is kept.
        /// </remarks>
        ///
        /// <author>Almighty-Shogun</author>
        /// <since>4.0.0</since>
        public IServiceCollection AddAuth(IConfiguration configuration, bool registerExceptionHandler = true)
        {
            serviceCollection
                .AddConfiguration<AuthOptions>(configuration.GetSection("Auth"))
                .AddSingleton<JwtAuthExceptionMapper>()
                .AddHttpContextAccessor()
                .AddAuthorization()
                .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer();

            serviceCollection
                .AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
                .Configure<IOptions<AuthOptions>, IAppHostResolver>(ConfigureJwtBearer);

            serviceCollection.TryAddSingleton(TimeProvider.System);

            if (registerExceptionHandler)
            {
                serviceCollection.AddExceptionHandler<JwtAuthExceptionHandler>();
            }

            return serviceCollection
                .AddSingleton<IAppHostResolver, AppHostResolver>()
                .AddSingleton<IAuthTokenGenerator, AuthTokenGenerator>()
                .AddHttpErrorResponseWriter()
                .ReplaceService<IAuthorizationPolicyProvider, PermissionPolicyProvider>()
                .ReplaceService<IAuthorizationMiddlewareResultHandler, AuthorizationErrorResultHandler>()
                .AddScoped<IAuthorizationHandler, PermissionAuthorizationHandler>();
        }
    }

    /// <summary>
    /// Configures JWT bearer token validation using the authentication options.
    /// </summary>
    ///
    /// <param name="jwtBearerOptions">The JWT bearer options.</param>
    /// <param name="authOptions">The authentication options.</param>
    /// <param name="appHostResolver">The application host resolver.</param>
    ///
    /// <remarks>
    /// When host scoping is enabled, a validated token also fails unless its audience is the application of the request host.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static void ConfigureJwtBearer(
        JwtBearerOptions jwtBearerOptions,
        IOptions<AuthOptions> authOptions,
        IAppHostResolver appHostResolver
    )
    {
        AuthOptions options = authOptions.Value;

        jwtBearerOptions.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateLifetime = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ClockSkew = TimeSpan.FromSeconds(options.ClockSkewSeconds),
            ValidIssuer = options.Issuer,
            ValidAudiences = options.ValidAudiences,
            IssuerSigningKey = AuthSigningKey.Create(options.Secret)
        };

        jwtBearerOptions.Events = new JwtBearerEvents
        {
            OnTokenValidated = context =>
            {
                if (!options.IsScoped())
                    return Task.CompletedTask;

                if (!appHostResolver.TryResolveAppFromHost(context.HttpContext.Request.Host.Host, out string app))
                {
                    context.Fail("The request host resolves to no configured application.");
                }
                else if (!AppAudience.Matches(context.Principal, app))
                {
                    context.Fail("The token was issued for a different application.");
                }

                return Task.CompletedTask;
            }
        };
    }
}
