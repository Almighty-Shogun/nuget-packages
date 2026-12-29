namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Validates a measured value against configured bounds.
/// </summary>
///
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TProperty">The property type.</typeparam>
///
/// <remarks>
/// Measures numeric values, string lengths, collection counts, or file sizes.
/// Null and empty values pass validation.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class ComparableSizeValidationRule<TRequest, TProperty> : IPropertyValidationRule<TRequest, TProperty>
    where TRequest : class
{
    /// <summary>
    /// The comparison value or lower range bound.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly decimal _value;

    /// <summary>
    /// The upper range bound used by <see cref="ComparableSizeMode.Between"/>.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly decimal? _maxValue;

    /// <summary>
    /// The size comparison mode.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly ComparableSizeMode _mode;

    /// <summary>
    /// Initializes a new instance of the size comparison validation rule.
    /// </summary>
    ///
    /// <param name="mode">The size comparison mode.</param>
    /// <param name="value">The comparison value or lower range bound.</param>
    /// <param name="maxValue">The upper range bound, required for range comparisons.</param>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="mode"/> is <see cref="ComparableSizeMode.Between"/> and <paramref name="maxValue"/> is null.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public ComparableSizeValidationRule(ComparableSizeMode mode, decimal value, decimal? maxValue = null)
    {
        if (mode is ComparableSizeMode.Between && maxValue is null)
            throw new ArgumentOutOfRangeException(nameof(maxValue), "A between rule needs an upper bound.");

        _mode = mode;
        _value = value;
        _maxValue = maxValue;
    }

    /// <inheritdoc />
    public ValueTask<ValidationRuleResult> ValidateAsync(
        TRequest request,
        TProperty? propertyValue,
        string field,
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken = default
    )
    {
        if (ValidationValue.IsEmpty(propertyValue))
            return ValueTask.FromResult(ValidationRuleResult.Success());

        if (!ValidationSize.TryGetComparableSize(propertyValue, out decimal size, out ValidationValueType type))
            return ValueTask.FromResult(ValidationRuleResult.Failure("validation.numeric"));

        bool isValid = _mode switch
        {
            ComparableSizeMode.Min => size >= _value,
            ComparableSizeMode.Max => size <= _value,
            ComparableSizeMode.Between => size >= _value && size <= _maxValue!.Value,
            ComparableSizeMode.Size => size == _value,
            ComparableSizeMode.GreaterThan => size > _value,
            ComparableSizeMode.GreaterThanOrEqual => size >= _value,
            ComparableSizeMode.LessThan => size < _value,
            ComparableSizeMode.LessThanOrEqual => size <= _value,
            _ => throw new InvalidOperationException($"Unsupported ComparableSizeMode value '{_mode}'.")
        };

        string messageType = ValidationSize.ToMessageType(type);

        return ValueTask.FromResult(isValid
            ? ValidationRuleResult.Success()
            : ValidationRuleResult.Failure(GetMessageKey(messageType), GetMessageParameters()));
    }

    /// <summary>
    /// Gets the validation message key for the configured mode and value type.
    /// </summary>
    ///
    /// <param name="messageType">The size message type segment.</param>
    ///
    /// <returns>The validation message key.</returns>
    ///
    /// <exception cref="InvalidOperationException">The configured mode is unsupported.</exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private string GetMessageKey(string messageType) => _mode switch
    {
        ComparableSizeMode.Min => $"validation.min.{messageType}",
        ComparableSizeMode.Max => $"validation.max.{messageType}",
        ComparableSizeMode.Between => $"validation.between.{messageType}",
        ComparableSizeMode.Size => $"validation.size.{messageType}",
        ComparableSizeMode.GreaterThan => $"validation.greater-than.{messageType}",
        ComparableSizeMode.GreaterThanOrEqual => $"validation.greater-than-or-equal.{messageType}",
        ComparableSizeMode.LessThan => $"validation.less-than.{messageType}",
        ComparableSizeMode.LessThanOrEqual => $"validation.less-than-or-equal.{messageType}",
        _ => throw new InvalidOperationException($"Unsupported ComparableSizeMode value '{_mode}'.")
    };

    /// <summary>
    /// Gets the configured comparison bounds for the validation message.
    /// </summary>
    ///
    /// <returns>The validation message parameters.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private object?[] GetMessageParameters() => _mode is ComparableSizeMode.Between ? [_value, _maxValue] : [_value];
}
