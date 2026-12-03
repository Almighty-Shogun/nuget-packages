using System.Linq.Expressions;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Validates field presence or absence based on the state of other request fields.
/// Empty values are evaluated when the trigger condition is met.
/// </summary>
/// 
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TProperty">The property type, evaluated for presence or emptiness.</typeparam>
/// <param name="targetMode">
/// The target presence requirement, which also determines how trigger values are evaluated.
/// </param>
/// <param name="triggerMode">The condition that activates validation.</param>
/// <param name="compareExpressions">
/// The expressions selecting the watched fields, resolved during initialization.
/// An empty set passes validation for all supported mode combinations.
/// </param>
/// 
/// <exception cref="ArgumentOutOfRangeException">
/// An expression in <paramref name="compareExpressions"/> does not directly reference a request property.
/// </exception>
/// 
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class MultiFieldPresenceValidationRule<TRequest, TProperty>(
    MultiFieldPresenceTargetMode targetMode,
    MultiFieldPresenceTriggerMode triggerMode,
    params Expression<Func<TRequest, object?>>[] compareExpressions
) : IPropertyValidationRule<TRequest, TProperty> where TRequest : class
{
    /// <inheritdoc />
    public ValidationRulePriority Priority => ValidationRulePriority.Required;

    /// <summary>
    /// The watched fields, resolved during initialization.
    /// </summary>
    /// 
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly IReadOnlyList<ValidationField<TRequest>> _fields = ValidationField<TRequest>.FromMany(compareExpressions);

    /// <inheritdoc />
    public ValueTask<ValidationRuleResult> ValidateAsync(
        TRequest request,
        TProperty? value,
        string field,
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken = default
    )
    {
        if (TriggerNeedsFields() && _fields.Count == 0)
            return ValueTask.FromResult(ValidationRuleResult.Success());

        if (targetMode == MultiFieldPresenceTargetMode.Prohibits)
        {
            bool isValid = ValidationValue.IsEmpty(value)
                           || _fields.All(compareField => ValidationValue.IsEmpty(compareField.GetValue(request)));

            return ValueTask.FromResult(isValid
                ? ValidationRuleResult.Success()
                : ValidationRuleResult.Failure("validation.prohibits", ValidationField<TRequest>.JoinNames(_fields)));
        }

        if (!ShouldValidate(request))
            return ValueTask.FromResult(ValidationRuleResult.Success());

        bool targetIsValid = targetMode switch
        {
            MultiFieldPresenceTargetMode.Required => !ValidationValue.IsEmpty(value),
            MultiFieldPresenceTargetMode.Present => ValidationValue.IsPresent(value),
            MultiFieldPresenceTargetMode.Missing => value is null,
            MultiFieldPresenceTargetMode.Prohibits => true,
            _ => throw new InvalidOperationException($"Unsupported MultiFieldPresenceTargetMode value '{targetMode}'.")
        };

        return ValueTask.FromResult(targetIsValid
            ? ValidationRuleResult.Success()
            : ValidationRuleResult.Failure(GetMessageKey(), ValidationField<TRequest>.JoinNames(_fields)));
    }

    /// <summary>
    /// Determines whether the watched fields satisfy the configured trigger condition.
    /// </summary>
    /// 
    /// <param name="request">The request being validated.</param>
    /// 
    /// <returns><c>true</c> if validation should run; otherwise, <c>false</c>.</returns>
    /// 
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private bool ShouldValidate(TRequest request) => triggerMode switch
    {
        MultiFieldPresenceTriggerMode.WithAny => _fields.Any(field => IsTriggerPresent(field.GetValue(request))),
        MultiFieldPresenceTriggerMode.WithAll => _fields.All(field => IsTriggerPresent(field.GetValue(request))),
        MultiFieldPresenceTriggerMode.WithoutAny => _fields.Any(field => !IsTriggerPresent(field.GetValue(request))),
        MultiFieldPresenceTriggerMode.WithoutAll => _fields.All(field => !IsTriggerPresent(field.GetValue(request))),
        MultiFieldPresenceTriggerMode.Prohibits => true,
        _ => throw new InvalidOperationException($"Unsupported MultiFieldPresenceTriggerMode value '{triggerMode}'.")
    };

    /// <summary>
    /// Checks trigger presence using non-emptiness for required mode and presence otherwise.
    /// </summary>
    /// 
    /// <param name="value">
    /// The watched field's value.
    /// </param>
    /// 
    /// <returns><c>true</c> if the trigger value qualifies as present; otherwise, <c>false</c>.</returns>
    /// 
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private bool IsTriggerPresent(object? value) => targetMode == MultiFieldPresenceTargetMode.Required
        ? !ValidationValue.IsEmpty(value)
        : ValidationValue.IsPresent(value);

    /// <summary>
    /// Determines whether the trigger requires a non-empty field list.
    /// Prevents <c>All</c> conditions from being vacuously satisfied.
    /// </summary>
    /// 
    /// <returns><c>true</c> for the <c>WithAll</c> and <c>WithoutAll</c> triggers; otherwise, <c>false</c>.</returns>
    /// 
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private bool TriggerNeedsFields()
        => triggerMode is MultiFieldPresenceTriggerMode.WithAll or MultiFieldPresenceTriggerMode.WithoutAll;

    /// <summary>
    /// Resolves the validation message key for the configured target and trigger modes.
    /// </summary>
    /// 
    /// <returns>The validation message key.</returns>
    /// 
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private string GetMessageKey() => (targetMode, triggerMode) switch
    {
        (MultiFieldPresenceTargetMode.Required, MultiFieldPresenceTriggerMode.WithAny) => "validation.required.with",
        (MultiFieldPresenceTargetMode.Required, MultiFieldPresenceTriggerMode.WithAll) => "validation.required.with-all",
        (MultiFieldPresenceTargetMode.Required, MultiFieldPresenceTriggerMode.WithoutAny) => "validation.required.without",
        (MultiFieldPresenceTargetMode.Required, MultiFieldPresenceTriggerMode.WithoutAll) => "validation.required.without-all",
        (MultiFieldPresenceTargetMode.Present, MultiFieldPresenceTriggerMode.WithAny) => "validation.present.with",
        (MultiFieldPresenceTargetMode.Present, MultiFieldPresenceTriggerMode.WithAll) => "validation.present.with-all",
        (MultiFieldPresenceTargetMode.Missing, MultiFieldPresenceTriggerMode.WithAny) => "validation.missing.with",
        (MultiFieldPresenceTargetMode.Missing, MultiFieldPresenceTriggerMode.WithAll) => "validation.missing.with-all",
        _ => throw new InvalidOperationException(
            $"Unsupported MultiFieldPresenceTargetMode and MultiFieldPresenceTriggerMode pairing: ({targetMode}, {triggerMode})."
        )
    };
}
