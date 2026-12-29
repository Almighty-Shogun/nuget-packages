namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Requires a keyed collection to contain any or all configured keys.
/// </summary>
///
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TProperty">The property type.</typeparam>
///
/// <remarks>
/// Null and empty values pass validation.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class ArrayKeysValidationRule<TRequest, TProperty> : IPropertyValidationRule<TRequest, TProperty> where TRequest : class
{
    /// <summary>
    /// The key presence validation mode.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly ArrayKeyMode _mode;

    /// <summary>
    /// The configured keys.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly IReadOnlyList<string> _requiredKeys;

    /// <summary>
    /// Initializes a new instance of the key presence validation rule.
    /// </summary>
    ///
    /// <param name="mode">The key presence validation mode.</param>
    /// <param name="requiredKeys">The keys to check.</param>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="requiredKeys"/> is empty.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public ArrayKeysValidationRule(ArrayKeyMode mode, IReadOnlyList<string> requiredKeys)
    {
        _mode = mode;
        _requiredKeys = ValidationRuleArguments.RequireAny(requiredKeys, nameof(requiredKeys));
    }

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

        if (!ValidationCollection.TryGetKeys(value, out IReadOnlySet<string> keys))
            return ValueTask.FromResult(ValidationRuleResult.Failure(GetMessageKey(), ValidationDisplay.JoinValues(_requiredKeys)));

        bool isValid = _mode is ArrayKeyMode.AnyRequiredKey ? _requiredKeys.Any(keys.Contains) : _requiredKeys.All(keys.Contains);

        return ValueTask.FromResult(isValid
            ? ValidationRuleResult.Success()
            : ValidationRuleResult.Failure(GetMessageKey(), ValidationDisplay.JoinValues(_requiredKeys)));
    }

    /// <summary>
    /// Gets the validation message key for the configured mode.
    /// </summary>
    ///
    /// <returns>The validation message key.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private string GetMessageKey() => _mode is ArrayKeyMode.AnyRequiredKey ? "validation.in.array-keys" : "validation.required.array-keys";
}
