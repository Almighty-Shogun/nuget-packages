using System.Net.Http.Headers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Time.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.AspNet.Localization.Tests;

public sealed class LocalizationExtensionsTests
{
    [Fact]
    public void AddMessageLocalization_WhenCalled_RegistersTheLocalizationServicesAsSingletons()
    {
        ServiceCollection services = new();

        IServiceCollection returned = services.AddMessageLocalization(Configuration());

        Assert.Same(services, returned);
        Assert.Equal(typeof(LanguageProvider), Registration<ILanguageProvider>(services).ImplementationType);
        Assert.Equal(typeof(JsonMessageResolver), Registration<IMessageResolver>(services).ImplementationType);
        Assert.Equal(typeof(JsonMessageProvider), Registration<IMessageProvider>(services).ImplementationType);
        Assert.Same(TimeProvider.System, Registration<TimeProvider>(services).ImplementationInstance);
        Assert.Equal(ServiceLifetime.Singleton, Registration<IHttpContextAccessor>(services).Lifetime);
    }

    [Fact]
    public void AddMessageLocalization_WhenALanguageProviderOrResolverIsRegistered_KeepsIt()
    {
        ServiceCollection services = new();

        services.AddScoped<ILanguageProvider>(_ => new FixedLanguageProvider("nl"));
        services.AddSingleton<IMessageResolver, FixedMessageResolver>();
        services.AddMessageLocalization(Configuration());

        using ServiceProvider provider = services.AddLogging().BuildServiceProvider();
        using IServiceScope scope = provider.CreateScope();

        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(ILanguageProvider));
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IMessageResolver));
        Assert.IsType<FixedLanguageProvider>(scope.ServiceProvider.GetRequiredService<ILanguageProvider>());
        Assert.IsType<FixedMessageResolver>(provider.GetRequiredService<IMessageResolver>());
    }

    [Fact]
    public void AddMessageLocalization_WhenATimeProviderIsRegistered_KeepsIt()
    {
        ServiceCollection services = new();
        FakeTimeProvider timeProvider = new();

        services.AddSingleton<TimeProvider>(timeProvider);
        services.AddMessageLocalization(Configuration());

        Assert.Same(timeProvider, Registration<TimeProvider>(services).ImplementationInstance);
    }

    [Fact]
    public void AddMessageLocalization_WhenCalledTwice_RegistersEachServiceOnce()
    {
        ServiceCollection services = new();

        services.AddMessageLocalization(Configuration());
        services.AddMessageLocalization(Configuration());

        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(TimeProvider));
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IMessageProvider));
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(ILanguageProvider));
        Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IMessageResolver));
    }

    [Fact]
    public void AddMessageLocalization_WhenTheLocalizationSectionIsSet_BindsIt()
    {
        IConfiguration configuration = Configuration(("Localization:DefaultLanguage", "nl-BE"), ("Localization:AutomaticReload", "true"));

        using ServiceProvider provider = new ServiceCollection().AddMessageLocalization(configuration).BuildServiceProvider();

        LocalizationOptions options = provider.GetRequiredService<IOptions<LocalizationOptions>>().Value;

        Assert.Equal(("nl-BE", true), (options.DefaultLanguage, options.AutomaticReload));
    }

    [Fact]
    public void AddMessageLocalization_WhenTheLocalizationSectionIsMissing_UsesTheDefaults()
    {
        IConfiguration configuration = Configuration(("Other:DefaultLanguage", "nl"));

        using ServiceProvider provider = new ServiceCollection().AddMessageLocalization(configuration).BuildServiceProvider();

        LocalizationOptions options = provider.GetRequiredService<IOptions<LocalizationOptions>>().Value;

        Assert.Equal(("en", false), (options.DefaultLanguage, options.AutomaticReload));
    }

    [Theory]
    [InlineData("", "DefaultLanguage is required.")]
    [InlineData("english", "DefaultLanguage must be a language tag such as 'en' or 'nl-BE'.")]
    [InlineData("../en", "DefaultLanguage must be a language tag such as 'en' or 'nl-BE'.")]
    [InlineData("en_US", "DefaultLanguage must be a language tag such as 'en' or 'nl-BE'.")]
    public void AddMessageLocalization_WhenTheDefaultLanguageIsInvalid_FailsValidation(string defaultLanguage, string expectedMessage)
    {
        IConfiguration configuration = Configuration(("Localization:DefaultLanguage", defaultLanguage));

        using ServiceProvider provider = new ServiceCollection().AddMessageLocalization(configuration).BuildServiceProvider();

        var exception = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<LocalizationOptions>>().Value);

        Assert.Contains(expectedMessage, exception.Message);
    }

    [Fact]
    public async Task AddMessageLocalization_WhenTheDefaultLanguageIsInvalid_FailsAtStartup()
    {
        await using ServiceProvider provider = new ServiceCollection()
            .AddMessageLocalization(Configuration(("Localization:DefaultLanguage", "english")))
            .BuildServiceProvider();

        var validator = provider.GetRequiredService<IAsyncStartupValidator>();

        var exception = await Assert.ThrowsAsync<OptionsValidationException>(
            async () => await validator.ValidateAsync(TestContext.Current.CancellationToken)
        );

        Assert.Equal(typeof(LocalizationOptions), exception.OptionsType);
    }

    [Fact]
    public async Task AddMessageLocalization_WhenARequestIsServed_ResolvesMessagesInTheNegotiatedLanguage()
    {
        using MessageDirectory directory = new();

        directory.Write("en", "app.json", """{ "greeting": "Hello {0}" }""");
        directory.Write("nl", "app.json", """{ "greeting": "Hallo {0}" }""");

        using IHost host = await StartHost(directory, app => app.Run(async context =>
        {
            var resolver = context.RequestServices.GetRequiredService<IMessageResolver>();

            await context.Response.WriteAsync(resolver.Resolve("app.greeting", ["Ann"]));
        }));

        Assert.Equal("Hallo Ann", await GetBody(host, "fr-FR;q=0.5, nl-BE"));
        Assert.Equal("Hello Ann", await GetBody(host, "de"));
        Assert.Equal("Hello Ann", await GetBody(host, null));
    }

    [Fact]
    public void UseMessageLocalization_WhenCalled_ReturnsTheSameBuilder()
    {
        using ServiceProvider provider = new ServiceCollection().BuildServiceProvider();

        ApplicationBuilder builder = new(provider);

        Assert.Same(builder, builder.UseMessageLocalization());
    }

    [Theory]
    [InlineData("nl-BE, en;q=0.5", "nl")]
    [InlineData("fr, nl;q=0.5", "nl")]
    [InlineData("fr", "en")]
    [InlineData(null, "en")]
    public async Task UseMessageLocalization_WhenAResponseStarts_SetsContentLanguageToTheResolvedLanguage(string? language, string expected)
    {
        using MessageDirectory directory = new();

        directory.Write("nl", "app.json", """{ "greeting": "Hallo" }""");

        using IHost host = await StartHost(directory, app => app.Run(context => context.Response.WriteAsync("body")));

        using HttpResponseMessage response = await Send(host, language);

        Assert.Equal([expected], response.Content.Headers.ContentLanguage);
    }

    [Fact]
    public async Task UseMessageLocalization_WhenTheResponseHasNoBody_StillSetsContentLanguage()
    {
        using MessageDirectory directory = new();

        directory.Write("nl", "app.json", """{ "greeting": "Hallo" }""");

        using IHost host = await StartHost(directory, app => app.Run(context =>
        {
            context.Response.StatusCode = StatusCodes.Status204NoContent;

            return Task.CompletedTask;
        }));

        using HttpResponseMessage response = await Send(host, "nl");

        Assert.Equal(["nl"], response.Content.Headers.ContentLanguage);
    }

    [Fact]
    public async Task UseMessageLocalization_WhenTheApplicationSetsContentLanguage_KeepsIt()
    {
        using MessageDirectory directory = new();

        directory.Write("nl", "app.json", """{ "greeting": "Hallo" }""");

        using IHost host = await StartHost(directory, app => app.Run(async context =>
        {
            context.Response.TrySetContentLanguage("de");

            await context.Response.WriteAsync("body");
        }));

        using HttpResponseMessage response = await Send(host, "nl");

        Assert.Equal(["de"], response.Content.Headers.ContentLanguage);
    }

    [Fact]
    public async Task UseMessageLocalization_WhenTheLanguageIsResolved_ResolvesItAfterTheEndpointRan()
    {
        using MessageDirectory directory = new();

        directory.Write("en", "app.json", """{ "greeting": "Hello" }""");

        using IHost host = await StartHost(directory, app => app.Run(async context =>
        {
            // Messages for "nl" appear only while the endpoint runs; the header must reflect them.
            directory.Write("nl", "app.json", """{ "greeting": "Hallo" }""");

            await context.Response.WriteAsync("body");
        }));

        using HttpResponseMessage response = await Send(host, "nl");

        Assert.Equal(["nl"], response.Content.Headers.ContentLanguage);
    }

    private static async Task<IHost> StartHost(MessageDirectory directory, Action<IApplicationBuilder> endpoint)
    {
        return await new HostBuilder()
            .ConfigureWebHost(webHost => webHost
                .UseTestServer()
                .UseContentRoot(directory.Root)
                .ConfigureServices((context, services) => services.AddMessageLocalization(context.Configuration))
                .Configure(app =>
                {
                    app.UseMessageLocalization();

                    endpoint(app);
                }))
            .StartAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<HttpResponseMessage> Send(IHost host, string? acceptLanguage)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, "/");

        if (acceptLanguage is not null)
        {
            request.Headers.TryAddWithoutValidation("Accept-Language", acceptLanguage);
        }

        HttpResponseMessage response = await host.GetTestClient().SendAsync(request, TestContext.Current.CancellationToken);

        response.EnsureSuccessStatusCode();

        return response;
    }

    private static async Task<string> GetBody(IHost host, string? acceptLanguage)
    {
        using HttpResponseMessage response = await Send(host, acceptLanguage);

        return await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }

    private static ServiceDescriptor Registration<TService>(IServiceCollection services)
    {
        ServiceDescriptor descriptor = Assert.Single(services, descriptor => descriptor.ServiceType == typeof(TService));

        Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime);

        return descriptor;
    }

    private static IConfiguration Configuration(params (string Key, string Value)[] values)
    {
        return new ConfigurationBuilder()
            .AddInMemoryCollection(values.Select(value => new KeyValuePair<string, string?>(value.Key, value.Value)))
            .Build();
    }
}
