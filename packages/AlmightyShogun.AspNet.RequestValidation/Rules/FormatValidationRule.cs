using System.Text.Json;
using System.Text.RegularExpressions;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Validates text against a predefined format.
/// Null and empty values pass validation.
/// </summary>
///
/// <typeparam name="TRequest">The request type.</typeparam>
/// <typeparam name="TProperty">The property type. Non-empty values must be strings.</typeparam>
/// <param name="mode">The format validation mode.</param>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed partial class FormatValidationRule<TRequest, TProperty>(
    FormatMode mode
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

        bool isValid = mode switch
        {
            FormatMode.Email => IsEmail(value),
            FormatMode.Url => IsUrl(value),
            FormatMode.Json => IsJson(value),
            FormatMode.Uuid => IsUuid(value),
            FormatMode.Ulid => IsUlid(value),
            FormatMode.HexColor => IsHexColor(value),
            FormatMode.MacAddress => IsMacAddress(value),
            _ => throw new InvalidOperationException($"Unsupported FormatMode value '{mode}'.")
        };

        return ValueTask.FromResult(isValid ? ValidationRuleResult.Success() : ValidationRuleResult.Failure(GetMessageKey()));
    }

    /// <summary>
    /// Validates a string using <see cref="ValidationFormat.IsEmail"/>.
    /// </summary>
    ///
    /// <param name="value">The property value.</param>
    ///
    /// <returns><c>true</c> if the value is a valid email address; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsEmail(object? value) => value switch
    {
        string typed => ValidationFormat.IsEmail(typed),
        _ => false
    };

    /// <summary>
    /// Checks whether a value is a valid HTTP or HTTPS URL.
    /// </summary>
    ///
    /// <param name="value">The property value.</param>
    ///
    /// <returns><c>true</c> if the value is a valid URL; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsUrl(object? value) => value switch
    {
        string typed => IsUrlText(typed),
        _ => false
    };

    /// <summary>
    /// Checks whether text is an absolute HTTP or HTTPS URL.
    /// </summary>
    ///
    /// <param name="value">The text to validate.</param>
    ///
    /// <returns><c>true</c> if the text is a valid URL; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsUrlText(string value)
        => !ValidationValue.HasSurroundingWhiteSpace(value) && Uri.TryCreate(value, UriKind.Absolute, out Uri? uri) && IsHttpUri(uri);

    /// <summary>
    /// Checks whether a value is valid JSON text.
    /// </summary>
    ///
    /// <param name="value">The property value.</param>
    ///
    /// <returns><c>true</c> if the value is valid JSON; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsJson(object? value) => value switch
    {
        string typed => IsJsonText(typed),
        _ => false
    };

    /// <summary>
    /// Checks whether text can be parsed as JSON.
    /// </summary>
    ///
    /// <param name="value">The text to validate.</param>
    ///
    /// <returns><c>true</c> if the text is valid JSON; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsJsonText(string value)
    {
        try
        {
            using JsonDocument document = JsonDocument.Parse(value);

            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    /// <summary>
    /// Checks whether a value is a valid UUID.
    /// </summary>
    ///
    /// <param name="value">The property value.</param>
    ///
    /// <returns><c>true</c> if the value is a valid UUID; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsUuid(object? value) => value switch
    {
        string typed => !ValidationValue.HasSurroundingWhiteSpace(typed) && Guid.TryParse(typed, out _),
        _ => false
    };

    /// <summary>
    /// Checks whether a value is a valid ULID.
    /// </summary>
    ///
    /// <param name="value">The property value.</param>
    ///
    /// <returns><c>true</c> if the value is a valid ULID; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsUlid(object? value) => value switch
    {
        string typed => UlidRegex().IsMatch(typed),
        _ => false
    };

    /// <summary>
    /// Checks whether a value is a valid hex color.
    /// </summary>
    ///
    /// <param name="value">The property value.</param>
    ///
    /// <returns><c>true</c> if the value is a valid hex color; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsHexColor(object? value) => value switch
    {
        string typed => HexColorRegex().IsMatch(typed),
        _ => false
    };

    /// <summary>
    /// Checks whether a value is a valid MAC address.
    /// </summary>
    ///
    /// <param name="value">The property value.</param>
    ///
    /// <returns><c>true</c> if the value is a valid MAC address; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsMacAddress(object? value) => value switch
    {
        string typed => MacAddressRegex().IsMatch(typed),
        _ => false
    };

    /// <summary>
    /// Checks whether a URI uses HTTP or HTTPS.
    /// </summary>
    ///
    /// <param name="uri">The URI to validate.</param>
    ///
    /// <returns><c>true</c> if the URI uses HTTP or HTTPS; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsHttpUri(Uri uri) => uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps;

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
        FormatMode.Email => "validation.email",
        FormatMode.Url => "validation.url",
        FormatMode.Json => "validation.json",
        FormatMode.Uuid => "validation.uuid",
        FormatMode.Ulid => "validation.ulid",
        FormatMode.HexColor => "validation.hex-color",
        FormatMode.MacAddress => "validation.mac-address",
        _ => throw new InvalidOperationException($"Unsupported FormatMode value '{mode}'.")
    };

    /// <summary>
    /// Matches 26 case-insensitive Crockford Base32 characters, starting with a digit from 0 to 7.
    /// </summary>
    ///
    /// <returns>The ULID regular expression.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    [GeneratedRegex(@"^[0-7][0-9A-HJKMNP-TV-Z]{25}\z", RegexOptions.IgnoreCase)]
    private static partial Regex UlidRegex();

    /// <summary>
    /// Matches 3-, 4-, 6-, or 8-digit hexadecimal colors with a required leading hash.
    /// </summary>
    ///
    /// <returns>The hex color regular expression.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    [GeneratedRegex(@"^#(?:[0-9a-fA-F]{3}|[0-9a-fA-F]{4}|[0-9a-fA-F]{6}|[0-9a-fA-F]{8})\z")]
    private static partial Regex HexColorRegex();

    /// <summary>
    /// Matches six hexadecimal octets with consistent colon or hyphen separators, or no separators.
    /// </summary>
    ///
    /// <returns>The MAC address regular expression.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    [GeneratedRegex(@"^(?:[0-9a-fA-F]{2}(?<sep>[:-])(?:[0-9a-fA-F]{2}\k<sep>){4}[0-9a-fA-F]{2}|[0-9a-fA-F]{12})\z")]
    private static partial Regex MacAddressRegex();
}
