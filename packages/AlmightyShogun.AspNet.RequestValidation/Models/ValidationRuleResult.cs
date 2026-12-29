namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Represents the outcome of a validation rule.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
public sealed record ValidationRuleResult
{
    /// <summary>
    /// The validation message key, empty for a successful result.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public string Key { get; }

    /// <summary>
    /// Indicates whether the validation rule passed.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public bool IsValid { get; }

    /// <summary>
    /// The positional message template arguments, empty for a successful result.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public object?[] Parameters { get; }

    /// <summary>
    /// The shared successful validation result.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static readonly ValidationRuleResult _successful = new(true, string.Empty, []);

    /// <summary>
    /// Initializes a validation rule result.
    /// </summary>
    ///
    /// <param name="isValid">Whether the rule passed.</param>
    /// <param name="key">The validation message key.</param>
    /// <param name="parameters">The positional message template arguments.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private ValidationRuleResult(bool isValid, string key, object?[] parameters)
    {
        IsValid = isValid;
        Key = key;
        Parameters = parameters;
    }

    /// <summary>
    /// Returns a successful validation result.
    /// </summary>
    ///
    /// <returns>The shared successful result.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static ValidationRuleResult Success() => _successful;

    /// <summary>
    /// Creates a failed validation result.
    /// </summary>
    ///
    /// <param name="key">The validation message key.</param>
    /// <param name="parameters">The positional message template arguments.</param>
    ///
    /// <returns>The failed validation result.</returns>
    ///
    /// <remarks>
    /// The message key is stored without validation and resolved during error response creation.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static ValidationRuleResult Failure(string key, params object?[] parameters) => new(false, key, parameters);
}
