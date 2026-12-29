using System.Collections.Concurrent;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Caches merged attribute-based and fluent validation rules by request type.
/// </summary>
///
/// <param name="validatorRegistry">The registry used to resolve fluent validation rules.</param>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class ValidationRuleCache(ValidatorRegistry validatorRegistry)
{
    /// <summary>
    /// The cached validation rule sets by request type.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly ConcurrentDictionary<Type, object> _requestRules = new();

    /// <summary>
    /// The cached results of attribute rule detection by request type.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly ConcurrentDictionary<Type, bool> _hasAttributeRules = new();

    /// <summary>
    /// Checks whether a request type has attribute-based rules or a registered validator.
    /// </summary>
    ///
    /// <param name="requestType">The request type to inspect.</param>
    ///
    /// <returns>
    /// <c>true</c> if the type is a class with validation attributes or a registered validator;
    /// otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public bool HasRules(Type requestType)
        => requestType.IsClass
           && (validatorRegistry.HasValidator(requestType) || _hasAttributeRules.GetOrAdd(requestType, AttributeRuleFactory.HasRules));

    /// <summary>
    /// Retrieves or builds the merged validation rules for a request type.
    /// </summary>
    ///
    /// <typeparam name="TRequest">The request type.</typeparam>
    ///
    /// <returns>The cached, merged and deduplicated validation rules.</returns>
    ///
    /// <remarks>
    /// Attribute-based rules are supplied before fluent rules during merging.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public IReadOnlyList<IRequestValidationRule<TRequest>> GetRules<TRequest>() where TRequest : class
        => (IReadOnlyList<IRequestValidationRule<TRequest>>)_requestRules.GetOrAdd(
            typeof(TRequest),
            _ => ValidationRuleMerger.Merge(AttributeRuleFactory.CreateRules<TRequest>().Concat(validatorRegistry.BuildRules<TRequest>()))
        );
}
