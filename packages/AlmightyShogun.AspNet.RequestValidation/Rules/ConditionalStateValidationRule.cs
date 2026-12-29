using System.Linq.Expressions;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Applies a presence requirement based on the accepted or declined state of another field.
/// </summary>
///
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TProperty">The property type.</typeparam>
/// <typeparam name="TCompare">The controlling property type.</typeparam>
/// <param name="targetMode">The target field requirement.</param>
/// <param name="stateMode">The controlling field state.</param>
/// <param name="compareExpression">The controlling property expression.</param>
///
/// <exception cref="ArgumentOutOfRangeException">
/// <paramref name="compareExpression"/> does not reference a direct request property.
/// </exception>
///
/// <remarks>
/// Empty values are evaluated when the condition matches.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class ConditionalStateValidationRule<TRequest, TProperty, TCompare>(
    ConditionalStateTargetMode targetMode,
    ConditionalStateMode stateMode,
    Expression<Func<TRequest, TCompare>> compareExpression
) : IPropertyValidationRule<TRequest, TProperty> where TRequest : class
{
    /// <inheritdoc />
    public ValidationRulePriority Priority => ValidationRulePriority.Required;

    /// <summary>
    /// The resolved controlling field.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly ValidationField<TRequest> _field = ValidationField<TRequest>.From(compareExpression);

    /// <inheritdoc />
    public ValueTask<ValidationRuleResult> ValidateAsync(
        TRequest request,
        TProperty? value,
        string field,
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken = default
    )
    {
        bool shouldValidate = stateMode is ConditionalStateMode.Accepted
            ? ValidationValue.IsAccepted(_field.GetValue(request))
            : ValidationValue.IsDeclined(_field.GetValue(request));

        if (!shouldValidate)
            return ValueTask.FromResult(ValidationRuleResult.Success());

        bool isValid = targetMode is ConditionalStateTargetMode.Required
            ? !ValidationValue.IsBlank(value)
            : ValidationValue.IsBlank(value);

        return ValueTask.FromResult(isValid
            ? ValidationRuleResult.Success()
            : ValidationRuleResult.Failure(GetMessageKey(), _field.Name));
    }

    /// <summary>
    /// Gets the validation message key for the configured modes.
    /// </summary>
    ///
    /// <returns>The validation message key.</returns>
    ///
    /// <exception cref="InvalidOperationException">The configured mode combination is unsupported.</exception>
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
