namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Applies a conditional validation requirement using a controlling field identified by name.
/// </summary>
///
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TProperty">The property type.</typeparam>
/// <param name="targetMode">
/// The target requirement: required, present, missing, prohibited, accepted, or declined.
/// </param>
/// <param name="conditionMode">Whether validation applies when the condition matches or does not match.</param>
/// <param name="comparePropertyName">The controlling property's name, resolved during initialization.</param>
/// <param name="values">
/// The values compared against the controlling field as objects; a <c>null</c> list is the single value <c>null</c>.
/// </param>
///
/// <exception cref="ArgumentOutOfRangeException">
/// <paramref name="values"/> is empty.
/// </exception>
/// <exception cref="InvalidOperationException">
/// <paramref name="comparePropertyName"/> does not identify a public instance property on the request type.
/// </exception>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class NamedConditionalValidationRule<TRequest, TProperty>(
    ConditionalTargetMode targetMode,
    ConditionMode conditionMode,
    string comparePropertyName,
    IReadOnlyList<object?>? values
) : IPropertyValidationRule<TRequest, TProperty> where TRequest : class
{
    /// <inheritdoc />
    public ValidationRulePriority Priority => ValidationRulePriority.Required;

    /// <summary>
    /// The controlling field condition, resolved during initialization.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly NamedValidationFieldCondition<TRequest> _condition = new(comparePropertyName, values);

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
        bool shouldValidate = conditionMode is ConditionMode.If ? conditionMatches : !conditionMatches;

        if (!shouldValidate)
            return ValueTask.FromResult(ValidationRuleResult.Success());

        return ValueTask.FromResult(IsValid(value)
            ? ValidationRuleResult.Success()
            : ValidationRuleResult.Failure(GetMessageKey(), _condition.FieldName, _condition.ValuesText));
    }

    /// <summary>
    /// Checks whether the value satisfies the configured target mode.
    /// Null and empty values are evaluated rather than skipped.
    /// </summary>
    ///
    /// <param name="value">The property value.</param>
    ///
    /// <returns>
    /// <c>true</c> if the value satisfies the target requirement; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private bool IsValid(TProperty? value) => targetMode switch
    {
        ConditionalTargetMode.Missing => value is null,
        ConditionalTargetMode.Required => !ValidationValue.IsBlank(value),
        ConditionalTargetMode.Present => ValidationValue.IsPresent(value),
        ConditionalTargetMode.Prohibited => ValidationValue.IsBlank(value),
        ConditionalTargetMode.Accepted => ValidationValue.IsAccepted(value),
        ConditionalTargetMode.Declined => ValidationValue.IsDeclined(value),
        _ => throw new InvalidOperationException($"Unsupported ConditionalTargetMode value '{targetMode}'.")
    };

    /// <summary>
    /// Resolves the validation message key for the configured target and condition modes.
    /// </summary>
    ///
    /// <returns>The validation message key.</returns>
    ///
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
