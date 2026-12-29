using System.Globalization;
using System.ComponentModel;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Provides argument validation and conversion helpers for rule configuration.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal static class ValidationRuleArguments
{
    /// <summary>
    /// Converts a numeric rule argument to <see cref="decimal"/> by its shortest round-trip text, keeping the literal it was written as.
    /// </summary>
    ///
    /// <param name="value">The rule argument.</param>
    ///
    /// <returns>The decimal value of the literal.</returns>
    ///
    /// <exception cref="OverflowException">
    /// <paramref name="value"/> is not finite, exceeds the range of <see cref="decimal"/>, or is non-zero but rounds to zero.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public static decimal ToDecimal(double value)
    {
        if (!double.IsFinite(value))
            throw new OverflowException("A validation rule argument must be a finite number.");

        decimal result = decimal.Parse(value.ToString("R", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture);

        return result is 0m && value is not 0d
            ? throw new OverflowException("A validation rule argument is too small to be represented as a decimal.")
            : result;
    }

    /// <summary>
    /// Ensures that a collection contains at least one value.
    /// </summary>
    ///
    /// <typeparam name="TValue">The value type.</typeparam>
    /// <param name="values">The configured values.</param>
    /// <param name="parameterName">The parameter name used in the exception.</param>
    ///
    /// <returns>The original non-empty collection.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="values"/> is empty.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static IReadOnlyList<TValue> RequireAny<TValue>(IReadOnlyList<TValue> values, string parameterName)
        => values.Count > 0
            ? values
            : throw new ArgumentOutOfRangeException(parameterName, "A validation rule comparing against a set needs at least one value.");

    /// <summary>
    /// Converts configured values to the property type using the invariant culture.
    /// </summary>
    ///
    /// <typeparam name="TProperty">The property type; a nullable value type converts to its underlying type.</typeparam>
    /// <param name="values">The configured values.</param>
    /// <param name="parameterName">The parameter name used in the exception.</param>
    ///
    /// <returns>The converted values, in their original order.</returns>
    ///
    /// <exception cref="ArgumentException">
    /// A value cannot be converted to <typeparamref name="TProperty"/>, or a numeric value would lose precision.
    /// </exception>
    ///
    /// <remarks>
    /// Enum properties accept enum values, member names, and integral values within the range of the underlying type.
    /// Strings convert to types that <see cref="Convert"/> does not support, such as <see cref="Guid"/> or
    /// <see cref="DateOnly"/>, through the type's <see cref="TypeConverter"/>. Strings convert to <see cref="DateTimeOffset"/>
    /// and <see cref="DateTime"/> as UTC when they have no offset, and normalize to UTC, matching the date rules; the server
    /// time zone does not affect the result.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public static TProperty?[] ConvertValues<TProperty>(IReadOnlyList<object?> values, string parameterName)
    {
        TProperty?[] convertedValues = new TProperty?[values.Count];

        for (var i = 0; i < values.Count; i++)
        {
            convertedValues[i] = ConvertValue<TProperty>(values[i], parameterName);
        }

        return convertedValues;
    }

    /// <summary>
    /// Converts a configured value to the property type using the invariant culture.
    /// </summary>
    ///
    /// <typeparam name="TProperty">The property type.</typeparam>
    /// <param name="value">The configured value.</param>
    /// <param name="parameterName">The parameter name used in the exception.</param>
    ///
    /// <returns>The converted value.</returns>
    ///
    /// <exception cref="ArgumentException">
    /// <paramref name="value"/> cannot be converted to <typeparamref name="TProperty"/> without loss.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static TProperty? ConvertValue<TProperty>(object? value, string parameterName)
    {
        if (value is TProperty typedValue)
            return typedValue;

        Type propertyType = typeof(TProperty);
        Type targetType = Nullable.GetUnderlyingType(propertyType) ?? propertyType;

        if (value is null)
        {
            return !propertyType.IsValueType || targetType != propertyType
                ? default
                : throw new ArgumentException($"A null value cannot be converted to '{propertyType}'.", parameterName);
        }

        object? convertedValue;

        try
        {
            convertedValue = targetType.IsEnum ? ConvertToEnum(value, targetType) : ConvertLosslessly(value, targetType);
        }
        catch (Exception exception) when (IsConversionFailure(exception))
        {
            throw new ArgumentException($"The value '{value}' cannot be converted to '{targetType}'.", parameterName, exception);
        }

        return convertedValue is null
            ? throw new ArgumentException($"The value '{value}' cannot be converted to '{targetType}' without loss.", parameterName)
            : (TProperty)convertedValue;

        static bool IsConversionFailure(Exception exception) => exception is InvalidCastException
            or FormatException
            or OverflowException
            or ArgumentException
            or NotSupportedException;
    }

    /// <summary>
    /// Converts a value to an enum from a member name or an integral value.
    /// </summary>
    ///
    /// <param name="value">The non-null value.</param>
    /// <param name="enumType">The enum type.</param>
    ///
    /// <returns>The enum value.</returns>
    ///
    /// <exception cref="ArgumentException">
    /// <paramref name="value"/> is an unknown member name or is not an integral value.
    /// </exception>
    /// <exception cref="InvalidCastException">
    /// <paramref name="value"/> belongs to another enum type.
    /// </exception>
    /// <exception cref="OverflowException">
    /// <paramref name="value"/> is outside the range of the enum's underlying type.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static object ConvertToEnum(object value, Type enumType) => value switch
    {
        string text => Enum.Parse(enumType, text),
        Enum => throw new InvalidCastException($"An enum value cannot be converted to '{enumType}'."),
        byte or sbyte or short or ushort or int or uint or long or ulong or char
            => Enum.ToObject(enumType, Convert.ChangeType(value, Enum.GetUnderlyingType(enumType), CultureInfo.InvariantCulture)),
        _ => throw new ArgumentException($"A value of type '{value.GetType()}' cannot be converted to '{enumType}'.", nameof(value))
    };

    /// <summary>
    /// Converts a value to the target type and checks numeric precision.
    /// </summary>
    ///
    /// <param name="value">The non-null value.</param>
    /// <param name="targetType">The non-nullable target type.</param>
    ///
    /// <returns>The converted value, or <c>null</c> when a numeric value does not round-trip.</returns>
    ///
    /// <exception cref="InvalidCastException">
    /// The conversion is not supported.
    /// </exception>
    /// <exception cref="NotSupportedException">
    /// The target type's converter cannot convert from a string.
    /// </exception>
    /// <exception cref="FormatException">
    /// <paramref name="value"/> is not in a format recognized by the target type, or is date text that starts or ends with
    /// whitespace.
    /// </exception>
    /// <exception cref="OverflowException">
    /// <paramref name="value"/> is outside the range of the target type.
    /// </exception>
    ///
    /// <remarks>
    /// A string targeting <see cref="DateTimeOffset"/> or <see cref="DateTime"/> parses with the invariant culture,
    /// assumes UTC when it has no offset, and normalizes to UTC. Any other string converts through the target type's
    /// <see cref="TypeConverter"/> when <see cref="Convert"/> does not support the target type. A <see cref="double"/> or
    /// <see cref="float"/> converts to <see cref="decimal"/>, and a <see cref="double"/> to <see cref="float"/>, by its shortest
    /// round-trip text; a <see cref="double"/> that holds an exact <see cref="float"/> value also converts to <see cref="float"/>.
    /// Any other value converts with <see cref="Convert.ChangeType(object, Type, IFormatProvider)"/>.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static object? ConvertLosslessly(object value, Type targetType)
    {
        switch (value)
        {
            case string text when targetType == typeof(DateTimeOffset):
                return ValidationDate.ParseTargetDate(text);
            case string text when targetType == typeof(DateTime):
            {
                if (ValidationValue.HasSurroundingWhiteSpace(text))
                    throw new FormatException("A date value must not start or end with whitespace.");

                return DateTime.Parse(text, CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
            }
            case string text when Type.GetTypeCode(targetType) is TypeCode.Object:
                return TypeDescriptor.GetConverter(targetType).ConvertFromInvariantString(text);
            case double or float when targetType == typeof(decimal):
            case double when targetType == typeof(float):
                return ConvertByShortestText(value, targetType);
        }

        object convertedValue = Convert.ChangeType(value, targetType, CultureInfo.InvariantCulture);

        if (value is not (byte or sbyte or short or ushort or int or uint or long or ulong or float or double or decimal))
            return convertedValue;

        object roundTrip = Convert.ChangeType(convertedValue, value.GetType(), CultureInfo.InvariantCulture);

        return roundTrip.Equals(value) ? convertedValue : null;
    }

    /// <summary>
    /// Converts a floating-point value to <see cref="decimal"/> or <see cref="float"/> exactly or through its shortest round-trip text.
    /// </summary>
    ///
    /// <param name="value">The <see cref="double"/> or <see cref="float"/> value.</param>
    /// <param name="targetType">The <see cref="decimal"/> or <see cref="float"/> target type.</param>
    ///
    /// <returns>The converted value, or <c>null</c> when it neither equals <paramref name="value"/> nor parses back to it.</returns>
    ///
    /// <exception cref="FormatException">
    /// <paramref name="value"/> is not finite and the target type is <see cref="decimal"/>.
    /// </exception>
    /// <exception cref="OverflowException">
    /// <paramref name="value"/> is outside the range of <see cref="decimal"/>.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static object? ConvertByShortestText(object value, Type targetType)
    {
        if (value is double number && targetType == typeof(float) && (double)(float)number == number)
            return (float)number;

        var text = Convert.ToString(value, CultureInfo.InvariantCulture)!;

        object convertedValue = targetType == typeof(decimal)
            ? decimal.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture)
            : float.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture);

        var convertedText = Convert.ToString(convertedValue, CultureInfo.InvariantCulture)!;

        object roundTrip = value is float
            ? (object)float.Parse(convertedText, NumberStyles.Float, CultureInfo.InvariantCulture)
            : double.Parse(convertedText, NumberStyles.Float, CultureInfo.InvariantCulture);

        return roundTrip.Equals(value) ? convertedValue : null;
    }
}
