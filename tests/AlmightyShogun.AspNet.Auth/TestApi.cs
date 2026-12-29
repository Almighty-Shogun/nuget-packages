using System.Net.Http.Headers;
using AlmightyShogun.AspNet.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;
using Microsoft.AspNetCore.TestHost;
using AlmightyShogun.AspNet.Localization;
using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.AspNet.Auth.Tests;

// A TestServer host that validates scopes and the service graph, so a singleton that captures a scoped service fails the test.
public sealed class TestApi : IAsyncDisposable
{
    public IServiceProvider Services => _host.Services;

    private readonly IHost _host;

    private TestApi(IHost host)
    {
        _host = host;
    }

    // The documented pipeline: error responses, routing, authentication and authorization, each called by the application.
    public static Task<TestApi> StartAsync(
        Action<IServiceCollection> addAuth,
        Action<IEndpointRouteBuilder> mapEndpoints,
        bool useHttpErrorResponses = true
    )
    {
        IHost host = new HostBuilder()
            .UseDefaultServiceProvider(ValidateServices)
            .ConfigureWebHost(webHost => webHost
                .UseTestServer()
                .ConfigureServices(services => AddServices(services, addAuth))
                .Configure(app =>
                {
                    if (useHttpErrorResponses)
                    {
                        app.UseHttpErrorResponses();
                    }

                    app.UseRouting().UseAuthentication().UseAuthorization().UseEndpoints(mapEndpoints);
                }))
            .Build();

        return StartAsync(host);
    }

    // A minimal-hosting application that calls only UseHttpErrorResponses; WebApplication adds authentication and authorization itself.
    public static Task<TestApi> StartWebApplicationAsync(Action<IServiceCollection> addAuth, Action<IEndpointRouteBuilder> mapEndpoints)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();

        builder.WebHost.UseTestServer();
        builder.Host.UseDefaultServiceProvider(ValidateServices);

        AddServices(builder.Services, addAuth);

        WebApplication app = builder.Build();

        app.UseHttpErrorResponses();
        mapEndpoints(app);

        return StartAsync(app);
    }

    public async Task<HttpResponseMessage> GetAsync(string url, string? token = null)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, url);

        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await _host.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        await _host.StopAsync();

        _host.Dispose();
    }

    private static async Task<TestApi> StartAsync(IHost host)
    {
        try
        {
            await host.StartAsync(TestContext.Current.CancellationToken);
        }
        catch
        {
            host.Dispose();

            throw;
        }

        return new TestApi(host);
    }

    private static void AddServices(IServiceCollection services, Action<IServiceCollection> addAuth)
    {
        services
            .AddRouting()
            .AddSingleton<IMessageResolver, KeyMessageResolver>()
            .AddHttpErrorResponseWriter();

        addAuth(services);
    }

    private static void ValidateServices(ServiceProviderOptions options)
    {
        options.ValidateScopes = true;
        options.ValidateOnBuild = true;
    }
}
