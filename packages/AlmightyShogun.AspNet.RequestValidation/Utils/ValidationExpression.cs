using System.Reflection;
using System.Linq.Expressions;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Resolves request properties and validation field names from expressions.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal static class ValidationExpression
{
    /// <summary>
    /// Resolves a direct request property access, unwrapping a single conversion if present.
    /// </summary>
    ///
    /// <typeparam name="TRequest">The request type.</typeparam>
    /// <typeparam name="TProperty">The expression result type.</typeparam>
    /// <param name="expression">The expression identifying the property.</param>
    ///
    /// <returns>The resolved property.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// The expression does not access a property directly on the request parameter.
    /// </exception>
    ///
    /// <remarks>
    /// Nested property accesses, fields, method calls and non-conversion unary operators are not supported.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static PropertyInfo GetProperty<TRequest, TProperty>(Expression<Func<TRequest, TProperty>> expression)
    {
        Expression body = expression.Body is UnaryExpression
        {
            NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked,
            Operand: var operand
        } ? operand : expression.Body;

        bool isRequestMember = body is MemberExpression
        {
            Expression: ParameterExpression parameter
        } && parameter == expression.Parameters[0];

        if (isRequestMember && body is MemberExpression { Member: PropertyInfo property })
            return property;

        throw new ArgumentOutOfRangeException(
            nameof(expression),
            $"Validation rules only support a property read directly off the request, such as request => request.Email. "
            + $"'{expression.Body}' is not one."
        );
    }

    /// <summary>
    /// Resolves the validation field name of a property expression.
    /// </summary>
    ///
    /// <typeparam name="TRequest">The request type.</typeparam>
    /// <typeparam name="TProperty">The expression result type.</typeparam>
    /// <param name="expression">The expression identifying the property.</param>
    ///
    /// <returns>The field name, honoring an explicit serialization name.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// The expression does not access a property directly on the request parameter.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static string GetFieldName<TRequest, TProperty>(Expression<Func<TRequest, TProperty>> expression)
        => ValidationFieldName.FromProperty(GetProperty(expression));
}
