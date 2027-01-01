using System.Net;
using Microsoft.AspNetCore.Http;
using AlmightyShogun.AspNet.Core;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Time.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.AspNet.MaintenanceMode.Tests;

public sealed class MaintenanceModeExtensionsTests
{
    [Fact]
    public void AddMaintenanceMode_WhenNoTimeProviderIsRegistered_RegistersTheSystemTimeProvider()
    {
        using ServiceProvider provider = new ServiceCollection().AddMaintenanceMode(Configuration()).BuildServiceProvider();

        Assert.Same(TimeProvider.System, provider.GetRequiredService<TimeProvider>());
    }

    [Fact]
    public void AddMaintenanceMode_WhenATimeProviderIsRegistered_KeepsIt()
    {
        FakeTimeProvider timeProvider = new();
        ServiceCollection services = new();

        services.AddSingleton<TimeProvider>(timeProvider);
        services.AddMaintenanceMode(Configuration());

        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.Same(timeProvider, provider.GetRequiredService<TimeProvider>());
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(TimeProvider));
    }

    [Fact]
    public void AddMaintenanceMode_WhenNoResponseWriterIsRegistered_RegistersTheDefaultWriter()
    {
        using ServiceProvider provider = new ServiceCollection().AddMaintenanceMode(Configuration()).BuildServiceProvider();

        Assert.Equal("HttpErrorResponseWriter", provider.GetRequiredService<IHttpErrorResponseWriter>().GetType().Name);
    }

    [Fact]
    public void AddMaintenanceMode_WhenAResponseWriterIsRegistered_KeepsIt()
    {
        ServiceCollection services = new();

        services.AddSingleton<IHttpErrorResponseWriter, SilentResponseWriter>();
        services.AddMaintenanceMode(Configuration());

        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.IsType<SilentResponseWriter>(provider.GetRequiredService<IHttpErrorResponseWriter>());
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IHttpErrorResponseWriter));
    }

    [Fact]
    public void AddMaintenanceMode_WhenResolved_ServesOneServiceInstanceForBothTypes()
    {
        ServiceCollection services = new();

        services.AddSingleton<IWebHostEnvironment>(new TestWebHostEnvironment(Path.GetTempPath()));
        services.AddLogging();
        services.AddMaintenanceMode(Configuration());

        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.Same(provider.GetRequiredService<MaintenanceService>(), provider.GetRequiredService<IMaintenanceService>());
    }

    [Fact]
    public void AddMaintenanceMode_WhenTheMaintenanceSectionIsSet_BindsTheOptions()
    {
        IConfiguration configuration = Configuration(
            ("Maintenance:DefaultMessage", "Back soon"),
            ("Maintenance:RedirectBlockedRequests", "false"),
            ("Maintenance:MaintenancePath", "/status"),
            ("Maintenance:AllowedIpAddresses:0", "10.0.0.1"),
            ("Maintenance:AllowedPathPrefixes:0", "/api"),
            ("Maintenance:AllowedPaths:0", "/health")
        );

        using ServiceProvider provider = new ServiceCollection().AddMaintenanceMode(configuration).BuildServiceProvider();

        MaintenanceOptions options = provider.GetRequiredService<IOptions<MaintenanceOptions>>().Value;

        Assert.Equal("Back soon", options.DefaultMessage);
        Assert.False(options.RedirectBlockedRequests);
        Assert.Equal("/status", options.MaintenancePath);
        Assert.Equal(["10.0.0.1"], options.AllowedIpAddresses);
        Assert.Equal(["/api"], options.AllowedPathPrefixes);
        Assert.Equal(["/health"], options.AllowedPaths);
    }

    [Theory]
    [InlineData("Maintenance:AllowedIpAddresses:0", "10.1")]
    [InlineData("Maintenance:AllowedIpAddresses:0", "192.168.1")]
    [InlineData("Maintenance:AllowedIpAddresses:0", "10.0.0.0/8")]
    [InlineData("Maintenance:AllowedIpAddresses:0", "not-an-address")]
    [InlineData("Maintenance:AllowedIpAddresses:0", "fe80::1%no-such-interface")]
    [InlineData("Maintenance:AllowedPathPrefixes:0", "/")]
    [InlineData("Maintenance:MaintenancePath", "/main tenance")]
    [InlineData("Maintenance:MaintenancePath", "/maintenance?x=1")]
    public async Task AddMaintenanceMode_WhenTheConfigurationIsInvalid_FailsStartup(string key, string value)
    {
        using IHost host = new HostBuilder()
            .ConfigureServices(services => services.AddMaintenanceMode(Configuration((key, value))))
            .Build();

        await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AddMaintenanceMode_WhenTheConfigurationIsValid_Starts()
    {
        IConfiguration configuration = Configuration(
            ("Maintenance:AllowedIpAddresses:0", "10.0.0.1"),
            ("Maintenance:AllowedIpAddresses:1", "fe80::1%3"),
            ("Maintenance:AllowedPathPrefixes:0", "/api")
        );
        using IHost host = new HostBuilder().ConfigureServices(services => services.AddMaintenanceMode(configuration)).Build();

        await host.StartAsync(TestContext.Current.CancellationToken);
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task UseMaintenanceMode_WhenOnlyAddMaintenanceModeIsCalled_BlocksRequestsDuringMaintenance()
    {
        using TestDirectory directory = new();
        using IHost host = await StartHostAsync(directory.Path);
        HttpClient client = host.GetTestClient();

        HttpResponseMessage open = await client.GetAsync("/orders", TestContext.Current.CancellationToken);

        await host.Services.GetRequiredService<IMaintenanceService>().EnableAsync(new MaintenanceRequest { Message = "Upgrading" });

        HttpResponseMessage blocked = await client.GetAsync("/orders", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, open.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, blocked.StatusCode);
        Assert.Contains("Upgrading", await blocked.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.True(File.Exists(directory.StateFilePath));
    }

    private static async Task<IHost> StartHostAsync(string contentRoot)
    {
        IHost host = new HostBuilder()
            .UseContentRoot(contentRoot)
            .UseDefaultServiceProvider(options =>
            {
                options.ValidateScopes = true;
                options.ValidateOnBuild = true;
            })
            .ConfigureWebHost(webHost => webHost
                .UseTestServer()
                .ConfigureServices((context, services) => services.AddMaintenanceMode(context.Configuration))
                .Configure(app => app.UseMaintenanceMode().Run(context => context.Response.WriteAsync("open"))))
            .Build();

        await host.StartAsync(TestContext.Current.CancellationToken);

        return host;
    }

    private static IConfiguration Configuration(params (string Key, string Value)[] values) => new ConfigurationBuilder()
        .AddInMemoryCollection(values.Select(value => new KeyValuePair<string, string?>(value.Key, value.Value)))
        .Build();
}
