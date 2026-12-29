using System.Globalization;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Formats values for validation messages.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal static class ValidationDisplay
{
    /// <summary>
    /// Joins strings into a comma-separated list.
    /// </summary>
    ///
    /// <param name="values">The strings to join.</param>
    ///
    /// <returns>The strings separated by a comma and a space.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static string JoinValues(IEnumerable<string> values) => string.Join(", ", values);

    /// <summary>
    /// Formats and joins values into a comma-separated list.
    /// </summary>
    ///
    /// <param name="values">The values to format and join.</param>
    ///
    /// <returns>The formatted values separated by a comma and a space.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static string JoinDisplayValues(IEnumerable<object?> values) => string.Join(", ", values.Select(ToDisplayValue));

    /// <summary>
    /// Formats a value using invariant culture where supported.
    /// </summary>
    ///
    /// <param name="value">The value to format.</param>
    ///
    /// <returns>The formatted value, or the literal <c>"null"</c> for a null value.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static string ToDisplayValue(object? value)
    {
        if (value is null)
            return "null";

        return value is IFormattable formattable
            ? formattable.ToString(null, CultureInfo.InvariantCulture)
            : value.ToString() ?? string.Empty;
    }
}
