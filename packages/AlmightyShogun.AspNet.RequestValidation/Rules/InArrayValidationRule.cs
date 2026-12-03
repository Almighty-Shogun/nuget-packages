namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Validates that a value exists in another collection field on the same request.
/// Null and empty values pass validation.
/// </summary>
/// 
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TProperty">The property type, compared against collection elements as an object.</typeparam>
/// <param name="compareField">The resolved collection field to validate against.</param>
/// 
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class InArrayValidationRule<TRequest, TProperty>(
    ValidationField<TRequest> compareField
) : IPropertyValidationRule<TRequest, TProperty> where TRequest : class
{
    /// <inheritdoc />
    public ValueTask<ValidationRuleResult> ValidateAsync(
        TRequest request,
        TProperty? value,
        string field,
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken = default
    )
    {
        if (ValidationValue.IsEmpty(value))
            return ValueTask.FromResult(ValidationRuleResult.Success());

        if (!ValidationCollection.TryGetValues(compareField.GetValue(request), out IReadOnlyList<object?> values))
            return ValueTask.FromResult(ValidationRuleResult.Failure("validation.in.array", compareField.Name));

        bool isValid = values.Contains(value);

        return ValueTask.FromResult(isValid
            ? ValidationRuleResult.Success()
            : ValidationRuleResult.Failure("validation.in.array", compareField.Name));
    }
}
