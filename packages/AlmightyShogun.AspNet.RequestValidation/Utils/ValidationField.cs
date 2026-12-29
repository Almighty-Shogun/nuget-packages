using System.Reflection;
using System.Linq.Expressions;
using System.Text.Json.Serialization;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Represents a request field and provides access to its value.
/// </summary>
///
/// <typeparam name="TRequest">The request type.</typeparam>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class ValidationField<TRequest> where TRequest : class
{
    /// <summary>
    /// Gets the resolved validation field name.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public string Name { get; }

    /// <summary>
    /// The delegate used to read the field value.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly Func<TRequest, object?> _getter;

    /// <summary>
    /// Initializes a field with its resolved name and value getter.
    /// </summary>
    ///
    /// <param name="name">The validation field name.</param>
    /// <param name="getter">The delegate used to read the field value.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private ValidationField(string name, Func<TRequest, object?> getter)
    {
        Name = name;
        _getter = getter;
    }

    /// <summary>
    /// Reads the field value from a request instance.
    /// </summary>
    ///
    /// <param name="request">The request being validated.</param>
    ///
    /// <returns>The current field value.</returns>
    ///
    /// <remarks>
    /// An exception thrown by the property getter propagates unwrapped.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public object? GetValue(TRequest request) => _getter(request);

    /// <summary>
    /// Creates a field from a property expression.
    /// </summary>
    ///
    /// <typeparam name="TProperty">The expression result type.</typeparam>
    /// <param name="expression">The expression identifying the property.</param>
    ///
    /// <returns>The field with its resolved name and compiled getter.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// The expression does not access a property directly on the request parameter.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static ValidationField<TRequest> From<TProperty>(Expression<Func<TRequest, TProperty>> expression)
    {
        string name = ValidationExpression.GetFieldName(expression);

        Func<TRequest, TProperty> getter = expression.Compile();

        return new ValidationField<TRequest>(name, request => getter(request));
    }

    /// <summary>
    /// Creates fields from property expressions.
    /// </summary>
    ///
    /// <param name="expressions">The expressions identifying the properties.</param>
    ///
    /// <returns>The resolved fields in the supplied order.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// An expression does not access a property directly on the request parameter.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static IReadOnlyList<ValidationField<TRequest>> FromMany(params Expression<Func<TRequest, object?>>[] expressions)
        => [.. expressions.Select(From)];

    /// <summary>
    /// Creates fields from property names.
    /// </summary>
    ///
    /// <param name="propertyNames">The property names to resolve.</param>
    ///
    /// <returns>The resolved fields in the supplied order.</returns>
    ///
    /// <exception cref="InvalidOperationException">
    /// A name does not match a public instance property of the request type.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static IReadOnlyList<ValidationField<TRequest>> FromMany(params string[] propertyNames)
        => [.. propertyNames.Select(FromPropertyName)];

    /// <summary>
    /// Creates a field by resolving a property name through reflection.
    /// </summary>
    ///
    /// <param name="propertyName">The declared or serialization property name.</param>
    ///
    /// <returns>The field with its resolved name and reflected getter.</returns>
    ///
    /// <exception cref="InvalidOperationException">
    /// The name does not match a public instance property of the request type.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static ValidationField<TRequest> FromPropertyName(string propertyName)
    {
        PropertyInfo property = ResolveProperty(propertyName);

        return new ValidationField<TRequest>(ValidationFieldName.FromProperty(property), GetValue);

        object? GetValue(TRequest request) => property.GetValue(request, BindingFlags.DoNotWrapExceptions, null, null, null);
    }

    /// <summary>
    /// Joins field names into a comma-separated list for validation messages.
    /// </summary>
    ///
    /// <param name="fields">The fields whose names are joined.</param>
    ///
    /// <returns>The field names separated by a comma and a space.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static string JoinNames(IEnumerable<ValidationField<TRequest>> fields)
        => ValidationDisplay.JoinValues(fields.Select(field => field.Name));

    /// <summary>
    /// Resolves a public instance property by its declared or validation field name.
    /// </summary>
    ///
    /// <param name="propertyName">The property name to resolve.</param>
    ///
    /// <returns>The matching property.</returns>
    ///
    /// <exception cref="InvalidOperationException">
    /// No public instance property matches the supplied name.
    /// </exception>
    ///
    /// <remarks>
    /// Declared names take precedence over resolved field names, including names
    /// specified by <see cref="JsonPropertyNameAttribute"/>.
    /// Both comparisons are case-insensitive.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static PropertyInfo ResolveProperty(string propertyName)
    {
        Type requestType = typeof(TRequest);
        PropertyInfo? property = requestType
            .GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase);

        property ??= Array.Find(
            requestType.GetProperties(BindingFlags.Instance | BindingFlags.Public),
            candidate => string.Equals(ValidationFieldName.FromProperty(candidate), propertyName, StringComparison.OrdinalIgnoreCase)
        );

        return property
               ?? throw new InvalidOperationException($"Validation property '{propertyName}' was not found on '{requestType.Name}'.");
    }
}
