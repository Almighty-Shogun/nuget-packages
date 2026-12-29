using System.Text.RegularExpressions;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Validates whether text matches or does not match a regular expression.
/// Match timeouts cause validation to fail. Null and empty values pass validation.
/// </summary>
///
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TProperty">The property type. Non-empty values must be readable as text.</typeparam>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class RegexValidationRule<TRequest, TProperty> : IPropertyValidationRule<TRequest, TProperty> where TRequest : class
{
    /// <summary>
    /// The reusable regular expression, initialized once to avoid reliance on the static cache.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly Regex _regex;

    /// <summary>
    /// Whether a successful match passes or fails validation.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly bool _shouldMatch;

    /// <summary>
    /// The optional pattern description used as a validation message parameter.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly string? _description;

    /// <summary>
    /// Initializes a new instance of the validation rule with a reusable regular expression.
    /// </summary>
    ///
    /// <param name="pattern">The regular expression pattern.</param>
    /// <param name="options">
    /// The regular expression options, passed unchanged. <c>Compiled</c> is not added automatically.
    /// </param>
    /// <param name="shouldMatch">Whether a successful match passes validation.</param>
    /// <param name="description">
    /// An optional human-readable pattern description included in the failure message.
    /// </param>
    /// <param name="matchTimeout">
    /// The match timeout, defaulting to one second. Exceeding it causes validation to fail.
    /// </param>
    ///
    /// <exception cref="ArgumentException">
    /// <paramref name="pattern"/> is invalid, resulting in a <see cref="RegexParseException"/> during initialization.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="options"/> contains invalid <see cref="RegexOptions"/> values, or
    /// <paramref name="matchTimeout"/> is outside the range supported by <see cref="Regex"/>.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RegexValidationRule(
        string pattern,
        RegexOptions options,
        bool shouldMatch,
        string? description = null,
        TimeSpan? matchTimeout = null
    )
    {
        _regex = new Regex(pattern, options, matchTimeout ?? TimeSpan.FromSeconds(1));

        _shouldMatch = shouldMatch;
        _description = description;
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

        if (!ValidationValue.TryGetText(value, out string text))
            return ValueTask.FromResult(Failure());

        bool isMatch;

        try
        {
            isMatch = _regex.IsMatch(text);
        }
        catch (RegexMatchTimeoutException)
        {
            return ValueTask.FromResult(Failure());
        }

        return ValueTask.FromResult(isMatch == _shouldMatch ? ValidationRuleResult.Success() : Failure());
    }

    /// <summary>
    /// Creates a validation failure result, using the <c>.description</c> message key with the description as its parameter when
    /// a description is configured.
    /// </summary>
    ///
    /// <returns>The validation failure result.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private ValidationRuleResult Failure() => _description is null
        ? ValidationRuleResult.Failure(GetMessageKey())
        : ValidationRuleResult.Failure($"{GetMessageKey()}.description", _description);

    /// <summary>
    /// Resolves the validation message key for the configured matching behavior.
    /// </summary>
    ///
    /// <returns>The validation message key.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private string GetMessageKey() => _shouldMatch ? "validation.regex" : "validation.not.regex";
}
