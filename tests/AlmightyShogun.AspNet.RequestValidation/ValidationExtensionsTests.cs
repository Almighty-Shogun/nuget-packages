using System.Net;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Options;
using AlmightyShogun.AspNet.Localization;
using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ValidationExtensionsTests
{
    [Fact]
    public void AddAspNetValidation_WhenCalled_ReturnsTheSameServiceCollection()
    {
        ServiceCollection services = new();

        Assert.Same(services, services.AddAspNetValidation([]));
        Assert.Same(services, services.AddAspNetValidation());
    }

    [Fact]
    public void AddAspNetValidation_WhenCalled_RegistersTheValidationServices()
    {
        ServiceCollection services = new();

        services.AddAspNetValidation([]);

        AssertSingle<IValidationRuleDescriber, ValidationRuleDescriber>(services, ServiceLifetime.Singleton);
        AssertSingle<ValidationRuleCache, ValidationRuleCache>(services, ServiceLifetime.Singleton);
        AssertSingle<ValidationResponseWriter, ValidationResponseWriter>(services, ServiceLifetime.Scoped);
        AssertSingle<RequestValidator, RequestValidator>(services, ServiceLifetime.Scoped);
        AssertSingle<RequestBodyValidationFilter, RequestBodyValidationFilter>(services, ServiceLifetime.Scoped);
        AssertSingle<RequestValidationFilter, RequestValidationFilter>(services, ServiceLifetime.Scoped);
        Assert.IsType<ValidatorRegistry>(
            Assert.Single(services, descriptor => descriptor.ServiceType == typeof(ValidatorRegistry)).ImplementationInstance
        );
        Assert.DoesNotContain(services, descriptor => descriptor.ServiceType == typeof(EndpointValidationFilter));
    }

    [Fact]
    public async Task AddAspNetValidation_WhenResolved_ConfiguresMvcAndRouteHandlerOptions()
    {
        await using ServiceProvider provider = Provider(services => services.AddAspNetValidation([]));

        MvcOptions mvcOptions = provider.GetRequiredService<IOptions<MvcOptions>>().Value;

        Assert.True(mvcOptions.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes);
        Type[] filterTypes = [.. mvcOptions.Filters.OfType<ServiceFilterAttribute>().Select(filter => filter.ServiceType)];

        Assert.Equal([typeof(RequestBodyValidationFilter), typeof(RequestValidationFilter)], filterTypes);
        Assert.True(provider.GetRequiredService<IOptions<RouteHandlerOptions>>().Value.ThrowOnBadRequest);
    }

    [Fact]
    public async Task AddAspNetValidation_WhenCalledTwice_AddsEachControllerFilterOnce()
    {
        await using ServiceProvider provider = Provider(services => services.AddAspNetValidation([]).AddAspNetValidation([]));

        MvcOptions mvcOptions = provider.GetRequiredService<IOptions<MvcOptions>>().Value;

        Assert.Equal(2, mvcOptions.Filters.OfType<ServiceFilterAttribute>().Count());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AddAspNetValidation_WhenControllersAreAddedInEitherOrder_ReplacesTheFrameworkFactory(bool controllersFirst)
    {
        await using ServiceProvider provider = Provider(services =>
        {
            if (controllersFirst)
            {
                services.AddControllers();
            }

            services.AddAspNetValidation([]);

            if (!controllersFirst)
            {
                services.AddControllers();
            }
        });

        ApiBehaviorOptions options = provider.GetRequiredService<IOptions<ApiBehaviorOptions>>().Value;

        Assert.Equal(typeof(ModelStateValidationResponseFactory), options.InvalidModelStateResponseFactory.Method.DeclaringType);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AddAspNetValidation_WhenTheAppConfiguresItsOwnResponseFactory_KeepsIt(bool validationFirst)
    {
        Func<ActionContext, IActionResult> ownFactory = _ => new StatusCodeResult(PipelineCustomFactoryResult.StatusCode);

        await using ServiceProvider provider = Provider(services =>
        {
            if (validationFirst)
            {
                services.AddAspNetValidation([]);
            }

            services.AddControllers().ConfigureApiBehaviorOptions(options => options.InvalidModelStateResponseFactory = ownFactory);

            if (!validationFirst)
            {
                services.AddAspNetValidation([]);
            }
        });

        Assert.Same(ownFactory, provider.GetRequiredService<IOptions<ApiBehaviorOptions>>().Value.InvalidModelStateResponseFactory);
    }

    [Fact]
    public async Task AddAspNetValidation_WhenCalledWithoutAssemblies_ScansTheCallingAssembly()
    {
        await using ServiceProvider provider = Provider(services => services.AddAspNetValidation());

        Assert.True(provider.GetRequiredService<ValidatorRegistry>().HasValidator(typeof(PipelineFluentRequest)));
    }

    [Fact]
    public async Task AddAspNetValidation_WhenGivenAnEmptyAssemblyArray_FindsNoValidators()
    {
        await using ServiceProvider provider = Provider(services => services.AddAspNetValidation([]));

        Assert.False(provider.GetRequiredService<ValidatorRegistry>().HasValidator(typeof(PipelineFluentRequest)));
    }

    [Fact]
    public void AddAspNetValidation_WhenTwoValidatorsNameOneRequest_Throws()
    {
        ServiceCollection services = new();

        Type first = EmittedValidators.Create<PipelineFluentRequest>("First");
        Type second = EmittedValidators.Create<PipelineFluentRequest>("Second");

        Assert.Throws<InvalidOperationException>(() => services.AddAspNetValidation([new FakeAssembly(first, second)]));
    }

    [Fact]
    public async Task AddAspNetValidation_WhenNoMessageResolverIsRegistered_ThrowsOnResolvingTheFilters()
    {
        await using ServiceProvider provider = new ServiceCollection().AddAspNetValidation([]).BuildServiceProvider();
        await using AsyncServiceScope scope = provider.CreateAsyncScope();

        Assert.Throws<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<RequestValidationFilter>());
        Assert.Throws<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<RequestBodyValidationFilter>());
    }

    [Fact]
    public async Task UseAspNetValidation_WhenCalledOnARouteHandler_ValidatesThatEndpointOnly()
    {
        await using TestApi api = await TestApi.StartAsync(new TestApiOptions
        {
            MapEndpoints = endpoints =>
            {
                endpoints.MapPost("/validated", (PipelineSignupRequest request) => Results.Ok("ok")).UseAspNetValidation();
                endpoints.MapPost("/unvalidated", (PipelineSignupRequest request) => Results.Ok("ok"));
            }
        });

        using HttpResponseMessage validated = await api.PostAsync("/validated", "{}");
        using HttpResponseMessage unvalidated = await api.PostAsync("/unvalidated", "{}");

        Assert.Equal(HttpStatusCode.UnprocessableEntity, validated.StatusCode);
        Assert.Equal("validation.required", (await ValidationBody.Read(validated)).Errors["email"].ErrorDescription);
        Assert.Equal(HttpStatusCode.OK, unvalidated.StatusCode);
    }

    [Fact]
    public async Task UseAspNetValidation_WhenCalledOnARouteGroup_ValidatesEveryEndpointInIt()
    {
        await using TestApi api = await TestApi.StartAsync(new TestApiOptions
        {
            Validators = [typeof(PipelineFluentRequestValidator)],
            MapEndpoints = endpoints =>
            {
                RouteGroupBuilder group = endpoints.MapGroup("/accounts").UseAspNetValidation();

                group.MapPost("/signup", (PipelineSignupRequest request) => Results.Ok("ok"));
                group.MapPost("/fluent", (PipelineFluentRequest request) => Results.Ok("ok"));
            }
        });

        using HttpResponseMessage signup = await api.PostAsync("/accounts/signup", """{"email":"a@b.c","display_name":"ab"}""");
        using HttpResponseMessage fluent = await api.PostAsync("/accounts/fluent", """{"name":"toolong"}""");

        Assert.Equal("validation.min.string(3)", (await ValidationBody.Read(signup)).Errors["display_name"].ErrorDescription);
        Assert.Equal("validation.max.string(5)", (await ValidationBody.Read(fluent)).Errors["name"].ErrorDescription);
    }

    [Fact]
    public void UseAspNetValidation_WhenCalledOnABuilder_ReturnsTheSameBuilder()
    {
        WebApplication app = WebApplication.CreateBuilder().Build();

        RouteHandlerBuilder endpoint = app.MapPost("/", () => "ok");
        RouteGroupBuilder group = app.MapGroup("/group");

        Assert.Same(app, app.UseAspNetValidation());
        Assert.Same(endpoint, endpoint.UseAspNetValidation());
        Assert.Same(group, group.UseAspNetValidation());
    }

    private static ServiceProvider Provider(Action<IServiceCollection> configure)
    {
        ServiceCollection services = new();

        services.AddLogging().AddSingleton<IMessageResolver, EchoMessageResolver>();

        configure(services);

        return services.BuildServiceProvider();
    }

    private static void AssertSingle<TService, TImplementation>(IServiceCollection services, ServiceLifetime lifetime)
    {
        ServiceDescriptor descriptor = Assert.Single(services, descriptor => descriptor.ServiceType == typeof(TService));

        Assert.Equal(typeof(TImplementation), descriptor.ImplementationType);
        Assert.Equal(lifetime, descriptor.Lifetime);
    }
}
