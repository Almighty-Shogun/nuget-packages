using System.Linq.Expressions;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Applies a target field requirement based on another field's value.
/// </summary>
/// <remarks>
/// Uses object equality to evaluate the condition.
/// Null and empty values are evaluated when the requirement applies.
/// </remarks>
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TProperty">The property type.</typeparam>
/// <typeparam name="TCompare">The controlling property type.</typeparam>
/// <param name="targetMode">The target field requirement.</param>
/// <param name="conditionMode">Whether the requirement applies when the condition matches or does not match.</param>
/// <param name="compareExpression">The controlling property expression.</param>
/// <param name="values">The values compared against the controlling field.</param>
/// <exception cref="ArgumentOutOfRangeException">
/// <paramref name="compareExpression"/> does not reference a direct request property.
/// </exception>
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class ConditionalValidationRule<TRequest, TProperty, TCompare>(
    ConditionalTargetMode targetMode,
    ConditionMode conditionMode,
    Expression<Func<TRequest, TCompare>> compareExpression,
    IReadOnlyList<TCompare?> values
) : IPropertyValidationRule<TRequest, TProperty> where TRequest : class
{
    /// <inheritdoc />
    public ValidationRulePriority Priority => ValidationRulePriority.Required;

    /// <summary>
    /// The controlling field condition.
    /// </summary>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly ValidationFieldCondition<TRequest, TCompare> _condition = new(compareExpression, values);

    /// <inheritdoc />
    public ValueTask<ValidationRuleResult> ValidateAsync(
        TRequest request,
        TProperty? value,
        string field,
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken = default
    )
    {
        bool conditionMatches = _condition.Matches(request);
        bool shouldValidate = conditionMode == ConditionMode.If ? conditionMatches : !conditionMatches;

        if (!shouldValidate)
            return ValueTask.FromResult(ValidationRuleResult.Success());

        return ValueTask.FromResult(IsValid(value)
            ? ValidationRuleResult.Success()
            : ValidationRuleResult.Failure(GetMessageKey(), _condition.FieldName, _condition.ValuesText));
    }

    /// <summary>
    /// Checks whether the value satisfies the configured target requirement.
    /// </summary>
    /// <param name="value">The property value.</param>
    /// <returns><c>true</c> if the value satisfies the requirement; otherwise, <c>false</c>.</returns>
    /// <exception cref="InvalidOperationException">The configured target mode is unsupported.</exception>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private bool IsValid(TProperty? value) => targetMode switch
    {
        ConditionalTargetMode.Missing => value is null,
        ConditionalTargetMode.Required => !ValidationValue.IsEmpty(value),
        ConditionalTargetMode.Present => ValidationValue.IsPresent(value),
        ConditionalTargetMode.Prohibited => ValidationValue.IsEmpty(value),
        ConditionalTargetMode.Accepted => ValidationValue.IsAccepted(value),
        ConditionalTargetMode.Declined => ValidationValue.IsDeclined(value),
        _ => throw new InvalidOperationException($"Unsupported ConditionalTargetMode value '{targetMode}'.")
    };

    /// <summary>
    /// Gets the validation message key for the configured modes.
    /// </summary>
    /// <returns>The validation message key.</returns>
    /// <exception cref="InvalidOperationException">The configured mode combination is unsupported.</exception>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private string GetMessageKey() => (targetMode, conditionMode) switch
    {
        (ConditionalTargetMode.Required, ConditionMode.If) => "validation.required.if",
        (ConditionalTargetMode.Required, ConditionMode.Unless) => "validation.required.unless",
        (ConditionalTargetMode.Present, ConditionMode.If) => "validation.present.if",
        (ConditionalTargetMode.Present, ConditionMode.Unless) => "validation.present.unless",
        (ConditionalTargetMode.Missing, ConditionMode.If) => "validation.missing.if",
        (ConditionalTargetMode.Missing, ConditionMode.Unless) => "validation.missing.unless",
        (ConditionalTargetMode.Prohibited, ConditionMode.If) => "validation.prohibited.if",
        (ConditionalTargetMode.Prohibited, ConditionMode.Unless) => "validation.prohibited.unless",
        (ConditionalTargetMode.Accepted, ConditionMode.If) => "validation.accepted.if",
        (ConditionalTargetMode.Declined, ConditionMode.If) => "validation.declined.if",
        _ => throw new InvalidOperationException(
            $"Unsupported ConditionalTargetMode and ConditionMode pairing: ({targetMode}, {conditionMode})."
        )
    };
}
