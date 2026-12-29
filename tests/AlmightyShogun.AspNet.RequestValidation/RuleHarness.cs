using System.Linq.Expressions;
using AlmightyShogun.AspNet.Localization;
using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

// Runs rules the way a request does, and returns the failures as "field -> resolved description" through EchoMessageResolver.
public static class RuleHarness
{
    // Validates one fluent rule chain on one property: the chain is merged and ordered as a validator's would be.
    public static async Task<string?> ErrorAsync<TRequest, TProperty>(
        TRequest request,
        Expression<Func<TRequest, TProperty>> property,
        Action<RuleBuilder<TRequest, TProperty>> rules,
        Action<IServiceCollection>? services = null
    ) where TRequest : class
    {
        PropertyRule<TRequest, TProperty> propertyRule = new(property);

        rules(new RuleBuilder<TRequest, TProperty>(propertyRule));

        await using ServiceProvider provider = CreateProvider(services);
        await using AsyncServiceScope scope = provider.CreateAsyncScope();

        ValidationBag errors = new();

        foreach (IRequestValidationRule<TRequest> rule in ValidationRuleMerger.Merge<TRequest>([propertyRule]))
        {
            await rule.ValidateAsync(request, errors, scope.ServiceProvider, TestContext.Current.CancellationToken);
        }

        return Describe(errors).Values.SingleOrDefault();
    }

    // Validates a whole request through the registered RequestValidator: its attribute rules plus the given validators.
    public static Task<IReadOnlyDictionary<string, string?>> ErrorsAsync<TRequest>(TRequest request, params Type[] validatorTypes)
        where TRequest : class
        => ErrorsAsync(request, _ => { }, validatorTypes);

    public static async Task<IReadOnlyDictionary<string, string?>> ErrorsAsync<TRequest>(
        TRequest request,
        Action<IServiceCollection> services,
        params Type[] validatorTypes
    ) where TRequest : class
    {
        await using ServiceProvider provider = CreateProvider(services, validatorTypes);
        await using AsyncServiceScope scope = provider.CreateAsyncScope();

        ValidationBag errors = await scope.ServiceProvider
            .GetRequiredService<RequestValidator>()
            .ValidateAsync(request, TestContext.Current.CancellationToken);

        return Describe(errors);
    }

    // The error of one field of a whole request, or null when that field passed.
    public static async Task<string?> FieldErrorAsync<TRequest>(TRequest request, string field, params Type[] validatorTypes)
        where TRequest : class
        => (await ErrorsAsync(request, validatorTypes)).GetValueOrDefault(field);

    private static ServiceProvider CreateProvider(Action<IServiceCollection>? configure, params Type[] validatorTypes)
    {
        ServiceCollection services = new();

        services
            .AddSingleton<IMessageResolver, EchoMessageResolver>()
            .AddAspNetValidation([new FakeAssembly(validatorTypes)]);

        configure?.Invoke(services);

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    private static IReadOnlyDictionary<string, string?> Describe(ValidationBag errors) => errors
        .ToErrorDictionary(new EchoMessageResolver())
        .ToDictionary(error => error.Key, error => error.Value.ErrorDescription);
}
