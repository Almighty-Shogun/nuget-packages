namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Validates dates, exact date formats, and date comparisons.
/// </summary>
///
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TProperty">The property type.</typeparam>
///
/// <remarks>
/// Null and empty values pass validation.
/// Comparison targets may be fixed dates or other request fields.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class DateValidationRule<TRequest, TProperty> : IPropertyValidationRule<TRequest, TProperty> where TRequest : class
{
    /// <summary>
    /// The date validation mode.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly DateMode _mode;

    /// <summary>
    /// The exact date format used by format validation.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly string? _format;

    /// <summary>
    /// The comparison target displayed in validation messages.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly string? _target;

    /// <summary>
    /// The fixed comparison date in UTC.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly DateTimeOffset? _targetDate;

    /// <summary>
    /// The request field providing the comparison date.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly ValidationField<TRequest>? _targetField;

    /// <summary>
    /// Initializes a new instance of the rule that requires a valid date.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public DateValidationRule() => _mode = DateMode.ValidDate;

    /// <summary>
    /// Initializes a new instance of the exact date format validation rule.
    /// </summary>
    ///
    /// <param name="format">The required .NET date format.</param>
    ///
    /// <exception cref="ArgumentException">
    /// <paramref name="format"/> is null, empty, or whitespace.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public DateValidationRule(string format)
    {
        if (string.IsNullOrWhiteSpace(format))
            throw new ArgumentException("A date format rule needs a format.", nameof(format));

        _format = format;
        _mode = DateMode.ExactFormat;
    }

    /// <summary>
    /// Initializes a new instance of the date comparison rule against a fixed date.
    /// </summary>
    ///
    /// <param name="mode">The date comparison mode.</param>
    /// <param name="targetDate">The fixed comparison date.</param>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="mode"/> is not a supported date comparison mode.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public DateValidationRule(DateMode mode, DateTimeOffset targetDate)
    {
        _mode = RequireOrderingMode(mode);
        _targetDate = targetDate.ToUniversalTime();
        _target = ValidationDate.ToMessageValue(targetDate);
    }

    /// <summary>
    /// Initializes a new instance of the date comparison rule against another request field.
    /// </summary>
    ///
    /// <param name="mode">The date comparison mode.</param>
    /// <param name="targetField">The field providing the comparison date.</param>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="mode"/> is not a supported date comparison mode.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public DateValidationRule(DateMode mode, ValidationField<TRequest> targetField)
    {
        _mode = RequireOrderingMode(mode);
        _targetField = targetField;
        _target = targetField.Name;
    }

    /// <summary>
    /// Initializes a new instance of the date comparison rule against a named request property.
    /// </summary>
    ///
    /// <param name="mode">The date comparison mode.</param>
    /// <param name="targetPropertyName">The name of the comparison property.</param>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="mode"/> is not a supported date comparison mode.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// <paramref name="targetPropertyName"/> does not identify a public instance property of the request type.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public DateValidationRule(DateMode mode, string targetPropertyName)
        : this(mode, ValidationField<TRequest>.FromPropertyName(targetPropertyName)) { }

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

        if (_mode is DateMode.ExactFormat)
        {
            return ValueTask.FromResult(ValidationDate.TryGetExactDate(value, _format!, out _)
                ? ValidationRuleResult.Success()
                : ValidationRuleResult.Failure("validation.date.format", _format));
        }

        if (!ValidationDate.TryGetDate(value, out DateTimeOffset date))
            return ValueTask.FromResult(ValidationRuleResult.Failure("validation.date"));

        if (_mode is DateMode.ValidDate)
            return ValueTask.FromResult(ValidationRuleResult.Success());

        if (!TryGetTargetDate(request, out DateTimeOffset targetDate))
            return ValueTask.FromResult(ValidationRuleResult.Failure(GetMessageKey(), _target));

        bool isValid = Matches(date, targetDate);

        return ValueTask.FromResult(isValid ? ValidationRuleResult.Success() : ValidationRuleResult.Failure(GetMessageKey(), _target));
    }

    /// <summary>
    /// Attempts to resolve the comparison date.
    /// </summary>
    ///
    /// <param name="request">The request being validated.</param>
    /// <param name="targetDate">The resolved comparison date when successful.</param>
    ///
    /// <returns><c>true</c> if the comparison date is resolved; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private bool TryGetTargetDate(TRequest request, out DateTimeOffset targetDate)
    {
        if (_targetDate is not { } date)
            return ValidationDate.TryGetDate(_targetField?.GetValue(request), out targetDate);

        targetDate = date;

        return true;
    }

    /// <summary>
    /// Checks whether a date satisfies the configured comparison.
    /// </summary>
    ///
    /// <param name="date">The date being validated.</param>
    /// <param name="targetDate">The comparison date.</param>
    ///
    /// <returns><c>true</c> if the comparison succeeds; otherwise, <c>false</c>.</returns>
    ///
    /// <exception cref="InvalidOperationException">The configured mode is unsupported.</exception>
    ///
    /// <remarks>
    /// Equality compares UTC calendar dates only; ordering modes compare exact instants.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private bool Matches(DateTimeOffset date, DateTimeOffset targetDate) => _mode switch
    {
        DateMode.After => date > targetDate,
        DateMode.AfterOrEqual => date >= targetDate,
        DateMode.Before => date < targetDate,
        DateMode.BeforeOrEqual => date <= targetDate,
        DateMode.Equals => date.UtcDateTime.Date == targetDate.UtcDateTime.Date,
        _ => throw new InvalidOperationException($"Unsupported DateMode value '{_mode}'.")
    };

    /// <summary>
    /// Ensures that the specified mode supports date comparisons.
    /// </summary>
    ///
    /// <param name="mode">The date validation mode.</param>
    ///
    /// <returns>The validated comparison mode.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="mode"/> is not a supported date comparison mode.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static DateMode RequireOrderingMode(DateMode mode) => mode switch
    {
        DateMode.After or DateMode.AfterOrEqual or DateMode.Before or DateMode.BeforeOrEqual or DateMode.Equals => mode,
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "A date comparison rule needs an ordering mode.")
    };

    /// <summary>
    /// Gets the validation message key for the configured mode.
    /// </summary>
    ///
    /// <returns>The validation message key.</returns>
    ///
    /// <exception cref="InvalidOperationException">The configured mode is unsupported.</exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private string GetMessageKey() => _mode switch
    {
        DateMode.After => "validation.after",
        DateMode.AfterOrEqual => "validation.after.or-equal",
        DateMode.Before => "validation.before",
        DateMode.BeforeOrEqual => "validation.before.or-equal",
        DateMode.Equals => "validation.date.equals",
        _ => throw new InvalidOperationException($"Unsupported DateMode value '{_mode}'.")
    };
}
