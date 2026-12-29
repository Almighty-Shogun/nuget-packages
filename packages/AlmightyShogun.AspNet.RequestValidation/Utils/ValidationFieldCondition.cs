using System.Linq.Expressions;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Defines a validation condition based on a request property expression.
/// </summary>
///
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TCompare">The comparison value type.</typeparam>
/// <param name="expression">The expression identifying the controlling property.</param>
/// <param name="values">The values used for equality comparisons; a <c>null</c> list is the single value <c>null</c>.</param>
///
/// <exception cref="ArgumentOutOfRangeException">
/// The expression does not access a property directly on the request parameter, or <paramref name="values"/> is empty.
/// </exception>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class ValidationFieldCondition<TRequest, TCompare>(
    Expression<Func<TRequest, TCompare>> expression,
    IReadOnlyList<TCompare?>? values
) where TRequest : class
{
    /// <summary>
    /// Gets the public name of the controlling field.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public string FieldName => _field.Name;

    /// <summary>
    /// Gets the configured values formatted for validation messages.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public string ValuesText => ValidationDisplay.JoinDisplayValues(_values);

    /// <summary>
    /// The non-empty values used for equality comparisons.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private readonly IReadOnlyList<object?> _values = values is null
        ? [null]
        : [.. ValidationRuleArguments.RequireAny(values, nameof(values)).Select(value => (object?)value)];

    /// <summary>
    /// The resolved controlling field.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly ValidationField<TRequest> _field = ValidationField<TRequest>.From(expression);

    /// <summary>
    /// Checks whether the controlling field equals any configured value using object equality.
    /// </summary>
    ///
    /// <param name="request">The request being validated.</param>
    ///
    /// <returns><c>true</c> if any value matches; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public bool Matches(TRequest request)
    {
        object? value = _field.GetValue(request);

        return _values.Any(expectedValue => Equals(value, expectedValue));
    }

    /// <summary>
    /// Checks whether the controlling field contains an accepted value.
    /// </summary>
    ///
    /// <param name="request">The request being validated.</param>
    ///
    /// <returns><c>true</c> if the value is accepted; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public bool IsAccepted(TRequest request) => ValidationValue.IsAccepted(_field.GetValue(request));

    /// <summary>
    /// Checks whether the controlling field contains a declined value.
    /// </summary>
    ///
    /// <param name="request">The request being validated.</param>
    ///
    /// <returns><c>true</c> if the value is declined; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// A value that is not accepted is not necessarily declined.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public bool IsDeclined(TRequest request) => ValidationValue.IsDeclined(_field.GetValue(request));
}
