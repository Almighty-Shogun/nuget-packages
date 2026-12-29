namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Requires an accepted value.
/// </summary>
///
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TProperty">The property type.</typeparam>
///
/// <remarks>
/// Null and empty values fail validation.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class AcceptedValidationRule<TRequest, TProperty> : IPropertyValidationRule<TRequest, TProperty> where TRequest : class
{
    /// <inheritdoc />
    public ValueTask<ValidationRuleResult> ValidateAsync(
        TRequest request,
        TProperty? value,
        string field,
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken = default
    ) => ValueTask.FromResult(ValidationValue.IsAccepted(value)
        ? ValidationRuleResult.Success()
        : ValidationRuleResult.Failure("validation.accepted"));
}
