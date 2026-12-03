namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Validates a password against the configured character requirements.
/// Null and empty values pass validation.
/// </summary>
/// 
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TProperty">The property type. Non-empty values must be readable as text.</typeparam>
/// <param name="requirement">The password requirement to validate against.</param>
/// 
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class PasswordValidationRule<TRequest, TProperty>(
    PasswordRequirement requirement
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

        bool isValid = IsValid(text, requirement);

        return ValueTask.FromResult(isValid ? ValidationRuleResult.Success() : ValidationRuleResult.Failure(GetMessageKey()));
    }

    /// <summary>
    /// Determines whether a password satisfies the specified requirement.
    /// </summary>
    /// 
    /// <param name="text">The non-empty password text.</param>
    /// <param name="requirement">The password requirement.</param>
    /// 
    /// <returns><c>true</c> if the requirement is satisfied; otherwise, <c>false</c>.</returns>
    /// 
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsValid(string text, PasswordRequirement requirement) => requirement switch
    {
        PasswordRequirement.Letters => HasLetters(text),
        PasswordRequirement.Mixed => HasMixedCase(text),
        PasswordRequirement.Numbers => HasNumbers(text),
        PasswordRequirement.Symbols => HasSymbols(text),
        PasswordRequirement.Secure => IsSecure(text),
        _ => throw new InvalidOperationException($"Unsupported PasswordRequirement value '{requirement}'.")
    };

    /// <summary>
    /// Resolves the validation message key for the configured requirement.
    /// </summary>
    /// 
    /// <returns>The validation message key.</returns>
    /// 
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private string GetMessageKey() => requirement switch
    {
        PasswordRequirement.Letters => "validation.password.letters",
        PasswordRequirement.Mixed => "validation.password.mixed",
        PasswordRequirement.Numbers => "validation.password.numbers",
        PasswordRequirement.Symbols => "validation.password.symbols",
        PasswordRequirement.Secure => "validation.password.secure",
        _ => throw new InvalidOperationException($"Unsupported PasswordRequirement value '{requirement}'.")
    };

    /// <summary>
    /// Determines whether a password satisfies all built-in character requirements.
    /// </summary>
    /// 
    /// <param name="text">The non-empty password text.</param>
    /// 
    /// <returns><c>true</c> if all requirements are satisfied; otherwise, <c>false</c>.</returns>
    /// 
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsSecure(string text) => HasLetters(text) && HasMixedCase(text) && HasNumbers(text) && HasSymbols(text);

    /// <summary>
    /// Determines whether a password contains at least one letter.
    /// </summary>
    /// 
    /// <param name="text">The non-empty password text.</param>
    /// 
    /// <returns><c>true</c> if a letter is present; otherwise, <c>false</c>.</returns>
    /// 
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool HasLetters(string text) => text.Any(char.IsLetter);

    /// <summary>
    /// Determines whether a password contains both lowercase and uppercase letters.
    /// </summary>
    /// 
    /// <param name="text">The non-empty password text.</param>
    /// 
    /// <returns><c>true</c> if both cases are present; otherwise, <c>false</c>.</returns>
    /// 
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool HasMixedCase(string text) => text.Any(char.IsLower) && text.Any(char.IsUpper);

    /// <summary>
    /// Determines whether a password contains at least one digit.
    /// </summary>
    /// 
    /// <param name="text">The non-empty password text.</param>
    /// 
    /// <returns><c>true</c> if a digit is present; otherwise, <c>false</c>.</returns>
    /// 
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool HasNumbers(string text) => text.Any(char.IsDigit);

    /// <summary>
    /// Determines whether a password contains at least one punctuation or symbol character.
    /// </summary>
    /// 
    /// <param name="text">The non-empty password text.</param>
    /// 
    /// <returns><c>true</c> if punctuation or a symbol is present; otherwise, <c>false</c>.</returns>
    /// 
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool HasSymbols(string text) => text.Any(IsSymbol);

    /// <summary>
    /// Determines whether a character is punctuation or a symbol.
    /// </summary>
    /// 
    /// <param name="character">The character to evaluate.</param>
    /// 
    /// <returns><c>true</c> if the character is punctuation or a symbol; otherwise, <c>false</c>.</returns>
    /// 
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsSymbol(char character) => char.IsPunctuation(character) || char.IsSymbol(character);
}
