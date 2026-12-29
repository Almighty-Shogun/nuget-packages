namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Defines a validation rule for a property.
/// </summary>
///
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TProperty">The property type.</typeparam>
///
/// <remarks>
/// Rule instances are cached and reused across requests.
/// Implementations must not retain per-request state.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal interface IPropertyValidationRule<in TRequest, in TProperty> where TRequest : class
{
    /// <summary>
    /// The rule execution priority, defaulting to <see cref="ValidationRulePriority.Normal"/>.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    ValidationRulePriority Priority => ValidationRulePriority.Normal;

    /// <summary>
    /// Validates a property value within the context of its request.
    /// </summary>
    ///
    /// <param name="request">The request being validated.</param>
    /// <param name="value">The property value to validate.</param>
    /// <param name="field">The field name being validated.</param>
    /// <param name="serviceProvider">The service provider used to resolve validation dependencies.</param>
    /// <param name="cancellationToken">The cancellation token for the validation operation.</param>
    ///
    /// <returns>The validation rule result.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    ValueTask<ValidationRuleResult> ValidateAsync(
        TRequest request,
        TProperty? value,
        string field,
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken = default
    );
}
