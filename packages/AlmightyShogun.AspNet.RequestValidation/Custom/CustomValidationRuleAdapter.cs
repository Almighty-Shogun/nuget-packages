using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Adapts a custom validation rule to the property validation pipeline.
/// </summary>
///
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TProperty">The property type.</typeparam>
///
/// <remarks>
/// Rules are resolved from dependency injection or activated when unregistered.
/// Manually activated rules are disposed after validation, while registered
/// instances remain managed by the container.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal class CustomValidationRuleAdapter<TRequest, TProperty> : IPropertyValidationRule<TRequest, TProperty> where TRequest : class
{
    /// <summary>
    /// The custom rule type resolved during validation.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly Type _ruleType;

    /// <summary>
    /// Initializes an adapter for the specified custom rule type.
    /// </summary>
    ///
    /// <param name="ruleType">The custom validation rule type.</param>
    ///
    /// <exception cref="InvalidOperationException">
    /// <paramref name="ruleType"/> does not implement
    /// <see cref="ICustomValidationRule{TRequest, TProperty}"/>.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public CustomValidationRuleAdapter(Type ruleType)
    {
        if (!typeof(ICustomValidationRule<TRequest, TProperty>).IsAssignableFrom(ruleType))
        {
            throw new InvalidOperationException(
                $"The custom validation rule '{ruleType.Name}' does not implement "
                + $"ICustomValidationRule<{typeof(TRequest).Name}, {typeof(TProperty).Name}>."
            );
        }

        _ruleType = ruleType;
    }

    /// <inheritdoc />
    ///
    /// <exception cref="InvalidOperationException">
    /// The custom rule is unregistered and cannot be activated using
    /// <paramref name="serviceProvider"/>.
    /// </exception>
    public async ValueTask<ValidationRuleResult> ValidateAsync(
        TRequest request,
        TProperty? value,
        string field,
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken = default
    )
    {
        object? registeredRule = serviceProvider.GetService(_ruleType);

        if (registeredRule is not null)
        {
            return await ((ICustomValidationRule<TRequest, TProperty>)registeredRule).ValidateAsync(request, value, cancellationToken);
        }

        object rule = ActivatorUtilities.CreateInstance(serviceProvider, _ruleType);

        try
        {
            return await ((ICustomValidationRule<TRequest, TProperty>)rule)
                .ValidateAsync(request, value, cancellationToken);
        }
        finally
        {
            switch (rule)
            {
                case IAsyncDisposable asyncDisposable:
                    await asyncDisposable.DisposeAsync();
                    break;
                case IDisposable disposable:
                    disposable.Dispose();
                    break;
            }
        }
    }
}

/// <summary>
/// Adapts a custom validation rule specified through a generic type argument.
/// </summary>
///
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TProperty">The property type.</typeparam>
/// <typeparam name="TRule">The custom validation rule type.</typeparam>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class CustomValidationRuleAdapter<TRequest, TProperty, TRule>
    : CustomValidationRuleAdapter<TRequest, TProperty> where TRequest : class where TRule : class
{
    /// <summary>
    /// Initializes an adapter for the specified generic rule type.
    /// </summary>
    ///
    /// <exception cref="InvalidOperationException">
    /// The <typeparamref name="TRule"/> does not implement
    /// <see cref="ICustomValidationRule{TRequest, TProperty}"/>.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public CustomValidationRuleAdapter() : base(typeof(TRule)) { }
}
