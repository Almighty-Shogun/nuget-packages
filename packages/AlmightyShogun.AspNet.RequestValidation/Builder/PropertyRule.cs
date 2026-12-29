using System.Reflection;
using System.Linq.Expressions;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Manages and executes validation rules for a request property.
/// </summary>
///
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TProperty">The property type.</typeparam>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class PropertyRule<TRequest, TProperty> : IRequestValidationRule<TRequest> where TRequest : class
{
    /// <summary>
    /// The client-facing field name used to report validation errors.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public string FieldName { get; }

    /// <summary>
    /// The delegate used to retrieve the property value.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly Func<TRequest, TProperty> _getter;

    /// <summary>
    /// The validation rules associated with the property.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly List<IPropertyValidationRule<TRequest, TProperty>> _rules = [];

    /// <summary>
    /// The declared property name used by the confirmation convention.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    internal string DeclaredName { get; }

    /// <summary>
    /// The collected validation rules, exposed for grouped rule composition.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    internal IReadOnlyList<IPropertyValidationRule<TRequest, TProperty>> Rules => _rules;

    /// <summary>
    /// Initializes a property rule from a property expression.
    /// </summary>
    ///
    /// <param name="expression">The property expression to validate.</param>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="expression"/> does not reference a direct property of the request.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public PropertyRule(Expression<Func<TRequest, TProperty>> expression)
        : this(ValidationExpression.GetProperty(expression), expression.Compile()) { }

    /// <summary>
    /// Initializes a property rule using property metadata and a value getter.
    /// </summary>
    ///
    /// <param name="property">The property metadata.</param>
    /// <param name="getter">The property value getter.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private PropertyRule(PropertyInfo property, Func<TRequest, TProperty> getter)
        : this(ValidationFieldName.FromProperty(property), property.Name, getter) { }

    /// <summary>
    /// Initializes a property rule with explicit field and property names.
    /// </summary>
    ///
    /// <param name="fieldName">The client-facing field name.</param>
    /// <param name="declaredName">The declared property name.</param>
    /// <param name="getter">The property value getter.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private PropertyRule(string fieldName, string declaredName, Func<TRequest, TProperty> getter)
    {
        _getter = getter;
        FieldName = fieldName;
        DeclaredName = declaredName;
    }

    /// <summary>
    /// Appends a validation rule to the property.
    /// </summary>
    ///
    /// <param name="rule">The validation rule to add.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public void AddRule(IPropertyValidationRule<TRequest, TProperty> rule) => _rules.Add(rule);

    /// <summary>
    /// Merges the validation rules of another compatible property rule.
    /// </summary>
    ///
    /// <param name="rule">The property rule to merge.</param>
    ///
    /// <returns>
    /// <c>true</c> if the property rule type and case-insensitive field name match;
    /// otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public bool TryMerge(IRequestValidationRule<TRequest> rule)
    {
        if (rule is not PropertyRule<TRequest, TProperty> propertyRule)
            return false;

        if (!FieldName.Equals(propertyRule.FieldName, StringComparison.OrdinalIgnoreCase))
            return false;

        _rules.AddRange(propertyRule._rules);

        return true;
    }

    /// <summary>
    /// Removes duplicate rules and orders the remaining rules by execution priority.
    /// </summary>
    ///
    /// <remarks>
    /// Rules without a generated identity are retained. Relative order within
    /// each priority is preserved.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public void DeduplicateRules()
    {
        HashSet<ValidationRuleIdentity> identities = [];
        List<IPropertyValidationRule<TRequest, TProperty>> rules = [];

        foreach (IPropertyValidationRule<TRequest, TProperty> rule in _rules)
        {
            if (ValidationRuleIdentity.TryCreate(rule, out ValidationRuleIdentity identity) && !identities.Add(identity)) continue;

            rules.Add(rule);
        }

        _rules.Clear();

        AddRulesByPriority(rules, ValidationRulePriority.Required);
        AddRulesByPriority(rules, ValidationRulePriority.Normal);
    }

    /// <inheritdoc />
    public async ValueTask ValidateAsync(
        TRequest request,
        ValidationBag errors,
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken = default
    )
    {
        TProperty value = _getter(request);

        foreach (IPropertyValidationRule<TRequest, TProperty> rule in _rules)
        {
            ValidationRuleResult result = await rule.ValidateAsync(request, value, FieldName, serviceProvider, cancellationToken);

            if (result.IsValid) continue;

            errors.Add(FieldName, result.Key, result.Parameters);

            return;
        }
    }

    /// <summary>
    /// Appends rules matching the specified priority while preserving their relative order.
    /// </summary>
    ///
    /// <param name="rules">The source validation rules.</param>
    /// <param name="priority">The execution priority to select.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private void AddRulesByPriority(List<IPropertyValidationRule<TRequest, TProperty>> rules, ValidationRulePriority priority)
    {
        foreach (IPropertyValidationRule<TRequest, TProperty> rule in rules.Where(rule => rule.Priority == priority))
        {
            _rules.Add(rule);
        }
    }

    /// <summary>
    /// Creates a property rule with a reflection-based value getter.
    /// </summary>
    ///
    /// <param name="property">The property metadata.</param>
    ///
    /// <returns>A property rule containing no validation rules.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    internal static PropertyRule<TRequest, TProperty> FromPropertyInfo(PropertyInfo property)
        => new(property, request => (TProperty)property.GetValue(request, BindingFlags.DoNotWrapExceptions, null, null, null)!);

    /// <summary>
    /// Creates a detached property rule for collecting nested validation rules.
    /// </summary>
    ///
    /// <param name="fieldName">The field name shared by the rule set.</param>
    ///
    /// <returns>An empty property rule with a default-value getter.</returns>
    ///
    /// <remarks>
    /// Intended for rule composition rather than direct property validation.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    internal static PropertyRule<TRequest, TProperty> CreateRuleSet(string fieldName) => new(fieldName, fieldName, _ => default!);
}
