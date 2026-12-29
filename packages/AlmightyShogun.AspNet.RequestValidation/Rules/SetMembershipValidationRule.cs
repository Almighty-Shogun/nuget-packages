namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Validates whether a value belongs to or is excluded from a configured set.
/// Null and empty values pass validation.
/// </summary>
///
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TProperty">The property type, which determines the set type and equality semantics.</typeparam>
///
/// <remarks>
/// <see cref="DateTime"/> values match by UTC instant: local values convert to UTC and unspecified values count as UTC.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class SetMembershipValidationRule<TRequest, TProperty> : IPropertyValidationRule<TRequest, TProperty> where TRequest : class
{
    /// <summary>
    /// Whether set membership passes or fails validation.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly bool _shouldContain;

    /// <summary>
    /// The permitted or forbidden values, excluded from validation failure messages.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly IReadOnlyList<TProperty?> _values;

    /// <summary>
    /// The equality comparer that matches the value against the set.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static readonly IEqualityComparer<TProperty?> _comparer = ValidationDateEqualityComparer.For<TProperty?>();

    /// <summary>
    /// Initializes a new instance of the validation rule with a non-empty set of values.
    /// </summary>
    ///
    /// <param name="values">The permitted or forbidden values. Must contain at least one element.</param>
    /// <param name="shouldContain">Whether the value must belong to the set.</param>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="values"/> is empty.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public SetMembershipValidationRule(IReadOnlyList<TProperty?> values, bool shouldContain)
    {
        _shouldContain = shouldContain;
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

        bool isValid = _values.Contains(value, _comparer) == _shouldContain;

        return ValueTask.FromResult(isValid
            ? ValidationRuleResult.Success()
            : ValidationRuleResult.Failure(_shouldContain ? "validation.in" : "validation.not.in", field));
    }
}
