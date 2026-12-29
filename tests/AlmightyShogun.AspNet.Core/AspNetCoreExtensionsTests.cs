using System.Net;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.HttpOverrides;
using AlmightyShogun.AspNet.Localization;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using IPNetwork = System.Net.IPNetwork;

namespace AlmightyShogun.AspNet.Core.Tests;

public sealed class AspNetCoreExtensionsTests
{
    [Fact]
    public void AddCorsPolicy_WhenEverySectionIsSet_RestrictsThePolicyToThem()
    {
        IConfiguration configuration = Configuration(
            ("AllowedOrigins:0", "https://app.example"),
            ("AllowedOrigins:1", "https://admin.example"),
            ("AllowedHeaders:0", "X-Request-Id"),
            ("AllowedMethods:0", "GET"),
            ("AllowedMethods:1", "POST")
        );

        CorsPolicy policy = Policy(new ServiceCollection().AddCorsPolicy("web", configuration));

        Assert.Equal(["https://app.example", "https://admin.example"], policy.Origins);
        Assert.Equal(["X-Request-Id"], policy.Headers);
        Assert.Equal(["GET", "POST"], policy.Methods);
        Assert.True(policy.SupportsCredentials);
        Assert.False(policy.AllowAnyOrigin);
        Assert.False(policy.AllowAnyHeader);
        Assert.False(policy.AllowAnyMethod);
    }

    [Fact]
    public void AddCorsPolicy_WhenNoSectionIsSet_AllowsAnyHeaderAndMethodButNoOrigin()
    {
        CorsPolicy policy = Policy(new ServiceCollection().AddCorsPolicy("web", Configuration()));

        Assert.Empty(policy.Origins);
        Assert.False(policy.AllowAnyOrigin);
        Assert.True(policy.AllowAnyHeader);
        Assert.True(policy.AllowAnyMethod);
        Assert.True(policy.SupportsCredentials);
    }

    [Fact]
    public void AddCorsPolicy_WhenTheOriginsContainAWildcard_Throws()
    {
        ServiceCollection services = new();

        services.AddCorsPolicy("web", Configuration(("AllowedOrigins:0", "https://app.example"), ("AllowedOrigins:1", "*")));

        var exception = Assert.Throws<InvalidOperationException>(() => Policy(services));

        Assert.Contains("'*' wildcard", exception.Message);
    }

    [Fact]
    public void AddCorsPolicy_WhenCalled_ReturnsTheServiceCollection()
    {
        ServiceCollection services = new();

        Assert.Same(services, services.AddCorsPolicy("web", Configuration()));
    }

    [Fact]
    public void AddCloudflareHeaders_WhenCalledWithDefaults_TrustsOnlyTheCloudflareNetworks()
    {
        ServiceCollection services = new();

        IServiceCollection returned = services.AddCloudflareHeaders();

        ForwardedHeadersOptions options = ForwardingOptions(services);

        Assert.Same(services, returned);
        Assert.Equal(ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto, options.ForwardedHeaders);
        Assert.Equal("CF-Connecting-IP", options.ForwardedForHeaderName);
        Assert.Null(options.ForwardLimit);
        Assert.Empty(options.KnownProxies);
        Assert.Equal(CloudflareDefaults.Networks, options.KnownIPNetworks);
    }

    [Fact]
    public void AddCloudflareHeaders_WhenOptionsAreGiven_AppliesThem()
    {
        ServiceCollection services = new();
        IPNetwork internalNetwork = IPNetwork.Parse("10.0.0.0/8");

        services.AddCloudflareHeaders("X-Real-IP", [internalNetwork], 2);

        ForwardedHeadersOptions options = ForwardingOptions(services);

        Assert.Equal("X-Real-IP", options.ForwardedForHeaderName);
        Assert.Equal(2, options.ForwardLimit);
        Assert.Equal([.. CloudflareDefaults.Networks, internalNetwork], options.KnownIPNetworks);
    }

    [Theory]
    [InlineData("173.245.48.1", "203.0.113.7 https")]
    [InlineData("2606:4700::1", "203.0.113.7 https")]
    [InlineData("198.51.100.1", "198.51.100.1 http")]
    [InlineData("127.0.0.1", "127.0.0.1 http")]
    public async Task AddCloudflareHeaders_WhenARequestIsForwarded_AppliesTheHeadersOnlyFromACloudflareProxy(string proxyAddress, string expected)
    {
        using IHost host = await StartHost(services => services.AddCloudflareHeaders(), app =>
        {
            app.UseForwardedHeaders();
            app.Run(context => context.Response.WriteAsync($"{context.Connection.RemoteIpAddress} {context.Request.Scheme}"));
        });

        HttpContext context = await host.GetTestServer().SendAsync(request =>
        {
            request.Connection.RemoteIpAddress = IPAddress.Parse(proxyAddress);
            request.Request.Headers[CloudflareDefaults.ClientIpHeader] = "203.0.113.7";
            request.Request.Headers["X-Forwarded-Proto"] = "https";
        }, TestContext.Current.CancellationToken);

        using StreamReader reader = new(context.Response.Body);

        Assert.Equal(expected, await reader.ReadToEndAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public void AddHttpErrorResponseWriter_WhenCalled_RegistersTheWriterAsASingleton()
    {
        ServiceCollection services = new();

        IServiceCollection returned = services.AddHttpErrorResponseWriter();

        ServiceDescriptor descriptor = Assert.Single(services, service => service.ServiceType == typeof(IHttpErrorResponseWriter));

        Assert.Same(services, returned);
        Assert.Equal(typeof(HttpErrorResponseWriter), descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
    }

    [Fact]
    public void AddHttpErrorResponseWriter_WhenAWriterIsRegistered_KeepsIt()
    {
        ServiceCollection services = new();

        services.AddSingleton<IHttpErrorResponseWriter, SilentResponseWriter>();
        services.AddHttpErrorResponseWriter();

        ServiceDescriptor descriptor = Assert.Single(services, service => service.ServiceType == typeof(IHttpErrorResponseWriter));

        Assert.Equal(typeof(SilentResponseWriter), descriptor.ImplementationType);
    }

    [Fact]
    public void AddExceptionHandling_WhenCalled_RegistersTheFrameworkHandlerBeforeTheFallback()
    {
        ServiceCollection services = new();

        IServiceCollection returned = services.AddExceptionHandling();

        Type?[] handlers = services
            .Where(service => service.ServiceType == typeof(IExceptionHandler))
            .Select(service => service.ImplementationType)
            .ToArray();

        Assert.Same(services, returned);
        Assert.Equal([typeof(FrameworkExceptionHandler), typeof(UnhandledExceptionHandler)], handlers);
    }

    [Fact]
    public void AddExceptionHandling_WhenNoWriterIsRegistered_RegistersTheDefaultWriter()
    {
        ServiceCollection services = new();

        services.AddExceptionHandling();

        ServiceDescriptor descriptor = Assert.Single(services, service => service.ServiceType == typeof(IHttpErrorResponseWriter));

        Assert.Equal(typeof(HttpErrorResponseWriter), descriptor.ImplementationType);
        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);
    }

    [Fact]
    public void AddExceptionHandling_WhenAWriterIsRegistered_KeepsIt()
    {
        ServiceCollection services = new();

        services.AddScoped<IHttpErrorResponseWriter, SilentResponseWriter>();
        services.AddExceptionHandling();

        ServiceDescriptor descriptor = Assert.Single(services, service => service.ServiceType == typeof(IHttpErrorResponseWriter));

        Assert.Equal(typeof(SilentResponseWriter), descriptor.ImplementationType);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AddExceptionHandling_WhenCalled_SetsSuppressMapClientErrors(bool suppressMapClientErrors)
    {
        ServiceCollection services = new();

        services.AddExceptionHandling(suppressMapClientErrors);

        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.Equal(suppressMapClientErrors, provider.GetRequiredService<IOptions<ApiBehaviorOptions>>().Value.SuppressMapClientErrors);
    }

    [Fact]
    public void AddExceptionHandling_WhenCalledWithoutArguments_SuppressesMapClientErrors()
    {
        ServiceCollection services = new();

        services.AddExceptionHandling();

        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.True(provider.GetRequiredService<IOptions<ApiBehaviorOptions>>().Value.SuppressMapClientErrors);
    }

    [Fact]
    public async Task UseHttpErrorResponses_WhenNoEndpointMatches_WritesTheNotFoundBodyWithTheMessageKey()
    {
        using IHost host = await StartErrorHost(_ => { }, _ => { });

        using HttpResponseMessage response = await Get(host, "/missing");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/json; charset=utf-8", response.Content.Headers.ContentType?.ToString());
        Assert.Equal("""{"code":404,"error":"not_found","errorDescription":"http-error.404"}""", await Body(response));
    }

    [Fact]
    public async Task UseHttpErrorResponses_WhenAMessageResolverIsRegistered_UsesTheResolvedDescription()
    {
        using IHost host = await StartErrorHost(services => services.AddScoped<IMessageResolver, PrefixMessageResolver>(), _ => { });

        using HttpResponseMessage response = await Get(host, "/missing");

        Assert.Equal("resolved:http-error.404", ErrorBody.Parse(await Body(response)).ErrorDescription);
    }

    [Fact]
    public async Task UseHttpErrorResponses_WhenAnEndpointSetsAnErrorStatusWithoutABody_WritesTheErrorBody()
    {
        using IHost host = await StartErrorHost(_ => { }, endpoints => endpoints.MapGet("/forbidden", context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;

            return Task.CompletedTask;
        }));

        using HttpResponseMessage response = await Get(host, "/forbidden");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("""{"code":403,"error":"forbidden","errorDescription":"http-error.403"}""", await Body(response));
    }

    [Fact]
    public async Task UseHttpErrorResponses_WhenAnEndpointWritesAnErrorBody_KeepsIt()
    {
        using IHost host = await StartErrorHost(_ => { }, endpoints => endpoints.MapGet("/conflict", async context =>
        {
            context.Response.StatusCode = StatusCodes.Status409Conflict;

            await context.Response.WriteAsync("custom");
        }));

        using HttpResponseMessage response = await Get(host, "/conflict");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("custom", await Body(response));
    }

    [Fact]
    public async Task UseHttpErrorResponses_WhenAnEndpointThrows_WritesTheInternalServerErrorBody()
    {
        using IHost host = await StartErrorHost(_ => { }, endpoints => endpoints.MapGet("/throw", _ => throw new InvalidOperationException("Boom.")));

        using HttpResponseMessage response = await Get(host, "/throw");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("""{"code":500,"error":"internal_server_error","errorDescription":"http-error.500"}""", await Body(response));
    }

    [Fact]
    public async Task UseHttpErrorResponses_WhenAnEndpointThrowsABadHttpRequest_WritesItsStatusCode()
    {
        using IHost host = await StartErrorHost(
            _ => { },
            endpoints => endpoints.MapGet("/large", _ => throw new BadHttpRequestException("Too large.", StatusCodes.Status413PayloadTooLarge))
        );

        using HttpResponseMessage response = await Get(host, "/large");

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        Assert.Equal("""{"code":413,"error":"payload_too_large","errorDescription":"http-error.413"}""", await Body(response));
    }

    [Fact]
    public async Task UseHttpErrorResponses_WhenAnApplicationHandlerIsRegisteredFirst_LetsItHandleTheException()
    {
        using IHost host = await StartErrorHost(
            services => services.AddExceptionHandler<ClaimingExceptionHandler>(),
            endpoints => endpoints.MapGet("/throw", _ => throw new InvalidOperationException("Boom.")),
            true
        );

        using HttpResponseMessage response = await Get(host, "/throw");

        Assert.Equal((HttpStatusCode)StatusCodes.Status418ImATeapot, response.StatusCode);
        Assert.Equal("claimed", await Body(response));
    }

    [Fact]
    public async Task UseHttpErrorResponses_WhenTheWriterIsScoped_UsesItForExceptions()
    {
        using IHost host = await StartErrorHost(
            services => services.AddScoped<IHttpErrorResponseWriter, HttpErrorResponseWriter>(),
            endpoints => endpoints.MapGet("/throw", _ => throw new InvalidOperationException("Boom.")),
            true
        );

        using HttpResponseMessage response = await Get(host, "/throw");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("""{"code":500,"error":"internal_server_error","errorDescription":"http-error.500"}""", await Body(response));
    }

    [Fact]
    public async Task UseHttpErrorResponses_WhenOnlyAddExceptionHandlingRegistersServices_WritesTheErrorBodies()
    {
        using IHost host = await StartHost(
            services => services.AddRouting().AddExceptionHandling(),
            app =>
            {
                app.UseHttpErrorResponses();
                app.UseRouting();
                app.UseEndpoints(endpoints => endpoints.MapGet("/throw", _ => throw new InvalidOperationException("Boom.")));
            }
        );

        using HttpResponseMessage thrown = await Get(host, "/throw");
        using HttpResponseMessage missing = await Get(host, "/missing");

        Assert.Equal("""{"code":500,"error":"internal_server_error","errorDescription":"http-error.500"}""", await Body(thrown));
        Assert.Equal("""{"code":404,"error":"not_found","errorDescription":"http-error.404"}""", await Body(missing));
    }

    [Fact]
    public async Task UseHttpErrorResponses_WhenAWriterIsRegisteredAfterAddExceptionHandling_UsesIt()
    {
        using IHost host = await StartErrorHost(
            services => services.AddScoped<IHttpErrorResponseWriter, SilentResponseWriter>(),
            endpoints => endpoints.MapGet("/throw", _ => throw new InvalidOperationException("Boom."))
        );

        using HttpResponseMessage response = await Get(host, "/throw");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Empty(await Body(response));
    }

    [Fact]
    public async Task UseHttpErrorResponses_WhenAnApplicationHandlerIsRegisteredLast_NeverRunsIt()
    {
        using IHost host = await StartErrorHost(
            services => services.AddExceptionHandler<ClaimingExceptionHandler>(),
            endpoints => endpoints.MapGet("/throw", _ => throw new InvalidOperationException("Boom."))
        );

        using HttpResponseMessage response = await Get(host, "/throw");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
    }

    [Fact]
    public async Task UseHttpErrorResponses_WhenTheRequestIsAborted_LeavesItToTheFrameworkWithoutLogging()
    {
        RecordingLogger<UnhandledExceptionHandler> logger = new();
        TaskCompletionSource<int> finished = new(TaskCreationOptions.RunContinuationsAsynchronously);

        using IHost host = await StartHost(
            services =>
            {
                services.AddSingleton<ILogger<UnhandledExceptionHandler>>(logger);
                services.AddRouting().AddHttpErrorResponseWriter().AddExceptionHandling();
            },
            app =>
            {
                app.Use(async (context, next) =>
                {
                    await next(context);

                    finished.SetResult(context.Response.StatusCode);
                });

                app.UseHttpErrorResponses();
                app.Run(context =>
                {
                    context.Abort();

                    throw new OperationCanceledException(context.RequestAborted);
                });
            }
        );

        await Record.ExceptionAsync(() => host.GetTestClient().GetAsync("/", TestContext.Current.CancellationToken));

        Assert.Equal(StatusCodes.Status499ClientClosedRequest, await finished.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        Assert.Empty(logger.Entries);
    }

    private static IConfiguration Configuration(params (string Key, string Value)[] values)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(values.Select(value => new KeyValuePair<string, string?>(value.Key, value.Value)))
            .Build();
    }

    private static CorsPolicy Policy(IServiceCollection services)
    {
        using ServiceProvider provider = services.BuildServiceProvider();

        return provider.GetRequiredService<IOptions<CorsOptions>>().Value.GetPolicy("web")!;
    }

    private static ForwardedHeadersOptions ForwardingOptions(IServiceCollection services)
    {
        using ServiceProvider provider = services.BuildServiceProvider();

        return provider.GetRequiredService<IOptions<ForwardedHeadersOptions>>().Value;
    }

    private static Task<IHost> StartErrorHost(
        Action<IServiceCollection> configureServices,
        Action<IEndpointRouteBuilder> mapEndpoints,
        bool configureBeforeExceptionHandling = false
    )
    {
        return StartHost(
            services =>
            {
                services.AddRouting();

                if (configureBeforeExceptionHandling)
                {
                    configureServices(services);
                }

                services.AddHttpErrorResponseWriter().AddExceptionHandling();

                if (!configureBeforeExceptionHandling)
                {
                    configureServices(services);
                }
            },
            app =>
            {
                app.UseHttpErrorResponses();
                app.UseRouting();
                app.UseEndpoints(mapEndpoints);
            }
        );
    }

    private static async Task<IHost> StartHost(Action<IServiceCollection> configureServices, Action<IApplicationBuilder> configureApp)
    {
        return await new HostBuilder()
            .ConfigureLogging(logging => logging.ClearProviders())
            .UseDefaultServiceProvider(options =>
            {
                options.ValidateScopes = true;
                options.ValidateOnBuild = true;
            })
            .ConfigureWebHost(webHost => webHost
                .UseTestServer()
                .ConfigureServices(configureServices)
                .Configure(configureApp))
            .StartAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<HttpResponseMessage> Get(IHost host, string path)
    {
        return await host.GetTestClient().GetAsync(path, TestContext.Current.CancellationToken);
    }

    private static async Task<string> Body(HttpResponseMessage response)
    {
        return await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }
}
