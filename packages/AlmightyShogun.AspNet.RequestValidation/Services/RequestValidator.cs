using System.Reflection;
using System.Linq.Expressions;
using System.Collections.Concurrent;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Validates requests using cached attribute-based and fluent validation rules.
/// </summary>
/// <param name="serviceProvider">The service provider used to resolve rule dependencies.</param>
/// <param name="ruleCache">The cache of validation rules by request type.</param>
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class RequestValidator(IServiceProvider serviceProvider, ValidationRuleCache ruleCache)
{
    /// <summary>
    /// Represents a compiled validation delegate for a specific request type.
    /// </summary>
    /// <param name="validator">The validator instance.</param>
    /// <param name="request">The request object to validate.</param>
    /// <param name="cancellationToken">The cancellation token for validation.</param>
    /// <returns>A task containing the collected validation errors.</returns>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private delegate Task<ValidationBag> TypedValidator(
        RequestValidator validator,
        object request,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// The shared cache of compiled validation delegates by request type.
    /// </summary>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static readonly ConcurrentDictionary<Type, TypedValidator> _typedValidators = new();

    /// <summary>
    /// Validates a request against the rules registered for its runtime type.
    /// </summary>
    /// <param name="request">The request object to validate.</param>
    /// <param name="cancellationToken">The cancellation token for validation.</param>
    /// <returns>
    /// A task containing the validation errors, or an empty bag if validation succeeds,
    /// the request is null or no rules apply.
    /// </returns>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public Task<ValidationBag> ValidateAsync(object? request, CancellationToken cancellationToken = default)
    {
        if (request is null || !ruleCache.HasRules(request.GetType()))
            return Task.FromResult(new ValidationBag());

        return _typedValidators.GetOrAdd(request.GetType(), CreateTypedValidator)(this, request, cancellationToken);
    }

    /// <summary>
    /// Compiles a delegate that invokes the generic validator for a request type.
    /// </summary>
    /// <param name="requestType">The runtime request type.</param>
    /// <returns>The compiled validation delegate.</returns>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static TypedValidator CreateTypedValidator(Type requestType)
    {
        ParameterExpression validatorParameter = Expression.Parameter(typeof(RequestValidator), "validator");
        ParameterExpression requestParameter = Expression.Parameter(typeof(object), "request");
        ParameterExpression cancellationTokenParameter = Expression.Parameter(typeof(CancellationToken), "cancellationToken");

        MethodInfo validateMethod = typeof(RequestValidator)
            .GetMethod(nameof(ValidateTypedAsync), BindingFlags.Instance | BindingFlags.NonPublic)!
            .MakeGenericMethod(requestType);

        MethodCallExpression call = Expression.Call(
            validatorParameter,
            validateMethod,
            Expression.Convert(requestParameter, requestType),
            cancellationTokenParameter
        );

        return Expression.Lambda<TypedValidator>(call, validatorParameter, requestParameter, cancellationTokenParameter).Compile();
    }

    /// <summary>
    /// Executes the cached validation rules for a typed request.
    /// </summary>
    /// <typeparam name="TRequest">The request type.</typeparam>
    /// <param name="request">The typed request to validate.</param>
    /// <param name="cancellationToken">The cancellation token for validation.</param>
    /// <returns>A task containing the collected validation errors.</returns>
    /// <remarks>
    /// Subsequent rules for a field are skipped once an error has been recorded for it.
    /// </remarks>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private async Task<ValidationBag> ValidateTypedAsync<TRequest>(
        TRequest request,
        CancellationToken cancellationToken
    ) where TRequest : class
    {
        ValidationBag errors = new();

        foreach (IRequestValidationRule<TRequest> rule in ruleCache.GetRules<TRequest>())
        {
            if (errors.HasError(rule.FieldName)) continue;

            await rule.ValidateAsync(request, errors, serviceProvider, cancellationToken);
        }

        return errors;
    }
}
