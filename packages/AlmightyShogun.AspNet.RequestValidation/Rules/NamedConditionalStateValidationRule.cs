namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Requires or prohibits a field based on the accepted or declined state of another field identified by name.
/// Empty values are evaluated when the condition is met.
/// </summary>
/// 
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TProperty">The property type, evaluated for emptiness.</typeparam>
/// <param name="targetMode">Whether the field is required or prohibited.</param>
/// <param name="stateMode">The controlling field state that activates validation.</param>
/// <param name="comparePropertyName">The controlling property's name, resolved during initialization.</param>
/// 
/// <exception cref="InvalidOperationException">
/// <paramref name="comparePropertyName"/> does not identify a public instance property on the request type.
/// </exception>
/// 
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class NamedConditionalStateValidationRule<TRequest, TProperty>(
    ConditionalStateTargetMode targetMode,
    ConditionalStateMode stateMode,
    string comparePropertyName
) : IPropertyValidationRule<TRequest, TProperty> where TRequest : class
{
    /// <inheritdoc />
    public ValidationRulePriority Priority => ValidationRulePriority.Required;

    /// <summary>
    /// The controlling field, resolved during initialization.
    /// </summary>
    /// 
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly ValidationField<TRequest> _field = ValidationField<TRequest>.FromPropertyName(comparePropertyName);

    /// <inheritdoc />
    public ValueTask<ValidationRuleResult> ValidateAsync(
        TRequest request,
        TProperty? value,
        string field,
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken = default
    )
    {
        bool shouldValidate = stateMode == ConditionalStateMode.Accepted
            ? ValidationValue.IsAccepted(_field.GetValue(request))
            : ValidationValue.IsDeclined(_field.GetValue(request));

        if (!shouldValidate)
            return ValueTask.FromResult(ValidationRuleResult.Success());

        bool isValid = targetMode == ConditionalStateTargetMode.Required
            ? !ValidationValue.IsEmpty(value)
            : ValidationValue.IsEmpty(value);

        return ValueTask.FromResult(isValid
            ? ValidationRuleResult.Success()
            : ValidationRuleResult.Failure(GetMessageKey(), _field.Name));
    }

    /// <summary>
    /// Resolves the validation message key for the configured target and state modes.
    /// </summary>
    /// 
    /// <returns>The validation message key.</returns>
    /// 
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private string GetMessageKey() => (targetMode, stateMode) switch
    {
        (ConditionalStateTargetMode.Required, ConditionalStateMode.Accepted) => "validation.required.if-accepted",
        (ConditionalStateTargetMode.Required, ConditionalStateMode.Declined) => "validation.required.if-declined",
        (ConditionalStateTargetMode.Prohibited, ConditionalStateMode.Accepted) => "validation.prohibited.if-accepted",
        (ConditionalStateTargetMode.Prohibited, ConditionalStateMode.Declined) => "validation.prohibited.if-declined",
        _ => throw new InvalidOperationException(
            $"Unsupported ConditionalStateTargetMode and ConditionalStateMode pairing: ({targetMode}, {stateMode})."
        )
    };
}
