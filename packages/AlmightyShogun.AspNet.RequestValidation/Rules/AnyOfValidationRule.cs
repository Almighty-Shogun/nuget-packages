namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Requires at least one alternative rule set to pass validation.
/// </summary>
///
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TProperty">The property type.</typeparam>
/// <param name="ruleSets">The alternative rule sets. An empty list passes validation.</param>
///
/// <remarks>
/// Each rule set must pass all its rules.
/// Individual failures are discarded in favor of a single failure if no alternative passes.
/// Empty values are handled by the individual rules.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class AnyOfValidationRule<TRequest, TProperty>(
    IReadOnlyList<IReadOnlyList<IPropertyValidationRule<TRequest, TProperty>>> ruleSets
) : IPropertyValidationRule<TRequest, TProperty> where TRequest : class
{
    /// <inheritdoc />
    public async ValueTask<ValidationRuleResult> ValidateAsync(
        TRequest request,
        TProperty? value,
        string field,
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken = default
    )
    {
        if (ruleSets.Count is 0)
            return ValidationRuleResult.Success();

        foreach (IReadOnlyList<IPropertyValidationRule<TRequest, TProperty>> ruleSet in ruleSets)
        {
            var isValid = true;

            foreach (IPropertyValidationRule<TRequest, TProperty> rule in ruleSet)
            {
                ValidationRuleResult result = await rule.ValidateAsync(request, value, field, serviceProvider, cancellationToken);

                if (result.IsValid) continue;

                isValid = false;

                break;
            }

            if (isValid)
                return ValidationRuleResult.Success();
        }

        return ValidationRuleResult.Failure("validation.any-of");
    }
}
