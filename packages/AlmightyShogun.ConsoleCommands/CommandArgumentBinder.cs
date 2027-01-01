using System.Numerics;
using System.Reflection;
using System.Globalization;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;

namespace AlmightyShogun.ConsoleCommands;

/// <summary>
/// Binds parsed command arguments to handler parameters.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal static class CommandArgumentBinder
{
    /// <summary>
    /// Binds remaining arguments to a <c>params</c> array parameter.
    /// </summary>
    ///
    /// <param name="parameter">The variadic parameter.</param>
    /// <param name="arguments">The remaining arguments.</param>
    /// <param name="value">The bound array value when binding succeeds.</param>
    ///
    /// <returns><c>true</c> when every element was bound successfully; otherwise <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryBindTail(ParameterInfo parameter, string[] arguments, out object? value)
    {
        if (arguments.Length is 0 && parameter.HasDefaultValue)
        {
            value = parameter.DefaultValue;

            return true;
        }

        Type elementType = parameter.ParameterType.GetElementType()!;

        var tail = Array.CreateInstance(elementType, arguments.Length);

        for (var index = 0; index < arguments.Length; index++)
        {
            if (!TryConvert(elementType, arguments[index], out object? element))
            {
                value = null;

                return false;
            }

            tail.SetValue(element, index);
        }

        value = tail;

        return true;
    }

    /// <summary>
    /// Converts one argument to the requested parameter type using invariant culture.
    /// </summary>
    ///
    /// <param name="parameterType">The target parameter type.</param>
    /// <param name="argument">The argument to convert.</param>
    /// <param name="value">The converted value when conversion succeeds.</param>
    ///
    /// <returns><c>true</c> when conversion succeeds; otherwise <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool TryConvert(Type parameterType, string argument, out object? value)
    {
        Type targetType = GetTargetType(parameterType);

        if (targetType.IsEnum)
            return TryParseEnum(argument, targetType, out value);

        TypeCode typeCode = Type.GetTypeCode(targetType);

        if (typeCode is < TypeCode.SByte or > TypeCode.Decimal)
            return TryChangeType(argument, targetType, out value) || TryConvertFromString(argument, targetType, out value);

        value = ParseNumber(argument, typeCode);

        return value is not null;
    }

    /// <summary>
    /// Attempts to parse an argument as a defined value of an enum type, ignoring case.
    /// </summary>
    ///
    /// <param name="argument">The argument to parse.</param>
    /// <param name="enumType">The enum type.</param>
    /// <param name="value">The parsed value when parsing succeeds; otherwise <c>null</c>.</param>
    ///
    /// <returns><c>true</c> if the argument names a defined value; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryParseEnum(string argument, Type enumType, out object? value)
    {
        if (Enum.TryParse(enumType, argument, true, out value) && IsDefinedValue(enumType, value))
            return true;

        value = null;

        return false;
    }

    /// <summary>
    /// Determines whether a value is defined by an enum type or, for a <see cref="FlagsAttribute"/> enum, combines only
    /// defined flags.
    /// </summary>
    ///
    /// <param name="enumType">The enum type.</param>
    /// <param name="value">The parsed enum value.</param>
    ///
    /// <returns><c>true</c> if the value is defined or a non-zero combination of defined flags; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool IsDefinedValue(Type enumType, object value)
    {
        if (Enum.IsDefined(enumType, value))
            return true;

        if (!enumType.IsDefined(typeof(FlagsAttribute), false))
            return false;

        ulong definedBits = Enum
            .GetValuesAsUnderlyingType(enumType)
            .Cast<object>()
            .Aggregate<object, ulong>(0, (current, definedValue) => current | ToBits(definedValue));

        ulong bits = ToBits(value);

        return bits is not 0 && (bits & ~definedBits) is 0;
    }

    /// <summary>
    /// Converts an enum value or its underlying value to its bits, sign-extending signed types.
    /// </summary>
    ///
    /// <param name="value">The enum value or underlying value.</param>
    ///
    /// <returns>The bits of the value.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static ulong ToBits(object value) => Type.GetTypeCode(value.GetType()) switch
    {
        TypeCode.SByte or TypeCode.Int16 or TypeCode.Int32 or TypeCode.Int64 => unchecked((ulong)Convert.ToInt64(value, CultureInfo.InvariantCulture)),
        _ => Convert.ToUInt64(value, CultureInfo.InvariantCulture)
    };

    /// <summary>
    /// Parses an argument as the numeric type of a type code with invariant culture and no group separators.
    /// </summary>
    ///
    /// <param name="argument">The argument to parse.</param>
    /// <param name="typeCode">The numeric type code, from <see cref="TypeCode.SByte"/> to <see cref="TypeCode.Decimal"/>.</param>
    ///
    /// <returns>The parsed number, or <c>null</c> when the argument is not a valid number of that type.</returns>
    ///
    /// <remarks>
    /// Integral types accept <see cref="NumberStyles.Integer"/> and floating-point types <see cref="NumberStyles.Float"/>, so
    /// <c>1,5</c> and <c>1,000</c> are refused.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static object? ParseNumber(string argument, TypeCode typeCode) => typeCode switch
    {
        TypeCode.SByte => Parse<sbyte>(argument, NumberStyles.Integer),
        TypeCode.Byte => Parse<byte>(argument, NumberStyles.Integer),
        TypeCode.Int16 => Parse<short>(argument, NumberStyles.Integer),
        TypeCode.UInt16 => Parse<ushort>(argument, NumberStyles.Integer),
        TypeCode.Int32 => Parse<int>(argument, NumberStyles.Integer),
        TypeCode.UInt32 => Parse<uint>(argument, NumberStyles.Integer),
        TypeCode.Int64 => Parse<long>(argument, NumberStyles.Integer),
        TypeCode.UInt64 => Parse<ulong>(argument, NumberStyles.Integer),
        TypeCode.Single => ParseFloatingPoint<float>(argument),
        TypeCode.Double => ParseFloatingPoint<double>(argument),
        _ => Parse<decimal>(argument, NumberStyles.Float)
    };

    /// <summary>
    /// Parses an argument as a number with invariant culture.
    /// </summary>
    ///
    /// <typeparam name="TNumber">The numeric type.</typeparam>
    /// <param name="argument">The argument to parse.</param>
    /// <param name="styles">The number styles the argument may use.</param>
    ///
    /// <returns>The parsed number, or <c>null</c> when the argument is not a valid number.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static object? Parse<TNumber>(string argument, NumberStyles styles) where TNumber : struct, INumberBase<TNumber>
        => TNumber.TryParse(argument, styles, CultureInfo.InvariantCulture, out TNumber number) ? number : null;

    /// <summary>
    /// Parses an argument as a floating-point number with invariant culture, refusing a number too large for the type.
    /// </summary>
    ///
    /// <typeparam name="TNumber">The floating-point type.</typeparam>
    /// <param name="argument">The argument to parse.</param>
    ///
    /// <returns>The parsed number, or <c>null</c> when the argument is not a valid number or overflows the type.</returns>
    ///
    /// <remarks>
    /// An explicit infinity or NaN symbol, such as <c>Infinity</c>, <c>-Infinity</c> or <c>NaN</c>, still parses.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static object? ParseFloatingPoint<TNumber>(string argument) where TNumber : struct, IFloatingPointIeee754<TNumber>
    {
        if (!TNumber.TryParse(argument, NumberStyles.Float, CultureInfo.InvariantCulture, out TNumber number))
            return null;

        // A number too large for the type parses as infinity. Only an explicit infinity symbol, which has no digit, may.
        return TNumber.IsInfinity(number) && argument.Any(char.IsAsciiDigit) ? null : number;
    }

    /// <summary>
    /// Attempts to convert an argument using
    /// <see cref="Convert.ChangeType(object, Type, IFormatProvider)"/> with invariant culture.
    /// </summary>
    ///
    /// <param name="argument">The argument to convert.</param>
    /// <param name="parameterType">The target type.</param>
    /// <param name="value">The converted value when conversion succeeds; otherwise <c>null</c>.</param>
    ///
    /// <returns><c>true</c> when conversion succeeds; otherwise <c>false</c>.</returns>
    ///
    /// <remarks>
    /// Conversion failures caused by <see cref="InvalidCastException"/>, <see cref="FormatException"/>,
    /// <see cref="OverflowException"/>, or <see cref="ArgumentNullException"/> are treated as unsuccessful conversions.
    /// Other exceptions are allowed to propagate.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool TryChangeType(string argument, Type parameterType, out object? value)
    {
        try
        {
            value = Convert.ChangeType(argument, parameterType, CultureInfo.InvariantCulture);

            return true;
        }
        catch (Exception exception) when (exception is InvalidCastException or FormatException or OverflowException or ArgumentNullException)
        {
            value = null;

            return false;
        }
    }

    /// <summary>
    /// Converts through the type's <see cref="TypeConverter"/>, which is what a type outside <see cref="IConvertible"/>
    /// declares its own string parsing with.
    /// </summary>
    ///
    /// <param name="argument">The argument to convert.</param>
    /// <param name="parameterType">The target type.</param>
    /// <param name="value">The converted value when conversion succeeds.</param>
    ///
    /// <returns><c>true</c> when conversion succeeds; otherwise <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool TryConvertFromString(string argument, Type parameterType, out object? value)
    {
        value = null;

        try
        {
            TypeConverter converter = TypeDescriptor.GetConverter(parameterType);

            if (!converter.CanConvertFrom(typeof(string)))
                return false;

            value = converter.ConvertFromInvariantString(argument);

            return value is not null;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Gets the type an argument is converted to, unwrapping <see cref="Nullable{T}"/>.
    /// </summary>
    ///
    /// <param name="parameterType">The parameter or element type.</param>
    ///
    /// <returns>The underlying type of a nullable value type; otherwise <paramref name="parameterType"/>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static Type GetTargetType(Type parameterType) => Nullable.GetUnderlyingType(parameterType) ?? parameterType;

    /// <summary>
    /// Determines whether a console argument can be converted to a parameter.
    /// </summary>
    ///
    /// <param name="parameter">The handler parameter; a <c>params</c> array is checked by its element type.</param>
    ///
    /// <returns><c>true</c> if <see cref="TryBind"/> can convert an argument to the parameter; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    internal static bool CanBind(ParameterInfo parameter)
    {
        Type parameterType = parameter.IsDefined(typeof(ParamArrayAttribute), false)
            ? parameter.ParameterType.GetElementType()!
            : parameter.ParameterType;

        Type targetType = GetTargetType(parameterType);

        // A TypeCode of Boolean or higher is a primitive, DateTime or string, which TryConvert parses; object takes the string as is.
        if (targetType.IsEnum || targetType == typeof(object) || Type.GetTypeCode(targetType) >= TypeCode.Boolean)
            return true;

        try
        {
            return TypeDescriptor.GetConverter(targetType).CanConvertFrom(typeof(string));
        }
        catch
        {
            // A type whose converter cannot be loaded cannot be bound either.
            return false;
        }
    }

    /// <summary>
    /// Determines whether an argument count can satisfy the supplied parameters.
    /// </summary>
    ///
    /// <param name="parameters">The command parameters, excluding a trailing cancellation token.</param>
    /// <param name="argumentCount">The number of parsed arguments.</param>
    /// <param name="ignoreExtraArguments">Whether surplus arguments are allowed.</param>
    ///
    /// <returns><c>true</c> when the argument count is valid; otherwise <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    internal static bool IsArgumentCountValid(ParameterInfo[] parameters, int argumentCount, bool ignoreExtraArguments)
    {
        int required = GetMinimumArgumentCount(parameters);

        if (!HasVariadicTail(parameters))
            return argumentCount >= required && (ignoreExtraArguments || argumentCount <= parameters.Length);

        return argumentCount >= required;
    }

    /// <summary>
    /// Gets the minimum number of arguments required by the supplied parameters.
    /// </summary>
    ///
    /// <param name="parameters">The command parameters, excluding a trailing cancellation token.</param>
    ///
    /// <returns>The minimum required argument count.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    internal static int GetMinimumArgumentCount(ParameterInfo[] parameters)
    {
        int required = parameters.Count(parameter => !parameter.HasDefaultValue);

        if (!HasVariadicTail(parameters))
            return required;

        return parameters[^1].HasDefaultValue ? required : required - 1;
    }

    /// <summary>
    /// Determines whether the final parameter is a <c>params</c> array.
    /// </summary>
    ///
    /// <param name="parameters">The command parameters.</param>
    ///
    /// <returns><c>true</c> when the final parameter is a <c>params</c> array; otherwise <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    internal static bool HasVariadicTail(ParameterInfo[] parameters)
        => parameters.Length > 0 && parameters[^1].IsDefined(typeof(ParamArrayAttribute), false);

    /// <summary>
    /// Binds parsed arguments to command parameters.
    /// </summary>
    ///
    /// <param name="parameters">The command parameters, excluding a trailing cancellation token.</param>
    /// <param name="arguments">
    /// The parsed command arguments.
    /// </param>
    /// <param name="values">
    /// The bound parameter values when binding succeeds.
    /// </param>
    /// <param name="failure">The parameter that could not be bound when binding fails.</param>
    ///
    /// <returns><c>true</c> when all arguments were bound successfully; otherwise <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    internal static bool TryBind(
        ParameterInfo[] parameters,
        string[] arguments,
        out object?[] values,
        [NotNullWhen(false)] out ArgumentBindingFailure? failure
    )
    {
        values = new object?[parameters.Length];
        failure = null;

        bool hasVariadicTail = HasVariadicTail(parameters);

        for (var index = 0; index < parameters.Length; index++)
        {
            ParameterInfo parameter = parameters[index];

            if (hasVariadicTail && index == parameters.Length - 1)
            {
                string[] tailArguments = index < arguments.Length ? arguments[index..] : [];

                if (!TryBindTail(parameter, tailArguments, out object? tail))
                {
                    failure = new ArgumentBindingFailure(parameter.Name, GetTargetType(parameter.ParameterType.GetElementType()!));

                    values = [];

                    return false;
                }

                values[index] = tail;

                continue;
            }

            if (index >= arguments.Length)
            {
                values[index] = parameter.HasDefaultValue ? parameter.DefaultValue : null;

                continue;
            }

            if (!TryConvert(parameter.ParameterType, arguments[index], out object? value))
            {
                failure = new ArgumentBindingFailure(parameter.Name, GetTargetType(parameter.ParameterType));

                values = [];

                return false;
            }

            values[index] = value;
        }

        return true;
    }
}
