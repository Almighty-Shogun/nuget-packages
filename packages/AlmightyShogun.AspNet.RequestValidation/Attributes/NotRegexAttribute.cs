using System.Reflection;
using System.Text.RegularExpressions;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Requires a value not to match the specified regular expression.
/// Null and empty values pass validation. Use <see cref="RequiredAttribute"/> for mandatory fields.
/// </summary>
///
/// <param name="pattern">The regular expression pattern the value must not match.</param>
/// <param name="options">The regular expression options, applied unchanged.</param>
/// <param name="description">
/// An optional pattern description. When set, the failure uses the <c>.description</c> message key with the description as <c>{0}</c>.
/// </param>
/// <param name="matchTimeoutSeconds">The maximum match duration in seconds before validation fails.</param>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
[AttributeUsage(AttributeTargets.Property)]
public sealed class NotRegexAttribute(
    string pattern,
    RegexOptions options = RegexOptions.None,
    string? description = null,
    double matchTimeoutSeconds = 1
) : ValidationRuleAttribute
{
    /// <inheritdoc />
    internal override IPropertyValidationRule<TRequest, TProperty> CreateRule<TRequest, TProperty>(PropertyInfo property)
        => new RegexValidationRule<TRequest, TProperty>(
            pattern,
            options,
            false,
            description,
            TimeSpan.FromSeconds(matchTimeoutSeconds)
        );
}
