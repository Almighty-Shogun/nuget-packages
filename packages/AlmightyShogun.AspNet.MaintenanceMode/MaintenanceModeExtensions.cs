using AlmightyShogun.Utils;
using AlmightyShogun.AspNet.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AlmightyShogun.AspNet.MaintenanceMode;

/// <summary>
/// Provides extensions for configuring maintenance mode.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
public static class MaintenanceModeExtensions
{
    /// <summary>
    /// Provides maintenance mode service registration extensions.
    /// </summary>
    ///
    /// <param name="serviceCollection">The service collection.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    extension(IServiceCollection serviceCollection)
    {
        /// <summary>
        /// Registers maintenance mode services.
        /// </summary>
        ///
        /// <param name="configuration">The application configuration.</param>
        ///
        /// <returns>The service collection.</returns>
        ///
        /// <remarks>
        /// Registers the HTTP error response writer from <c>AlmightyShogun.AspNet.Core</c>. An existing
        /// <see cref="IHttpErrorResponseWriter"/> or <see cref="TimeProvider"/> registration is kept.
        /// </remarks>
        ///
        /// <author>Almighty-Shogun</author>
        /// <since>4.0.0</since>
        public IServiceCollection AddMaintenanceMode(IConfiguration configuration)
        {
            serviceCollection.TryAddSingleton(TimeProvider.System);

            return serviceCollection
                .AddConfiguration<MaintenanceOptions>(configuration.GetSection("Maintenance"))
                .AddSingleton<IMaintenanceStore, FileMaintenanceStore>()
                .AddSingleton<MaintenanceService>()
                .AddSingleton<IMaintenanceService>(provider => provider.GetRequiredService<MaintenanceService>())
                .AddHttpErrorResponseWriter();
        }
    }

    /// <summary>
    /// Provides maintenance mode middleware extensions.
    /// </summary>
    ///
    /// <param name="applicationBuilder">The application builder.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    extension(IApplicationBuilder applicationBuilder)
    {
        /// <summary>
        /// Adds maintenance mode middleware to the request pipeline.
        /// </summary>
        ///
        /// <returns>The application builder.</returns>
        ///
        /// <remarks>
        /// Run forwarded headers and path base middleware first when they are used.
        /// </remarks>
        ///
        /// <author>Almighty-Shogun</author>
        /// <since>4.0.0</since>
        public IApplicationBuilder UseMaintenanceMode() => applicationBuilder.UseMiddleware<MaintenanceMiddleware>();
    }
}
