using System.Text;
using System.Globalization;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Validates text against the configured character class or case requirement.
/// Null and empty values pass validation.
/// </summary>
///
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TProperty">The property type. Non-empty values must be readable as text.</typeparam>
/// <param name="mode">The character or case validation mode.</param>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class StringCharacterValidationRule<TRequest, TProperty>(
    StringCharacterMode mode
) : IPropertyValidationRule<TRequest, TProperty> where TRequest : class
{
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
            return ValueTask.FromResult(ValidationRuleResult.Failure(GetMessageKey()));

        bool isValid = mode switch
        {
            StringCharacterMode.Alpha => text.EnumerateRunes().All(Rune.IsLetter),
            StringCharacterMode.AlphaNumeric => text.EnumerateRunes().All(Rune.IsLetterOrDigit),
            StringCharacterMode.AlphaDash => text.EnumerateRunes().All(IsAlphaDashCharacter),
            StringCharacterMode.Ascii => ValidationValue.IsAscii(text),
            StringCharacterMode.Lowercase => IsLowercase(text),
            StringCharacterMode.Uppercase => IsUppercase(text),
            _ => throw new InvalidOperationException($"Unsupported StringCharacterMode value '{mode}'.")
        };

        return ValueTask.FromResult(isValid ? ValidationRuleResult.Success() : ValidationRuleResult.Failure(GetMessageKey()));
    }

    /// <summary>
    /// Resolves the validation message key for the configured mode.
    /// </summary>
    ///
    /// <returns>The validation message key.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private string GetMessageKey() => mode switch
    {
        StringCharacterMode.Alpha => "validation.alpha",
        StringCharacterMode.AlphaNumeric => "validation.alpha.num",
        StringCharacterMode.AlphaDash => "validation.alpha.dash",
        StringCharacterMode.Ascii => "validation.ascii",
        StringCharacterMode.Lowercase => "validation.lowercase",
        StringCharacterMode.Uppercase => "validation.uppercase",
        _ => throw new InvalidOperationException($"Unsupported StringCharacterMode value '{mode}'.")
    };

    /// <summary>
    /// Determines whether a character is a letter, digit, hyphen, or underscore.
    /// </summary>
    ///
    /// <param name="character">The character to evaluate.</param>
    ///
    /// <returns><c>true</c> if the character is allowed; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsAlphaDashCharacter(Rune character) => Rune.IsLetterOrDigit(character) || character.Value is '-' or '_';

    /// <summary>
    /// Determines whether text contains at least one cased character and no character with an uppercase or titlecase form.
    /// </summary>
    ///
    /// <param name="text">The text to evaluate.</param>
    ///
    /// <returns>
    /// <c>true</c> if the lowercase requirement is satisfied; otherwise, <c>false</c>.
    /// For example, <c>"abc-1"</c> passes, while <c>"123"</c> fails.
    /// </returns>
    ///
    /// <remarks>
    /// Requires a cased character to prevent caseless text from satisfying both case rules; a titlecase character, such as
    /// <c>"ǅ"</c>, satisfies neither.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsLowercase(string text)
        => text.EnumerateRunes().Any(IsCasedCharacter) && text.EnumerateRunes().All(IsLowercaseOrCaseless);

    /// <summary>
    /// Determines whether text is uppercase using the same case requirements as <see cref="IsLowercase"/>.
    /// </summary>
    ///
    /// <param name="text">The text to evaluate.</param>
    ///
    /// <returns>
    /// <c>true</c> if at least one cased character and no character with a lowercase or titlecase form are present; otherwise,
    /// <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsUppercase(string text)
        => text.EnumerateRunes().Any(IsCasedCharacter) && text.EnumerateRunes().All(IsUppercaseOrCaseless);

    /// <summary>
    /// Determines whether a character has distinct uppercase and lowercase forms.
    /// </summary>
    ///
    /// <param name="character">The character to evaluate.</param>
    ///
    /// <returns><c>true</c> if its invariant uppercase and lowercase forms differ; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsCasedCharacter(Rune character) => Rune.ToLowerInvariant(character) != Rune.ToUpperInvariant(character);

    /// <summary>
    /// Determines whether a character is lowercase or caseless by its category and invariant lowercase mapping.
    /// </summary>
    ///
    /// <param name="character">The character to evaluate.</param>
    ///
    /// <returns>
    /// <c>true</c> if the character is not an uppercase or titlecase letter and is its own lowercase form; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool IsLowercaseOrCaseless(Rune character)
        => Rune.GetUnicodeCategory(character) is not (UnicodeCategory.UppercaseLetter or UnicodeCategory.TitlecaseLetter)
           && Rune.ToLowerInvariant(character) == character;

    /// <summary>
    /// Determines whether a character is uppercase or caseless by its category and invariant uppercase mapping.
    /// </summary>
    ///
    /// <param name="character">The character to evaluate.</param>
    ///
    /// <returns>
    /// <c>true</c> if the character is not a lowercase or titlecase letter and is its own uppercase form; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool IsUppercaseOrCaseless(Rune character)
        => Rune.GetUnicodeCategory(character) is not (UnicodeCategory.LowercaseLetter or UnicodeCategory.TitlecaseLetter)
           && Rune.ToUpperInvariant(character) == character;
}
