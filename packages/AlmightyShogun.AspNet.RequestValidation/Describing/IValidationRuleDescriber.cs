namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Describes attribute-based validation rules for client-side validation and rule discovery.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
public interface IValidationRuleDescriber
{
    /// <summary>
    /// Describes the attribute-based validation rules of a request type.
    /// </summary>
    ///
    /// <typeparam name="TRequest">The request type to describe.</typeparam>
    ///
    /// <returns>
    /// The validation rules keyed by client-facing field name.
    /// Properties without attribute rules are omitted.
    /// </returns>
    ///
    /// <exception cref="InvalidOperationException">
    /// Multiple rule-bearing properties resolve to the same field name.
    /// </exception>
    ///
    /// <remarks>
    /// Results are cached per request type. Redeclared properties include inherited
    /// attribute rules. Rules configured through <see cref="Validator{TRequest}"/>
    /// are not included.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    IReadOnlyDictionary<string, IReadOnlyList<ValidationRuleDescription>> Describe<TRequest>() where TRequest : class;
}
