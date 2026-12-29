using System.Reflection;
using System.Linq.Expressions;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Validates equality, inequality, or confirmation between two fields of the same request.
/// Empty values are compared rather than skipped, except that the different mode passes when both values are null.
/// </summary>
///
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TProperty">The property type.</typeparam>
/// <typeparam name="TCompare">
/// The compared property type used by the expression constructor.
/// <see cref="ValidationComparison.AreEqual"/> compares the runtime values.
/// </typeparam>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class FieldComparisonValidationRule<TRequest, TProperty, TCompare>
    : IPropertyValidationRule<TRequest, TProperty> where TRequest : class
{
    /// <summary>
    /// The public name of the compared field, resolved during initialization.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly string _compareFieldName;

    /// <summary>
    /// The field comparison mode.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly FieldComparisonMode _mode;

    /// <summary>
    /// The accessor for the compared property, resolved during initialization.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly Func<TRequest, object?> _compareGetter;

    /// <summary>
    /// Initializes a new instance of the rule using a property expression.
    /// </summary>
    ///
    /// <param name="mode">The field comparison mode.</param>
    /// <param name="compareExpression">The expression selecting the compared property.</param>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="compareExpression"/> does not directly reference a request property.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public FieldComparisonValidationRule(FieldComparisonMode mode, Expression<Func<TRequest, TCompare>> compareExpression)
    {
        string fieldName = ValidationExpression.GetFieldName(compareExpression);

        Func<TRequest, TCompare> getter = compareExpression.Compile();

        _mode = mode;
        _compareFieldName = fieldName;
        _compareGetter = request => getter(request);
    }

    /// <summary>
    /// Initializes a new instance of the rule using a property name.
    /// </summary>
    ///
    /// <param name="mode">The field comparison mode.</param>
    /// <param name="comparePropertyName">
    /// The declared name of the compared property.
    /// </param>
    ///
    /// <exception cref="InvalidOperationException">
    /// <paramref name="comparePropertyName"/> does not identify a public instance property on the request type.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public FieldComparisonValidationRule(FieldComparisonMode mode, string comparePropertyName)
    {
        ValidationField<TRequest> field = ValidationField<TRequest>.FromPropertyName(comparePropertyName);

        _mode = mode;
        _compareFieldName = field.Name;
        _compareGetter = field.GetValue;
    }

    /// <summary>
    /// Initializes a new instance of the confirmation rule using the <c>Confirmation</c> suffix or <c>Confirm</c> prefix.
    /// </summary>
    ///
    /// <param name="declaredPropertyName">
    /// The declared name of the validated property, not its public field name.
    /// </param>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// Neither conventional confirmation property exists on the request type.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public FieldComparisonValidationRule(string declaredPropertyName)
    {
        PropertyInfo property = ResolveConfirmationProperty(declaredPropertyName);

        _mode = FieldComparisonMode.Confirmed;
        _compareFieldName = ValidationFieldName.FromProperty(property);
        _compareGetter = property.GetValue;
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
        object? compareValue = _compareGetter(request);

        bool isValid = _mode switch
        {
            FieldComparisonMode.Same => ValidationComparison.AreEqual(value, compareValue),
            FieldComparisonMode.Different => (value is null && compareValue is null) || !ValidationComparison.AreEqual(value, compareValue),
            FieldComparisonMode.Confirmed => ValidationComparison.AreEqual(value, compareValue),
            _ => throw new InvalidOperationException($"Unsupported FieldComparisonMode value '{_mode}'.")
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
        FieldComparisonMode.Same => "validation.same",
        FieldComparisonMode.Different => "validation.different",
        FieldComparisonMode.Confirmed => "validation.confirmed",
        _ => throw new InvalidOperationException($"Unsupported FieldComparisonMode value '{_mode}'.")
    };

    /// <summary>
    /// Resolves the validation message parameters for the configured mode.
    /// </summary>
    ///
    /// <returns>
    /// The compared field's public name for same and different modes; otherwise, an empty array.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private object?[] GetMessageParameters() => _mode is FieldComparisonMode.Confirmed ? [] : [_compareFieldName];

    /// <summary>
    /// Resolves the confirmation property by case-sensitive matching of
    /// <c>{Name}Confirmation</c> or <c>Confirm{Name}</c>.
    /// </summary>
    ///
    /// <param name="declaredPropertyName">The declared name of the validated property.</param>
    ///
    /// <returns>The confirmation property, with the <c>Confirmation</c> suffix taking precedence.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// Neither <c>{Name}Confirmation</c> nor <c>Confirm{Name}</c> exists on the request type.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static PropertyInfo ResolveConfirmationProperty(string declaredPropertyName)
    {
        Type requestType = typeof(TRequest);

        PropertyInfo? property = requestType.GetProperty($"{declaredPropertyName}Confirmation")
                                 ?? requestType.GetProperty($"Confirm{declaredPropertyName}");

        return property ?? throw new ArgumentOutOfRangeException(
            nameof(declaredPropertyName),
            declaredPropertyName,
            $"'{requestType.Name}' declares neither '{declaredPropertyName}Confirmation' nor 'Confirm{declaredPropertyName}', "
            + "so the confirmation rule has nothing to compare against."
        );
    }
}
