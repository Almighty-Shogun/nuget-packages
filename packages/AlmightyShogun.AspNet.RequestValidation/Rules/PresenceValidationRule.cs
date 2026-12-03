namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Validates field presence, absence, or emptiness.
/// Runs before value validation rules.
/// </summary>
/// 
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TProperty">The property type, evaluated for presence or emptiness.</typeparam>
/// <param name="mode">The presence validation mode.</param>
/// 
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class PresenceValidationRule<TRequest, TProperty>(
    PresenceMode mode
) : IPropertyValidationRule<TRequest, TProperty> where TRequest : class
{
    /// <inheritdoc />
    public ValidationRulePriority Priority => ValidationRulePriority.Required;

    /// <inheritdoc />
    public ValueTask<ValidationRuleResult> ValidateAsync(
        TRequest request,
        TProperty? value,
        string field,
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken = default
    )
    {
        bool isValid = mode switch
        {
            PresenceMode.Missing => value is null,
            PresenceMode.Present => ValidationValue.IsPresent(value),
            PresenceMode.Prohibited => ValidationValue.IsEmpty(value),
            PresenceMode.Required => !ValidationValue.IsEmpty(value),
            PresenceMode.Filled => value is null || !ValidationValue.IsEmpty(value),
            _ => throw new InvalidOperationException($"Unsupported PresenceMode value '{mode}'.")
        };

        return ValueTask.FromResult(isValid ? ValidationRuleResult.Success() : ValidationRuleResult.Failure(GetMessageKey()));
    }

    /// <summary>
    /// Resolves the validation message key for the configured mode.
    /// </summary>
    /// 
    /// <returns>The validation message key.</returns>
    /// 
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private string GetMessageKey() => mode switch
    {
        PresenceMode.Required => "validation.required",
        PresenceMode.Filled => "validation.filled",
        PresenceMode.Present => "validation.present",
        PresenceMode.Missing => "validation.missing",
        PresenceMode.Prohibited => "validation.prohibited",
        _ => throw new InvalidOperationException($"Unsupported PresenceMode value '{mode}'.")
    };
}
