using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;
using Microsoft.AspNetCore.TestHost;
using AlmightyShogun.AspNet.Core;
using Microsoft.Extensions.Configuration;
using AlmightyShogun.AspNet.Localization;
using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

// A TestServer host with the documented pipeline: UseAspNetValidation before routing, controllers and minimal API endpoints.
// Scopes and the service graph are validated, so a singleton that captures a scoped service fails the test.
public sealed class TestApi : IAsyncDisposable
{
    public IServiceProvider Services => _host.Services;

    private readonly IHost _host;

    private TestApi(IHost host)
    {
        _host = host;
    }

    public static async Task<TestApi> StartAsync(TestApiOptions options)
    {
        IHost host = new HostBuilder()
            .UseDefaultServiceProvider(serviceProviderOptions =>
            {
                serviceProviderOptions.ValidateScopes = true;
                serviceProviderOptions.ValidateOnBuild = true;
            })
            .ConfigureWebHost(webHost =>
            {
                webHost.UseTestServer();

                if (options.ContentRoot is not null)
                {
                    webHost.UseContentRoot(options.ContentRoot);
                }

                webHost
                    .ConfigureServices(services => AddServices(services, options))
                    .Configure(app => Configure(app, options));
            })
            .Build();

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

    public Task<HttpResponseMessage> PostAsync(string url, string? body, string? contentType = "application/json")
    {
        HttpRequestMessage request = new(HttpMethod.Post, url);

        if (body is not null)
        {
            request.Content = new ByteArrayContent(Encoding.UTF8.GetBytes(body));

            if (contentType is not null)
            {
                request.Content.Headers.TryAddWithoutValidation("Content-Type", contentType);
            }
        }

        return SendAsync(request);
    }

    public Task<HttpResponseMessage> GetAsync(string url) => SendAsync(new HttpRequestMessage(HttpMethod.Get, url));

    public async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request)
    {
        using (request)
        {
            return await _host.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _host.StopAsync();

        _host.Dispose();
    }

    private static void AddServices(IServiceCollection services, TestApiOptions options)
    {
        services.AddRouting();

        if (options.ScopedMessageResolver)
        {
            services.AddScoped<IMessageResolver, EchoMessageResolver>();
        }
        else if (options.UseMessageLocalization)
        {
            services.AddMessageLocalization(new ConfigurationBuilder().Build());
        }
        else
        {
            services.AddSingleton<IMessageResolver, EchoMessageResolver>();
        }

        if (options.UseHttpErrorResponses)
        {
            services.AddHttpErrorResponseWriter();
        }

        options.ConfigureServicesBeforeValidation?.Invoke(services);

        services.AddAspNetValidation([new FakeAssembly(options.Validators)]);

        if (options.Controllers)
        {
            services.AddControllers().AddApplicationPart(typeof(TestApi).Assembly);
        }

        options.ConfigureServices?.Invoke(services);
    }

    private static void Configure(IApplicationBuilder app, TestApiOptions options)
    {
        if (options.MaxRequestBodySize is { } limit)
        {
            app.Use((context, next) =>
            {
                PipelineBodySizeLimit.Apply(context, limit);

                return next(context);
            });
        }

        if (options.UseHttpErrorResponses)
        {
            app.UseHttpErrorResponses();
        }

        if (options.UseAspNetValidation)
        {
            app.UseAspNetValidation();
        }

        app.UseRouting();
        app.UseEndpoints(endpoints =>
        {
            if (options.Controllers)
            {
                endpoints.MapControllers();
            }

            options.MapEndpoints?.Invoke(endpoints);
        });
    }
}
