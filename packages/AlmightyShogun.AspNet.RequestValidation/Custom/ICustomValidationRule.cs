namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Defines a custom property validation rule.
/// </summary>
///
/// <typeparam name="TRequest">The contravariant request type.</typeparam>
/// <typeparam name="TProperty">The contravariant property type.</typeparam>
///
/// <remarks>
/// Implementations are resolved from dependency injection or activated
/// using the service provider when unregistered.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
public interface ICustomValidationRule<in TRequest, in TProperty> where TRequest : class
{
    /// <summary>
    /// Validates a property value within the context of its request.
    /// </summary>
    ///
    /// <param name="request">The request being validated.</param>
    /// <param name="value">The property value to validate.</param>
    /// <param name="cancellationToken">The cancellation token for the validation operation.</param>
    ///
    /// <returns>The validation rule result.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Task<ValidationRuleResult> ValidateAsync(TRequest request, TProperty? value, CancellationToken cancellationToken = default);
}
