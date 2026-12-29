using System.Reflection;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Requires a password to meet the configured composition requirements, each reported separately.
/// Null and empty values pass validation. Use <see cref="RequiredAttribute"/> for mandatory fields.
/// </summary>
///
/// <param name="letters">Whether to require letters.</param>
/// <param name="mixed">Whether to require uppercase and lowercase letters.</param>
/// <param name="numbers">Whether to require numbers.</param>
/// <param name="symbols">Whether to require punctuation or symbols.</param>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
[AttributeUsage(AttributeTargets.Property)]
public sealed class PasswordAttribute(
    bool letters = true,
    bool mixed = true,
    bool numbers = true,
    bool symbols = true
) : ValidationRuleAttribute
{
    /// <summary>
    /// Not supported, because this attribute can create several rules.
    /// </summary>
    ///
    /// <typeparam name="TRequest">The request type.</typeparam>
    /// <typeparam name="TProperty">The decorated property's type.</typeparam>
    /// <param name="property">The decorated property.</param>
    ///
    /// <returns>Never returns.</returns>
    ///
    /// <exception cref="NotSupportedException">
    /// Always.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    internal override IPropertyValidationRule<TRequest, TProperty> CreateRule<TRequest, TProperty>(PropertyInfo property)
        => throw new NotSupportedException($"{nameof(PasswordAttribute)} creates its rules through {nameof(CreateRules)}.");

    /// <inheritdoc />
    internal override IEnumerable<IPropertyValidationRule<TRequest, TProperty>> CreateRules<TRequest, TProperty>(PropertyInfo property)
    {
        if (letters)
        {
            yield return new PasswordValidationRule<TRequest, TProperty>(PasswordRequirement.Letters);
        }

        if (mixed)
        {
            yield return new PasswordValidationRule<TRequest, TProperty>(PasswordRequirement.Mixed);
        }

        if (numbers)
        {
            yield return new PasswordValidationRule<TRequest, TProperty>(PasswordRequirement.Numbers);
        }

        if (symbols)
        {
            yield return new PasswordValidationRule<TRequest, TProperty>(PasswordRequirement.Symbols);
        }
    }
}
