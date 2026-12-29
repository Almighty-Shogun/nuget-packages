using System.Reflection;
using AlmightyShogun.Utils;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Discovers validators and maps them to their request types.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class ValidatorRegistry
{
    /// <summary>
    /// The registered validator types keyed by request type.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly Dictionary<Type, Type> _validatorTypes = [];

    /// <summary>
    /// Discovers and registers validators from the specified assemblies.
    /// </summary>
    ///
    /// <param name="assemblies">The assemblies to scan.</param>
    ///
    /// <exception cref="InvalidOperationException">
    /// Multiple validators target the same request type, or a validator lacks
    /// a public parameterless constructor.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public ValidatorRegistry(Assembly[] assemblies)
    {
        foreach (Type validatorType in TypeDiscovery.FindAssignableTypes<object>(assemblies))
        {
            if (GetRequestType(validatorType) is not { } requestType) continue;

            if (_validatorTypes.TryGetValue(requestType, out Type? existingType))
            {
                throw new InvalidOperationException(
                    $"'{requestType.Name}' is validated by both '{existingType.Name}' and '{validatorType.Name}'. "
                    + "A request type may have only one validator."
                );
            }

            if (validatorType.GetConstructor(Type.EmptyTypes) is null)
            {
                throw new InvalidOperationException(
                    $"'{validatorType.Name}' has no public parameterless constructor. A validator declares rules once, outside any "
                    + "request scope, so it cannot take dependencies."
                );
            }

            _validatorTypes[requestType] = validatorType;
        }
    }

    /// <summary>
    /// Checks whether a validator is registered for the specified request type.
    /// </summary>
    ///
    /// <param name="requestType">The request type to inspect.</param>
    ///
    /// <returns><c>true</c> if a validator is registered; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// Matches request types exactly without considering inheritance.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public bool HasValidator(Type requestType) => _validatorTypes.ContainsKey(requestType);

    /// <summary>
    /// Builds the fluent validation rules for a request type.
    /// </summary>
    ///
    /// <typeparam name="TRequest">The request type.</typeparam>
    ///
    /// <returns>The rules in declaration order, or an empty list if no validator is registered.</returns>
    ///
    /// <remarks>
    /// Creates a new validator instance for each call. The resulting rules,
    /// rather than the validator instance, are cached by the rule cache.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public IReadOnlyList<IRequestValidationRule<TRequest>> BuildRules<TRequest>() where TRequest : class
    {
        if (!_validatorTypes.TryGetValue(typeof(TRequest), out Type? validatorType))
            return [];

        Validator<TRequest> validator = (Validator<TRequest>)Activator.CreateInstance(
            validatorType,
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.DoNotWrapExceptions,
            null,
            null,
            null
        )!;

        return validator.BuildRules();
    }

    /// <summary>
    /// Determines the request type targeted by a validator.
    /// </summary>
    ///
    /// <param name="type">The type to inspect.</param>
    ///
    /// <returns>
    /// The request type declared by its <see cref="Validator{TRequest}"/> base class,
    /// or <c>null</c> if no such base class exists.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static Type? GetRequestType(Type type)
    {
        for (Type? baseType = type.BaseType; baseType is not null; baseType = baseType.BaseType)
        {
            if (baseType.IsGenericType && baseType.GetGenericTypeDefinition() == typeof(Validator<>))
                return baseType.GetGenericArguments()[0];
        }

        return null;
    }
}
