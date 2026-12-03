namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Validates that all collection elements are unique.
/// Null and empty values pass validation.
/// </summary>
/// 
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TProperty">The property type. Non-empty values must be readable collections.</typeparam>
/// 
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class DistinctValidationRule<TRequest, TProperty> : IPropertyValidationRule<TRequest, TProperty> where TRequest : class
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

        if (!ValidationCollection.TryGetValues(value, out IReadOnlyList<object?> values))
            return ValueTask.FromResult(ValidationRuleResult.Failure("validation.distinct"));

        HashSet<object?> seen = [];

        return ValueTask.FromResult(values.All(seen.Add)
            ? ValidationRuleResult.Success()
            : ValidationRuleResult.Failure("validation.distinct"));
    }
}
