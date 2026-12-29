namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Validates that a value does not contain, start with, or end with any configured value.
/// Null and empty values pass validation. Non-text values are supported only as collections in contain mode.
/// </summary>
///
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TProperty">The property type. Supports text and collections in contain mode.</typeparam>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class DoesNotValidationRule<TRequest, TProperty> : IPropertyValidationRule<TRequest, TProperty> where TRequest : class
{
    /// <summary>
    /// The string comparison mode.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly StringMatchMode _mode;

    /// <summary>
    /// The forbidden values.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly IReadOnlyList<string> _values;

    /// <summary>
    /// Initializes a new instance of the validation rule.
    /// </summary>
    ///
    /// <param name="mode">The string comparison mode.</param>
    /// <param name="values">The non-empty collection of forbidden values.</param>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="values"/> is empty.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public DoesNotValidationRule(StringMatchMode mode, IReadOnlyList<string> values)
    {
        _mode = mode;
        _values = ValidationRuleArguments.RequireAny(values, nameof(values));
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

        if (!ValidationValue.TryGetText(value, out string text))
        {
            return ValueTask.FromResult(_mode is StringMatchMode.Contain && CollectionHoldsNoneOf(value)
                ? ValidationRuleResult.Success()
                : ValidationRuleResult.Failure(GetMessageKey(), ValidationDisplay.JoinValues(_values)));
        }

        bool isValid = _mode switch
        {
            StringMatchMode.Contain => _values.All(forbiddenValue => !text.Contains(forbiddenValue, StringComparison.Ordinal)),
            StringMatchMode.EndWith => _values.All(suffix => !text.EndsWith(suffix, StringComparison.Ordinal)),
            StringMatchMode.StartWith => _values.All(prefix => !text.StartsWith(prefix, StringComparison.Ordinal)),
            _ => throw new InvalidOperationException($"Unsupported StringMatchMode value '{_mode}'.")
        };

        return ValueTask.FromResult(isValid
            ? ValidationRuleResult.Success()
            : ValidationRuleResult.Failure(GetMessageKey(), ValidationDisplay.JoinValues(_values)));
    }

    /// <summary>
    /// Determines whether a collection contains none of the forbidden values.
    /// </summary>
    ///
    /// <param name="value">The non-text property value.</param>
    ///
    /// <returns><c>true</c> if the value is a readable collection without forbidden elements; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// Like <c>Contains</c>, uses exact ordinal matching of element string representations rather than substring matching.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private bool CollectionHoldsNoneOf(TProperty? value)
        => ValidationCollection.TryGetValues(value, out IReadOnlyList<object?> elements)
           && _values.All(forbidden => elements.All(element => !string.Equals(element?.ToString(), forbidden, StringComparison.Ordinal)));

    /// <summary>
    /// Resolves the validation message key for the configured mode.
    /// </summary>
    ///
    /// <returns>The validation message key.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private string GetMessageKey() => _mode switch
    {
        StringMatchMode.Contain => "validation.does-not.contain",
        StringMatchMode.EndWith => "validation.does-not.end-with",
        StringMatchMode.StartWith => "validation.does-not.start-with",
        _ => throw new InvalidOperationException($"Unsupported StringMatchMode value '{_mode}'.")
    };
}
