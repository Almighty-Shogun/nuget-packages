using System.Collections;
using Microsoft.AspNetCore.Http;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Provides comparable size measurements for files, strings, collections and numeric values.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal static class ValidationSize
{
    /// <summary>
    /// Resolves a comparable size and its corresponding value type.
    /// </summary>
    ///
    /// <param name="value">The value to measure.</param>
    /// <param name="size">The file size in kilobytes, string length, collection count or numeric value.</param>
    /// <param name="type">The measured value type.</param>
    ///
    /// <returns><c>true</c> if the size can be resolved; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static bool TryGetComparableSize(object? value, out decimal size, out ValidationValueType type) => value switch
    {
        IFormFile typed => SetComparableSize(ToKilobytes(typed.Length), ValidationValueType.File, out size, out type),
        string typed => SetComparableSize(typed.Length, ValidationValueType.String, out size, out type),
        ICollection typed => SetComparableSize(typed.Count, ValidationValueType.Array, out size, out type),
        _ => TryGetNumericComparableSize(value, out size, out type)
    };

    /// <summary>
    /// Maps a value type to its validation message key segment.
    /// </summary>
    ///
    /// <param name="type">The measured value type.</param>
    ///
    /// <returns>The corresponding message key segment, defaulting to <c>string</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static string ToMessageType(ValidationValueType type) => type switch
    {
        ValidationValueType.Array => "array",
        ValidationValueType.File => "file",
        ValidationValueType.Numeric => "numeric",
        _ => "string"
    };

    /// <summary>
    /// Assigns the resolved size and value type.
    /// </summary>
    ///
    /// <param name="value">The measured size.</param>
    /// <param name="valueType">The measured value type.</param>
    /// <param name="size">The assigned size.</param>
    /// <param name="type">The assigned value type.</param>
    ///
    /// <returns>Always <c>true</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool SetComparableSize(decimal value, ValidationValueType valueType, out decimal size, out ValidationValueType type)
    {
        size = value;
        type = valueType;

        return true;
    }

    /// <summary>
    /// Attempts to resolve a numeric value as a comparable size.
    /// </summary>
    ///
    /// <param name="value">The value to measure.</param>
    /// <param name="size">The resolved numeric value, or zero on failure.</param>
    /// <param name="type">
    /// <see cref="ValidationValueType.Numeric"/> on success;
    /// otherwise, <see cref="ValidationValueType.String"/>.
    /// </param>
    ///
    /// <returns><c>true</c> if the numeric size can be resolved; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool TryGetNumericComparableSize(object? value, out decimal size, out ValidationValueType type)
    {
        if (TryGetOrderableNumber(value, out decimal number))
            return SetComparableSize(number, ValidationValueType.Numeric, out size, out type);

        size = 0;
        type = ValidationValueType.String;

        return false;
    }

    /// <summary>
    /// Resolves a numeric value for ordering comparisons, clamping unsupported floating-point magnitudes to decimal bounds.
    /// </summary>
    ///
    /// <param name="value">The value to convert.</param>
    /// <param name="number">The resolved number, or zero on failure.</param>
    ///
    /// <returns><c>true</c> if the value can be converted or clamped; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// Supports floating-point infinities but rejects NaN.
    /// Clamped values are unsuitable for exact arithmetic and may affect comparisons at decimal bounds.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool TryGetOrderableNumber(object? value, out decimal number)
    {
        if (ValidationValue.TryGetNumber(value, out number))
            return true;

        double? floatingValue = value switch
        {
            float typed => typed,
            double typed => typed,
            _ => null
        };

        if (floatingValue is not { } floating || double.IsNaN(floating))
        {
            number = 0;

            return false;
        }

        number = floating > 0 ? decimal.MaxValue : decimal.MinValue;

        return true;
    }

    /// <summary>
    /// Converts bytes to kilobytes using 1024 bytes per kilobyte.
    /// </summary>
    ///
    /// <param name="bytes">The size in bytes.</param>
    ///
    /// <returns>The fractional kilobyte value.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static decimal ToKilobytes(long bytes) => bytes / 1024m;
}
