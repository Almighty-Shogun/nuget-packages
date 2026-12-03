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
            StringCharacterMode.Alpha => text.All(char.IsLetter),
            StringCharacterMode.AlphaNumeric => text.All(char.IsLetterOrDigit),
            StringCharacterMode.AlphaDash => text.All(IsAlphaDashCharacter),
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
    private static bool IsAlphaDashCharacter(char character) => char.IsLetterOrDigit(character) || character is '-' or '_';

    /// <summary>
    /// Determines whether text contains at least one cased character and no uppercase characters.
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
    /// Requires a cased character to prevent caseless text from satisfying both case rules.
    /// </remarks>
    /// 
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsLowercase(string text) => text.Any(IsCasedCharacter) && !text.Any(char.IsUpper);

    /// <summary>
    /// Determines whether text is uppercase using the same case requirements as <see cref="IsLowercase"/>.
    /// </summary>
    /// 
    /// <param name="text">The text to evaluate.</param>
    /// 
    /// <returns>
    /// <c>true</c> if at least one cased character and no lowercase characters are present; otherwise, <c>false</c>.
    /// </returns>
    /// 
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsUppercase(string text) => text.Any(IsCasedCharacter) && !text.Any(char.IsLower);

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
    private static bool IsCasedCharacter(char character) => char.ToLowerInvariant(character) != char.ToUpperInvariant(character);
}
