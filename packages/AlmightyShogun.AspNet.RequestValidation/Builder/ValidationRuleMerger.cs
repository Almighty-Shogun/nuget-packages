namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Merges compatible validation rules, removes duplicates, and orders rules by priority.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal static class ValidationRuleMerger
{
    /// <summary>
    /// Merges compatible request validation rules and deduplicates their constraints.
    /// </summary>
    ///
    /// <typeparam name="TRequest">The request type.</typeparam>
    /// <param name="rules">The validation rules to merge.</param>
    ///
    /// <returns>The merged and deduplicated validation rules.</returns>
    ///
    /// <remarks>
    /// Preserves the order of the first occurrence of each merged rule.
    /// Individual rule sets are ordered by priority during deduplication.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static IRequestValidationRule<TRequest>[] Merge<TRequest>(
        IEnumerable<IRequestValidationRule<TRequest>> rules
    ) where TRequest : class
    {
        List<IRequestValidationRule<TRequest>> mergedRules = [];

        foreach (IRequestValidationRule<TRequest> rule in rules)
        {
            if (TryMerge(mergedRules, rule)) continue;

            mergedRules.Add(rule);
        }

        foreach (IRequestValidationRule<TRequest> rule in mergedRules)
        {
            rule.DeduplicateRules();
        }

        return [.. mergedRules];
    }

    /// <summary>
    /// Attempts to merge a rule into the first compatible existing rule.
    /// </summary>
    ///
    /// <typeparam name="TRequest">The request type.</typeparam>
    /// <param name="rules">The existing validation rules.</param>
    /// <param name="rule">The rule to merge.</param>
    ///
    /// <returns><c>true</c> if the rule was merged; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool TryMerge<TRequest>(
        List<IRequestValidationRule<TRequest>> rules,
        IRequestValidationRule<TRequest> rule
    ) where TRequest : class => rules.Any(existingRule => existingRule.TryMerge(rule));
}
