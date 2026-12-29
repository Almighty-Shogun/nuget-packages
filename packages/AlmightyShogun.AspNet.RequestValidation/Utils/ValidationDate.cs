using System.Globalization;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Provides date parsing, UTC normalization and formatting helpers for validation.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal static class ValidationDate
{
    /// <summary>
    /// Parsing styles that assume UTC for unspecified offsets and normalize results to UTC.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private const DateTimeStyles _dateStyles = DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal;

    /// <summary>
    /// Converts a supported date type or string to a UTC date.
    /// </summary>
    ///
    /// <param name="value">The value to convert.</param>
    /// <param name="date">The normalized UTC date when successful.</param>
    ///
    /// <returns><c>true</c> if the conversion succeeds; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static bool TryGetDate(object? value, out DateTimeOffset date) => value switch
    {
        DateTimeOffset typed => SetDate(typed.ToUniversalTime(), out date),
        DateTime typed => SetDate(ToDateTimeOffset(typed), out date),
        DateOnly typed => SetDate(new DateTimeOffset(typed.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc)), out date),
        string typed => TryGetDateFromText(typed, out date),
        _ => Fail(out date)
    };

    /// <summary>
    /// Parses a comparison target using the same culture and UTC settings as submitted values.
    /// </summary>
    ///
    /// <param name="value">The target date string.</param>
    ///
    /// <returns>The normalized UTC date.</returns>
    ///
    /// <exception cref="ArgumentNullException">
    /// <paramref name="value"/> is <c>null</c>.
    /// </exception>
    /// <exception cref="FormatException">
    /// <paramref name="value"/> is not a valid date string, or starts or ends with whitespace.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public static DateTimeOffset ParseTargetDate(string value) => ValidationValue.HasSurroundingWhiteSpace(value)
        ? throw new FormatException("A date target must not start or end with whitespace.")
        : DateTimeOffset.Parse(value, CultureInfo.InvariantCulture, _dateStyles);

    /// <summary>
    /// Attempts to parse a string using the specified date format.
    /// </summary>
    ///
    /// <param name="value">The value to parse. Only strings are supported.</param>
    /// <param name="format">The required date format.</param>
    /// <param name="date">The normalized UTC date when successful.</param>
    ///
    /// <returns><c>true</c> if parsing succeeds; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static bool TryGetExactDate(object? value, string format, out DateTimeOffset date) => value switch
    {
        string typed => TryGetExactDateFromText(typed, format, out date),
        _ => Fail(out date)
    };

    /// <summary>
    /// Formats a date in UTC using the round-trip format for validation messages.
    /// </summary>
    ///
    /// <param name="date">The date to format.</param>
    ///
    /// <returns>The formatted UTC date string.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static string ToMessageValue(DateTimeOffset date) => date.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

    /// <summary>
    /// Converts a <see cref="DateTime"/> to a UTC <see cref="DateTimeOffset"/>.
    /// </summary>
    ///
    /// <param name="dateTime">The date to convert.</param>
    ///
    /// <returns>The normalized UTC date.</returns>
    ///
    /// <remarks>
    /// Values with an unspecified kind are treated as UTC.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static DateTimeOffset ToDateTimeOffset(DateTime dateTime) => dateTime.Kind switch
    {
        DateTimeKind.Local => new DateTimeOffset(dateTime.ToUniversalTime()),
        DateTimeKind.Utc => new DateTimeOffset(dateTime),
        _ => new DateTimeOffset(DateTime.SpecifyKind(dateTime, DateTimeKind.Utc))
    };

    /// <summary>
    /// Parses a date string using invariant culture and normalizes it to UTC.
    /// </summary>
    ///
    /// <param name="value">The date string to parse.</param>
    /// <param name="date">The normalized UTC date when successful.</param>
    ///
    /// <returns><c>true</c> if parsing succeeds; otherwise, <c>false</c>, also for text that starts or ends with whitespace.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool TryGetDateFromText(string value, out DateTimeOffset date)
    {
        if (ValidationValue.HasSurroundingWhiteSpace(value))
            return Fail(out date);

        if (DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, _dateStyles, out date))
            return true;

        if (DateTime.TryParse(value, CultureInfo.InvariantCulture, _dateStyles, out DateTime dateTime))
        {
            date = ToDateTimeOffset(dateTime);

            return true;
        }

        date = default;

        return false;
    }

    /// <summary>
    /// Parses a date string using the specified format and invariant culture.
    /// </summary>
    ///
    /// <param name="value">The date string to parse.</param>
    /// <param name="format">The required date format.</param>
    /// <param name="date">The normalized UTC date when successful.</param>
    ///
    /// <returns><c>true</c> if parsing succeeds; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool TryGetExactDateFromText(string value, string format, out DateTimeOffset date)
    {
        if (DateTimeOffset.TryParseExact(value, format, CultureInfo.InvariantCulture, _dateStyles, out date))
            return true;

        if (DateTime.TryParseExact(value, format, CultureInfo.InvariantCulture, _dateStyles, out DateTime dateTime))
        {
            date = ToDateTimeOffset(dateTime);

            return true;
        }

        if (!DateOnly.TryParseExact(value, format, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly dateOnly))
            return false;

        date = new DateTimeOffset(dateOnly.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));

        return true;
    }

    /// <summary>
    /// Assigns the resolved date and reports success.
    /// </summary>
    ///
    /// <param name="value">The resolved date.</param>
    /// <param name="date">The assigned date.</param>
    ///
    /// <returns>Always <c>true</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool SetDate(DateTimeOffset value, out DateTimeOffset date)
    {
        date = value;

        return true;
    }

    /// <summary>
    /// Resets the output date and reports failure.
    /// </summary>
    ///
    /// <param name="date">The default date value.</param>
    ///
    /// <returns>Always <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool Fail(out DateTimeOffset date)
    {
        date = default;

        return false;
    }
}
