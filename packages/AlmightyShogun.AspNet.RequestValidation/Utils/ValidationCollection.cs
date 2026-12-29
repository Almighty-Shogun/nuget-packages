using System.Reflection;
using System.Collections;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Provides collection inspection and extraction helpers for validation.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal static class ValidationCollection
{
    /// <summary>
    /// Checks whether a value is enumerable, excluding strings.
    /// </summary>
    ///
    /// <param name="value">The value to inspect.</param>
    ///
    /// <returns><c>true</c> if the value is array-like; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static bool IsArrayLike(object? value) => value is IEnumerable and not string;

    /// <summary>
    /// Checks whether a value is an array or implements a list interface.
    /// </summary>
    ///
    /// <param name="value">The value to inspect.</param>
    ///
    /// <returns><c>true</c> if the value is list-like; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static bool IsListLike(object? value) => value is Array or IList || ImplementsGenericList(value);

    /// <summary>
    /// Materializes an enumerable value into a list, excluding strings.
    /// </summary>
    ///
    /// <param name="value">The value to enumerate.</param>
    /// <param name="values">The extracted values, or an empty list on failure.</param>
    ///
    /// <returns><c>true</c> if the value is a supported enumerable; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static bool TryGetValues(object? value, out IReadOnlyList<object?> values)
    {
        (bool isValid, IReadOnlyList<object?> resolvedValues) = value switch
        {
            string => (false, []),
            IEnumerable typed => (true, typed.Cast<object?>().ToArray()),
            _ => (false, [])
        };

        values = resolvedValues;

        return isValid;
    }

    /// <summary>
    /// Extracts dictionary keys as an ordinally compared set of strings.
    /// </summary>
    ///
    /// <param name="value">The dictionary-like value.</param>
    /// <param name="keys">The extracted keys, or an empty set on failure.</param>
    ///
    /// <returns><c>true</c> if the keys were extracted; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static bool TryGetKeys(object? value, out IReadOnlySet<string> keys) => value switch
    {
        IDictionary typed => SetKeys(typed.Keys, out keys),
        _ => TryGetGenericDictionaryKeys(value, out keys)
    };

    /// <summary>
    /// Extracts keys from generic dictionary interfaces using reflection.
    /// </summary>
    ///
    /// <param name="value">The dictionary-like value.</param>
    /// <param name="keys">The extracted keys, or an empty set on failure.</param>
    ///
    /// <returns><c>true</c> if the keys were extracted; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool TryGetGenericDictionaryKeys(object? value, out IReadOnlySet<string> keys)
    {
        Type? dictionaryInterface = value?.GetType()
            .GetInterfaces()
            .FirstOrDefault(type => type.IsGenericType && (type.GetGenericTypeDefinition() == typeof(IDictionary<,>) ||
                                                           type.GetGenericTypeDefinition() == typeof(IReadOnlyDictionary<,>)));

        if (dictionaryInterface is null)
            return Fail(out keys);

        PropertyInfo? keysProperty = dictionaryInterface.GetProperty("Keys");

        object? dictionaryKeys = keysProperty?.GetValue(value, BindingFlags.DoNotWrapExceptions, null, null, null);

        return dictionaryKeys is not IEnumerable enumerableKeys ? Fail(out keys) : SetKeys(enumerableKeys, out keys);
    }

    /// <summary>
    /// Converts dictionary keys to display strings using ordinal comparison.
    /// </summary>
    ///
    /// <param name="values">The dictionary keys to convert.</param>
    /// <param name="keys">The resulting set of strings.</param>
    ///
    /// <returns>Always <c>true</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool SetKeys(IEnumerable values, out IReadOnlySet<string> keys)
    {
        keys = values.Cast<object?>().Select(ValidationDisplay.ToDisplayValue).ToHashSet(StringComparer.Ordinal);

        return true;
    }

    /// <summary>
    /// Initializes an empty key set and reports failure.
    /// </summary>
    ///
    /// <param name="keys">The empty key set.</param>
    ///
    /// <returns>Always <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool Fail(out IReadOnlySet<string> keys)
    {
        keys = new HashSet<string>(StringComparer.Ordinal);

        return false;
    }

    /// <summary>
    /// Checks whether the runtime type implements a generic list interface.
    /// </summary>
    ///
    /// <param name="value">The value to inspect.</param>
    ///
    /// <returns><c>true</c> if a generic list interface is implemented; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool ImplementsGenericList(object? value) => value?.GetType()
        .GetInterfaces()
        .Where(type => type.IsGenericType)
        .Select(type => type.GetGenericTypeDefinition())
        .Any(type => type == typeof(IList<>) || type == typeof(IReadOnlyList<>)) is true;
}
