namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Validates that a time zone identifier is recognized by the host system.
/// Null and empty values pass validation.
/// </summary>
/// 
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TProperty">The property type. Non-empty values must be readable as text.</typeparam>
/// 
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class TimezoneValidationRule<TRequest, TProperty> : IPropertyValidationRule<TRequest, TProperty> where TRequest : class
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

        if (!ValidationValue.TryGetText(value, out string text))
            return ValueTask.FromResult(ValidationRuleResult.Failure("validation.timezone"));

        try
        {
            TimeZoneInfo.FindSystemTimeZoneById(text);

            return ValueTask.FromResult(ValidationRuleResult.Success());
        }
        catch (TimeZoneNotFoundException)
        {
            return ValueTask.FromResult(ValidationRuleResult.Failure("validation.timezone"));
        }
        catch (InvalidTimeZoneException)
        {
            return ValueTask.FromResult(ValidationRuleResult.Failure("validation.timezone"));
        }
    }
}
