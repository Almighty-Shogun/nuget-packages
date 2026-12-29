using AlmightyShogun.AspNet.Localization;
using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class CustomValidationRuleAdapterTests
{
    [Fact]
    public async Task ValidateAsync_WhenTheRuleFails_ReportsItsKeyAndParameters()
    {
        CustomRuleLog log = new();

        IReadOnlyDictionary<string, string?> errors = await RuleHarness.ErrorsAsync(
            new CustomRuleRequest { Email = "taken" },
            services => services.AddSingleton(log)
        );

        Assert.Equal("validation.unique(taken)", errors["email"]);
    }

    [Fact]
    public async Task ValidateAsync_WhenTheRuleIsNotRegistered_CreatesItWithItsDependenciesAndDisposesIt()
    {
        CustomRuleLog log = new();

        IReadOnlyDictionary<string, string?> errors = await RuleHarness.ErrorsAsync(
            new CustomRuleRequest { Email = "free" },
            services => services.AddSingleton(log)
        );

        Assert.Empty(errors);
        Assert.Equal(["created", "validated free", "disposed", "disposed async"], log.Entries);
    }

    [Fact]
    public async Task ValidateAsync_WhenTheRuleIsRegistered_UsesTheRegisteredInstanceAndLeavesItsDisposalToTheContainer()
    {
        CustomRuleLog log = new();
        CustomRuleUniqueRule rule = new(log);

        await using ServiceProvider provider = new ServiceCollection()
            .AddSingleton<IMessageResolver, EchoMessageResolver>()
            .AddSingleton(log)
            .AddSingleton(rule)
            .AddAspNetValidation([])
            .BuildServiceProvider();

        for (var i = 0; i < 2; i++)
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();

            await scope.ServiceProvider
                .GetRequiredService<RequestValidator>()
                .ValidateAsync(new CustomRuleRequest { Email = "free" }, TestContext.Current.CancellationToken);
        }

        Assert.Equal(["created", "validated free", "disposed async", "validated free", "disposed async"], log.Entries);
    }

    [Fact]
    public async Task ValidateAsync_WhenGivenACancellationToken_PassesItToTheRule()
    {
        CustomRuleLog log = new();
        using CancellationTokenSource source = new();

        await using ServiceProvider provider = new ServiceCollection()
            .AddSingleton<IMessageResolver, EchoMessageResolver>()
            .AddSingleton(log)
            .AddAspNetValidation([])
            .BuildServiceProvider();
        await using AsyncServiceScope scope = provider.CreateAsyncScope();

        RequestValidator validator = scope.ServiceProvider.GetRequiredService<RequestValidator>();

        await validator.ValidateAsync(new CustomRuleRequest { Email = "free" }, source.Token);

        Assert.Equal(source.Token, log.LastToken);
    }

    [Theory]
    [InlineData("admin", "validation.alias(admin)")]
    [InlineData("reserved", "validation.reserved")]
    [InlineData("free", null)]
    public async Task ValidateAsync_WhenADomainAttributeAndAContravariantRuleShareAProperty_RunsBoth(string alias, string? error)
    {
        CustomRuleLog log = new();

        IReadOnlyDictionary<string, string?> errors = await RuleHarness.ErrorsAsync(
            new CustomRuleRequest { Alias = alias },
            services => services.AddSingleton(log)
        );

        Assert.Equal(error, errors.GetValueOrDefault("alias"));
    }

    [Fact]
    public async Task ValidateAsync_WhenTheAttributeRuleDoesNotImplementTheInterfaceForItsProperty_ThrowsOnTheFirstValidation()
    {
        InvalidOperationException exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => RuleHarness.ErrorsAsync(new CustomRuleWrongTypeRequest())
        );

        Assert.Contains(nameof(CustomRuleUniqueRule), exception.Message);
        Assert.Contains("ICustomValidationRule<CustomRuleWrongTypeRequest, String>", exception.Message);
    }

    [Theory]
    [InlineData("taken@example.com", "validation.unique", "fluent taken@example.com")]
    [InlineData("not-an-email", "validation.email", null)]
    [InlineData(null, "validation.required", null)]
    [InlineData("a@b.c", null, "fluent a@b.c")]
    public async Task CustomRule_WhenChainedInAValidator_RunsAfterTheEarlierRulesPass(string? email, string? error, string? logEntry)
    {
        CustomRuleLog log = new();

        IReadOnlyDictionary<string, string?> errors = await RuleHarness.ErrorsAsync(
            new CustomRuleFluentRequest { Email = email },
            services => services.AddSingleton(log),
            typeof(CustomRuleFluentRequestValidator)
        );

        Assert.Equal(error, errors.GetValueOrDefault("email"));
        Assert.Equal(logEntry is null ? [] : [logEntry], log.Entries);
    }
}
