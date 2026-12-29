namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Validates that text contains, starts with, or ends with any configured value.
/// Null and empty values pass validation.
/// </summary>
///
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TProperty">The property type. Non-text values are supported only as collections in contain mode.</typeparam>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class StringMatchValidationRule<TRequest, TProperty> : IPropertyValidationRule<TRequest, TProperty>
    where TRequest : class
{
    /// <summary>
    /// The string comparison mode.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly StringMatchMode _mode;

    /// <summary>
    /// The required values used for comparison and validation messages.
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
    /// <param name="values">The required values. Must contain at least one element.</param>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="values"/> is empty.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public StringMatchValidationRule(StringMatchMode mode, IReadOnlyList<string> values)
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
            return ValueTask.FromResult(_mode is StringMatchMode.Contain && CollectionHoldsOneOf(value)
                ? ValidationRuleResult.Success()
                : ValidationRuleResult.Failure(GetMessageKey(), GetMessageParameters()));
        }

        bool isValid = _mode switch
        {
            StringMatchMode.Contain => _values.Any(requiredValue => text.Contains(requiredValue, StringComparison.Ordinal)),
            StringMatchMode.EndWith => _values.Any(suffix => text.EndsWith(suffix, StringComparison.Ordinal)),
            StringMatchMode.StartWith => _values.Any(prefix => text.StartsWith(prefix, StringComparison.Ordinal)),
            _ => throw new InvalidOperationException($"Unsupported StringMatchMode value '{_mode}'.")
        };

        return ValueTask.FromResult(isValid
            ? ValidationRuleResult.Success()
            : ValidationRuleResult.Failure(GetMessageKey(), GetMessageParameters()));
    }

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
        StringMatchMode.Contain => "validation.contains",
        StringMatchMode.EndWith => "validation.ends-with",
        StringMatchMode.StartWith => "validation.starts-with",
        _ => throw new InvalidOperationException($"Unsupported StringMatchMode value '{_mode}'.")
    };

    /// <summary>
    /// Resolves the validation message parameters for the configured values.
    /// </summary>
    ///
    /// <returns>A single-element array containing the values joined for display.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private object?[] GetMessageParameters() => [ValidationDisplay.JoinValues(_values)];

    /// <summary>
    /// Determines whether a collection contains any configured value for <c>Contains</c> validation.
    /// </summary>
    ///
    /// <param name="value">The non-text property value.</param>
    ///
    /// <returns>
    /// <c>true</c> if the value is a readable collection containing a matching element; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <remarks>
    /// Uses exact ordinal matching of element string representations from <see cref="object.ToString"/>,
    /// rather than substring matching. For example, <c>123</c> matches <c>"123"</c>.
    /// Culture-dependent representations follow the ambient culture.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private bool CollectionHoldsOneOf(TProperty? value)
        => ValidationCollection.TryGetValues(value, out IReadOnlyList<object?> elements)
           && _values.Any(required => elements.Any(element => string.Equals(element?.ToString(), required, StringComparison.Ordinal)));
}
