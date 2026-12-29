using System.Linq.Expressions;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Defines fluent validation rules for a request type.
/// </summary>
///
/// <typeparam name="TRequest">The request type to validate.</typeparam>
///
/// <remarks>
/// Only one validator per request type may be registered.
/// Validators must have a public parameterless constructor and belong to a scanned assembly.
/// Rules are cached and must not capture request-scoped dependencies.
/// Use conditional rules for request-dependent validation and
/// <see cref="ICustomValidationRule{TRequest, TProperty}"/> for rules requiring services.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
public abstract class Validator<TRequest> where TRequest : class
{
    /// <summary>
    /// The rules collected during rule declaration.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly List<IRequestValidationRule<TRequest>> _rules = [];

    /// <summary>
    /// Declares validation rules using <see cref="RuleFor{TProperty}"/>.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    protected abstract void Rules();

    /// <summary>
    /// Creates a validation rule builder for a request property.
    /// </summary>
    ///
    /// <typeparam name="TProperty">The property type.</typeparam>
    /// <param name="expression">An expression selecting the property to validate.</param>
    ///
    /// <returns>The rule builder for the selected property.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="expression"/> does not select a direct request property.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    protected RuleBuilder<TRequest, TProperty> RuleFor<TProperty>(Expression<Func<TRequest, TProperty>> expression)
    {
        PropertyRule<TRequest, TProperty> propertyRule = new(expression);

        _rules.Add(propertyRule);

        return new RuleBuilder<TRequest, TProperty>(propertyRule);
    }

    /// <summary>
    /// Rebuilds the validation rules and returns a copy of the collected rule list.
    /// </summary>
    ///
    /// <returns>The validation rules in declaration order.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    internal IReadOnlyList<IRequestValidationRule<TRequest>> BuildRules()
    {
        _rules.Clear();

        Rules();

        return [.. _rules];
    }
}
