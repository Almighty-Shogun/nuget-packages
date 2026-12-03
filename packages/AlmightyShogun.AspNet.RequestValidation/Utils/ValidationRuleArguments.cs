namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Provides argument validation helpers for rule configuration.
/// </summary>
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal static class ValidationRuleArguments
{
    /// <summary>
    /// Ensures that a collection contains at least one value.
    /// </summary>
    /// <typeparam name="TValue">The value type.</typeparam>
    /// <param name="values">The configured values.</param>
    /// <param name="parameterName">The parameter name used in the exception.</param>
    /// <returns>The original non-empty collection.</returns>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="values"/> is empty.
    /// </exception>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static IReadOnlyList<TValue> RequireAny<TValue>(IReadOnlyList<TValue> values, string parameterName)
        => values.Count > 0
            ? values
            : throw new ArgumentOutOfRangeException(parameterName, "A validation rule comparing against a set needs at least one value.");
}
