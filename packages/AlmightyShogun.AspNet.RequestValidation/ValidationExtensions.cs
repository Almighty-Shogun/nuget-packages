using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Provides extension methods for registering and configuring ASP.NET request validation.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
public static class ValidationExtensions
{
    /// <summary>
    /// Provides extension methods for registering validation services.
    /// </summary>
    ///
    /// <param name="serviceCollection">The service collection.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    extension(IServiceCollection serviceCollection)
    {
        /// <summary>
        /// Registers validation services and discovers validators in the calling assembly.
        /// </summary>
        ///
        /// <returns>The service collection.</returns>
        ///
        /// <exception cref="InvalidOperationException">
        /// Duplicate validators are discovered or a validator lacks a public parameterless constructor.
        /// </exception>
        ///
        /// <author>Almighty-Shogun</author>
        /// <since>4.0.0</since>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public IServiceCollection AddAspNetValidation()
            => serviceCollection.AddAspNetValidation([Assembly.GetCallingAssembly()]);

        /// <summary>
        /// Registers validation services, configures MVC and discovers validators in the specified assemblies.
        /// </summary>
        ///
        /// <param name="assemblies">
        /// The assemblies to scan for validators. An empty array disables validator discovery.
        /// </param>
        ///
        /// <returns>The service collection.</returns>
        ///
        /// <exception cref="InvalidOperationException">
        /// Duplicate validators are discovered or a validator lacks a public parameterless constructor.
        /// </exception>
        ///
        /// <remarks>
        /// Requires <c>AddMessageLocalization</c> from <c>AlmightyShogun.AspNet.Localization</c>.
        /// MVC filters are registered globally without adding MVC services.
        /// Minimal API binding exceptions are enabled, and MVC implicit required validation is disabled.
        /// MVC's default invalid model-state response factory is replaced, in either registration order; one the application sets is kept.
        /// Attribute rules are constructed lazily.
        /// Middleware and minimal API endpoint filters must be registered separately.
        /// </remarks>
        ///
        /// <author>Almighty-Shogun</author>
        /// <since>4.0.0</since>
        public IServiceCollection AddAspNetValidation(Assembly[] assemblies) => serviceCollection
            .AddSingleton<IValidationRuleDescriber, ValidationRuleDescriber>()
            .AddSingleton(new ValidatorRegistry(assemblies))
            .AddSingleton<ValidationRuleCache>()
            .AddScoped<ValidationResponseWriter>()
            .AddScoped<RequestValidator>()
            .AddScoped<RequestBodyValidationFilter>()
            .AddScoped<RequestValidationFilter>()
            .Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true)
            .PostConfigure<ApiBehaviorOptions>(options =>
            {
                if (IsFrameworkResponseFactory(options.InvalidModelStateResponseFactory))
                {
                    options.InvalidModelStateResponseFactory = ModelStateValidationResponseFactory.Create;
                }
            })
            .Configure<MvcOptions>(options =>
            {
                options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;

                ServiceFilterAttribute[] serviceFilters = options.Filters.OfType<ServiceFilterAttribute>().ToArray();

                if (serviceFilters.All(filter => filter.ServiceType != typeof(RequestBodyValidationFilter)))
                {
                    options.Filters.AddService<RequestBodyValidationFilter>();
                }

                if (serviceFilters.All(filter => filter.ServiceType != typeof(RequestValidationFilter)))
                {
                    options.Filters.AddService<RequestValidationFilter>();
                }
            });
    }

    /// <summary>
    /// Provides extension methods for registering validation middleware.
    /// </summary>
    ///
    /// <param name="applicationBuilder">The application builder.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    extension(IApplicationBuilder applicationBuilder)
    {
        /// <summary>
        /// Registers middleware that converts request body and binding failures into standardized error responses.
        /// </summary>
        ///
        /// <returns>The application builder.</returns>
        ///
        /// <remarks>
        /// Register before routing to catch downstream request body binding failures.
        /// </remarks>
        ///
        /// <author>Almighty-Shogun</author>
        /// <since>4.0.0</since>
        public IApplicationBuilder UseAspNetValidation() => applicationBuilder.UseMiddleware<InvalidRequestBodyMiddleware>();
    }

    /// <summary>
    /// Provides extension methods for validating minimal API endpoints.
    /// </summary>
    ///
    /// <param name="routeHandlerBuilder">The route handler builder.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    extension(RouteHandlerBuilder routeHandlerBuilder)
    {
        /// <summary>
        /// Adds request validation to a minimal API endpoint.
        /// </summary>
        ///
        /// <returns>The route handler builder.</returns>
        ///
        /// <author>Almighty-Shogun</author>
        /// <since>4.0.0</since>
        public RouteHandlerBuilder UseAspNetValidation() => routeHandlerBuilder.AddEndpointFilter<EndpointValidationFilter>();
    }

    /// <summary>
    /// Provides extension methods for validating minimal API route groups.
    /// </summary>
    ///
    /// <param name="routeGroupBuilder">The route group builder.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    extension(RouteGroupBuilder routeGroupBuilder)
    {
        /// <summary>
        /// Adds request validation to all endpoints in a route group.
        /// </summary>
        ///
        /// <returns>The route group builder.</returns>
        ///
        /// <author>Almighty-Shogun</author>
        /// <since>4.0.0</since>
        public RouteGroupBuilder UseAspNetValidation() => routeGroupBuilder.AddEndpointFilter<EndpointValidationFilter>();
    }

    /// <summary>
    /// Determines whether an invalid model-state response factory is unset or MVC's own default.
    /// </summary>
    ///
    /// <param name="factory">The configured response factory.</param>
    ///
    /// <returns><c>true</c> if the factory is <c>null</c> or declared in the MVC core assembly; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// Any factory declared outside the MVC core assembly is treated as set by the application.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool IsFrameworkResponseFactory(Func<ActionContext, IActionResult>? factory)
        => factory is null || factory.Method.Module.Assembly == typeof(ApiBehaviorOptions).Assembly;
}
