using System.Text;
using System.Collections;
using System.Globalization;
using Microsoft.AspNetCore.Http;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Provides value inspection, type checking and conversion helpers for validation.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal static class ValidationValue
{
    /// <summary>
    /// The textual values recognized as accepted.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static readonly string[] _acceptedTexts = ["yes", "on", "1", "true"];

    /// <summary>
    /// The textual values recognized as declined.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static readonly string[] _declinedTexts = ["no", "off", "0", "false"];

    /// <summary>
    /// The number styles of numeric text: an optional leading sign and decimal point, without whitespace or group separators.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private const NumberStyles _numberStyles = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;

    /// <summary>
    /// Checks whether a value is null or empty.
    /// </summary>
    ///
    /// <param name="value">The value to inspect.</param>
    ///
    /// <returns>
    /// <c>true</c> for null, empty strings, zero-length files or empty collections and sequences; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static bool IsEmpty(object? value) => value switch
    {
        null => true,
        string text => text.Length is 0,
        IFormFile file => file.Length is 0,
        ICollection collection => collection.Count is 0,
        IEnumerable sequence => IsEmptySequence(sequence),
        _ => false
    };

    /// <summary>
    /// Determines whether text starts or ends with whitespace, such as a trailing newline.
    /// </summary>
    ///
    /// <param name="text">The text to inspect.</param>
    ///
    /// <returns><c>true</c> if the first or last character is whitespace; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public static bool HasSurroundingWhiteSpace(string text)
        => text.Length > 0 && (char.IsWhiteSpace(text[0]) || char.IsWhiteSpace(text[^1]));

    /// <summary>
    /// Determines whether a value is null, empty or whitespace-only text, and so counts as no value for presence rules.
    /// </summary>
    ///
    /// <param name="value">The value to inspect.</param>
    ///
    /// <returns>
    /// <c>true</c> for every value <see cref="IsEmpty"/> accepts and for whitespace-only strings; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public static bool IsBlank(object? value) => value is string text ? string.IsNullOrWhiteSpace(text) : IsEmpty(value);

    /// <summary>
    /// Checks whether a value is non-null.
    /// </summary>
    ///
    /// <param name="value">The value to inspect.</param>
    ///
    /// <returns><c>true</c> if the value is non-null; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static bool IsPresent(object? value) => value is not null;

    /// <summary>
    /// Checks whether a value represents acceptance.
    /// </summary>
    ///
    /// <param name="value">The value to inspect.</param>
    ///
    /// <returns>
    /// <c>true</c> for boolean <c>true</c>, an accepted textual value
    /// or a numeric value that converts to one; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static bool IsAccepted(object? value) => value switch
    {
        bool boolValue => boolValue,
        string text => IsAcceptedText(text),
        _ => IsDecimalValue(value, 1)
    };

    /// <summary>
    /// Checks whether a value represents rejection.
    /// </summary>
    ///
    /// <param name="value">The value to inspect.</param>
    ///
    /// <returns>
    /// <c>true</c> for boolean <c>false</c>, a declined textual value
    /// or a numeric value that converts to zero; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <remarks>
    /// A value that is not accepted is not necessarily declined.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static bool IsDeclined(object? value) => value switch
    {
        bool boolValue => !boolValue,
        string text => IsDeclinedText(text),
        _ => IsDecimalValue(value, 0)
    };

    /// <summary>
    /// Checks whether a value is a string or null.
    /// </summary>
    ///
    /// <param name="value">The value to inspect.</param>
    ///
    /// <returns><c>true</c> for a string or null; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static bool IsString(object? value) => value is null or string;

    /// <summary>
    /// Extracts a string without converting other value types.
    /// </summary>
    ///
    /// <param name="value">The value to inspect.</param>
    /// <param name="text">The original string, or an empty string on failure.</param>
    ///
    /// <returns><c>true</c> if the value is a string; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static bool TryGetText(object? value, out string text)
    {
        (bool isValid, string resolvedText) = value switch
        {
            string typed => (true, typed),
            _ => (false, string.Empty)
        };

        text = resolvedText;

        return isValid;
    }

    /// <summary>
    /// Checks whether a value satisfies the boolean type constraint.
    /// </summary>
    ///
    /// <param name="value">The value to inspect.</param>
    ///
    /// <returns>
    /// <c>true</c> for booleans, boolean strings without surrounding whitespace, null, empty strings or empty sequences;
    /// otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static bool IsBoolean(object? value) => value switch
    {
        bool => true,
        null => true,
        string { Length: 0 } => true,
        string typed => !HasSurroundingWhiteSpace(typed) && bool.TryParse(typed, out _),
        IEnumerable sequence => IsEmptySequence(sequence),
        _ => false
    };

    /// <summary>
    /// Checks whether a value satisfies the integer type constraint.
    /// </summary>
    ///
    /// <param name="value">The value to inspect.</param>
    ///
    /// <returns>
    /// <c>true</c> for supported integral types, strings parseable as <see cref="long"/> using invariant culture without
    /// whitespace or group separators, null, empty strings or empty sequences; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static bool IsInteger(object? value) => value switch
    {
        null => true,
        string { Length: 0 } => true,
        byte or sbyte or short or ushort or int or uint or long or ulong => true,
        string typed => long.TryParse(typed, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _),
        IEnumerable sequence => IsEmptySequence(sequence),
        _ => false
    };

    /// <summary>
    /// Checks whether a value satisfies the numeric type constraint.
    /// </summary>
    ///
    /// <param name="value">The value to inspect.</param>
    ///
    /// <returns>
    /// <c>true</c> for supported numeric types, strings parseable as decimal using invariant culture without whitespace or
    /// group separators, null, empty strings or empty sequences; otherwise, <c>false</c>.
    /// </returns>
    ///
    /// <remarks>
    /// Finite floating-point values are accepted regardless of magnitude; NaN and infinities fail.
    /// Successful validation does not guarantee conversion to decimal.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static bool IsNumeric(object? value) => value switch
    {
        null => true,
        string { Length: 0 } => true,
        byte or sbyte or short or ushort or int or uint or long or ulong or decimal => true,
        float typed => float.IsFinite(typed),
        double typed => double.IsFinite(typed),
        string typed => decimal.TryParse(typed, _numberStyles, CultureInfo.InvariantCulture, out _),
        IEnumerable sequence => IsEmptySequence(sequence),
        _ => false
    };

    /// <summary>
    /// Attempts to convert a supported numeric value or string to decimal.
    /// </summary>
    ///
    /// <param name="value">The value to convert.</param>
    /// <param name="number">The converted number, or zero on failure.</param>
    ///
    /// <returns><c>true</c> if conversion succeeds; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// Strings are parsed using invariant culture, with an optional leading sign and decimal point and without whitespace or
    /// group separators. Floating-point values convert by their shortest round-trip text and reject NaN, infinities and
    /// values outside the supported decimal range.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static bool TryGetNumber(object? value, out decimal number)
    {
        (bool isValid, decimal resolvedNumber) = value switch
        {
            string typed => decimal.TryParse(typed, _numberStyles, CultureInfo.InvariantCulture, out decimal parsed)
                ? (true, parsed)
                : (false, 0m),
            byte typed => (true, typed),
            sbyte typed => (true, typed),
            short typed => (true, typed),
            ushort typed => (true, typed),
            int typed => (true, typed),
            uint typed => (true, typed),
            long typed => (true, typed),
            ulong typed => (true, typed),
            float typed => TryFromFloatingPoint(typed, typed.ToString("R", CultureInfo.InvariantCulture)),
            double typed => TryFromFloatingPoint(typed, typed.ToString("R", CultureInfo.InvariantCulture)),
            decimal typed => (true, typed),
            _ => (false, 0m)
        };

        number = resolvedNumber;

        return isValid;
    }

    /// <summary>
    /// Checks whether a string or integral value consists entirely of ASCII digits.
    /// </summary>
    ///
    /// <param name="value">The value to inspect.</param>
    /// <param name="text">
    /// The original string, formatted integral value or an empty string for unsupported types.
    /// </param>
    ///
    /// <returns><c>true</c> if the text is non-empty and contains only ASCII digits; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static bool TryGetDigitText(object? value, out string text)
    {
        text = value switch
        {
            string typed => typed,
            byte typed => typed.ToString(CultureInfo.InvariantCulture),
            sbyte typed => typed.ToString(CultureInfo.InvariantCulture),
            short typed => typed.ToString(CultureInfo.InvariantCulture),
            ushort typed => typed.ToString(CultureInfo.InvariantCulture),
            int typed => typed.ToString(CultureInfo.InvariantCulture),
            uint typed => typed.ToString(CultureInfo.InvariantCulture),
            long typed => typed.ToString(CultureInfo.InvariantCulture),
            ulong typed => typed.ToString(CultureInfo.InvariantCulture),
            _ => string.Empty
        };

        return text.Length > 0 && text.All(IsAsciiDigit);
    }

    /// <summary>
    /// Attempts to determine the decimal place count of a numeric value or string.
    /// </summary>
    ///
    /// <param name="value">The value to inspect.</param>
    /// <param name="places">The decimal place count, or zero on failure.</param>
    ///
    /// <returns><c>true</c> if the count can be resolved; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static bool TryGetDecimalPlaces(object? value, out int places) => value switch
    {
        string typed => TryGetTextDecimalPlaces(typed, out places),
        _ => TryGetNumericDecimalPlaces(value, out places)
    };

    /// <summary>
    /// Checks whether a string contains only ASCII characters.
    /// </summary>
    ///
    /// <param name="value">The text to inspect.</param>
    ///
    /// <returns><c>true</c> if the UTF-8 byte count equals the string length; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static bool IsAscii(string value) => Encoding.UTF8.GetByteCount(value) == value.Length;

    /// <summary>
    /// Determines whether a sequence has no elements.
    /// </summary>
    ///
    /// <param name="sequence">The sequence to inspect.</param>
    ///
    /// <returns><c>true</c> if the sequence has no elements; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool IsEmptySequence(IEnumerable sequence)
    {
        IEnumerator enumerator = sequence.GetEnumerator();

        try
        {
            return !enumerator.MoveNext();
        }
        finally
        {
            (enumerator as IDisposable)?.Dispose();
        }
    }

    /// <summary>
    /// Checks whether text matches an accepted value using case-insensitive comparison.
    /// </summary>
    ///
    /// <param name="text">The text to check.</param>
    ///
    /// <returns><c>true</c> if the text is accepted; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsAcceptedText(string text) => _acceptedTexts.Contains(text, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Checks whether text matches a declined value using case-insensitive comparison.
    /// </summary>
    ///
    /// <param name="text">The text to check.</param>
    ///
    /// <returns><c>true</c> if the text is declined; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsDeclinedText(string text) => _declinedTexts.Contains(text, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Converts a value to decimal and compares it with the expected number.
    /// </summary>
    ///
    /// <param name="value">The value to compare.</param>
    /// <param name="expected">The expected decimal value.</param>
    ///
    /// <returns><c>true</c> if conversion succeeds and the numbers match; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsDecimalValue(object? value, decimal expected)
    {
        if (!TryGetNumber(value, out decimal number))
            return false;

        return number == expected;
    }

    /// <summary>
    /// Counts decimal places in numeric text, preserving trailing zeros.
    /// </summary>
    ///
    /// <param name="value">The numeric text to inspect.</param>
    /// <param name="places">The decimal place count, or zero on failure.</param>
    ///
    /// <returns><c>true</c> if the text is valid and its decimal places can be counted; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// Characters following the decimal separator must be ASCII digits.
    /// Valid numeric text without a decimal separator has zero decimal places.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool TryGetTextDecimalPlaces(string value, out int places)
    {
        if (!TryGetNumber(value, out _))
        {
            places = 0;

            return false;
        }

        int separatorIndex = value.IndexOf('.', StringComparison.Ordinal);

        if (separatorIndex < 0)
        {
            places = 0;

            return true;
        }

        string decimals = value[(separatorIndex + 1)..];

        if (!decimals.All(IsAsciiDigit))
        {
            places = 0;

            return false;
        }

        places = decimals.Length;

        return true;
    }

    /// <summary>
    /// Extracts the scale from a decimal's binary representation.
    /// </summary>
    ///
    /// <param name="value">The decimal to inspect.</param>
    /// <param name="places">The stored decimal scale, including trailing zeros.</param>
    ///
    /// <returns>Always <c>true</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool SetDecimalPlaces(decimal value, out int places)
    {
        places = (decimal.GetBits(value)[3] >> 16) & 0x7F;

        return true;
    }

    /// <summary>
    /// Checks whether a character is an ASCII digit.
    /// </summary>
    ///
    /// <param name="character">The character to inspect.</param>
    ///
    /// <returns><c>true</c> for characters from <c>0</c> through <c>9</c>; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool IsAsciiDigit(char character) => character is >= '0' and <= '9';

    /// <summary>
    /// Converts a numeric value to decimal and extracts its scale.
    /// </summary>
    ///
    /// <param name="value">The numeric value to inspect.</param>
    /// <param name="places">The decimal scale, or zero on failure.</param>
    ///
    /// <returns><c>true</c> if conversion succeeds; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool TryGetNumericDecimalPlaces(object? value, out int places) => !TryGetNumber(value, out decimal number)
        ? Fail(out places)
        : SetDecimalPlaces(number, out places);

    /// <summary>
    /// Attempts to convert a finite floating-point value to decimal.
    /// </summary>
    ///
    /// <param name="value">The floating-point value to convert.</param>
    /// <param name="text">The shortest round-trip text of <paramref name="value"/>.</param>
    ///
    /// <returns>
    /// A success flag and the converted decimal, or zero on failure.
    /// </returns>
    ///
    /// <remarks>
    /// Rejects NaN, infinities and magnitudes at or above the exclusive conversion bound.
    /// Digits beyond the precision of <see cref="decimal"/> are rounded.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static (bool IsValid, decimal Number) TryFromFloatingPoint(double value, string text)
    {
        const double maximum = 7.9228162514264337e28;

        if (!double.IsFinite(value) || Math.Abs(value) >= maximum)
            return (false, 0m);

        return decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal number) ? (true, number) : (false, 0m);
    }

    /// <summary>
    /// Resets an output value and reports failure.
    /// </summary>
    ///
    /// <typeparam name="T">The output value type.</typeparam>
    /// <param name="value">The default value for the output type.</param>
    ///
    /// <returns>Always <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool Fail<T>(out T value)
    {
        value = default!;

        return false;
    }
}
