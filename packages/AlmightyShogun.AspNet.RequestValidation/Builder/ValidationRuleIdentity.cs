using System.Text;
using System.Reflection;
using System.Collections;
using System.Globalization;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Represents a validation rule configuration for deduplication.
/// </summary>
///
/// <param name="Value">The generated identity string.</param>
///
/// <remarks>
/// Rules whose identities cannot be generated are retained during deduplication.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal readonly record struct ValidationRuleIdentity(string Value)
{
    /// <summary>
    /// Attempts to generate an identity for a validation rule.
    /// </summary>
    ///
    /// <param name="rule">The validation rule to inspect.</param>
    /// <param name="identity">The generated identity, valid only on success.</param>
    ///
    /// <returns><c>true</c> if identity generation succeeds; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static bool TryCreate(object rule, out ValidationRuleIdentity identity)
    {
        StringBuilder builder = new();
        HashSet<object> visited = new(ReferenceEqualityComparer.Instance);

        bool isValid = TryAppendValue(builder, rule, visited);

        identity = new ValidationRuleIdentity(builder.ToString());

        return isValid;
    }

    /// <summary>
    /// Attempts to append a value and its runtime type to the identity.
    /// </summary>
    ///
    /// <param name="builder">The identity builder.</param>
    /// <param name="value">The value to append.</param>
    /// <param name="visited">The reference objects on the current recursion path.</param>
    ///
    /// <returns><c>true</c> if the value was appended successfully; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// Returns <c>false</c> for unsupported values or circular references.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool TryAppendValue(StringBuilder builder, object? value, HashSet<object> visited)
    {
        if (value is null)
        {
            builder.Append("null");

            return true;
        }

        Type type = value.GetType();

        AppendLiteral(builder, type.AssemblyQualifiedName!);

        builder.Append(':');

        switch (value)
        {
            case string text:
                AppendLiteral(builder, text);

                return true;
            case Type valueType:
                AppendLiteral(builder, valueType.AssemblyQualifiedName ?? valueType.FullName ?? valueType.Name);

                return true;
        }

        if (type.IsPrimitive || value is decimal or Guid)
        {
            AppendLiteral(builder, Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty);

            return true;
        }

        if (type.IsEnum)
        {
            AppendLiteral(builder, $"{type.FullName}.{value}");

            return true;
        }

        switch (value)
        {
            case DateTime dateTime:
                AppendLiteral(builder, ValidationDate.ToDateTimeOffset(dateTime).ToString("O", CultureInfo.InvariantCulture));

                return true;
            case DateTimeOffset dateTimeOffset:
                AppendLiteral(builder, dateTimeOffset.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));

                return true;
        }

        bool trackReference = !type.IsValueType;

        if (trackReference && !visited.Add(value))
            return false;

        try
        {
            if (value is IEnumerable enumerable)
                return TryAppendEnumerable(builder, enumerable, visited);

            return type.Namespace?.StartsWith("AlmightyShogun.AspNet.RequestValidation", StringComparison.Ordinal) is true
                   && TryAppendObject(builder, value, visited);
        }
        finally
        {
            if (trackReference)
            {
                visited.Remove(value);
            }
        }
    }

    /// <summary>
    /// Attempts to append enumerable values in enumeration order.
    /// </summary>
    ///
    /// <param name="builder">The identity builder.</param>
    /// <param name="values">The enumerable values to append.</param>
    /// <param name="visited">The reference objects on the current recursion path.</param>
    ///
    /// <returns><c>true</c> if all values were appended successfully; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool TryAppendEnumerable(StringBuilder builder, IEnumerable values, HashSet<object> visited)
    {
        builder.Append('[');

        var isFirst = true;

        foreach (object? value in values)
        {
            if (!isFirst)
            {
                builder.Append(',');
            }

            if (!TryAppendValue(builder, value, visited))
                return false;

            isFirst = false;
        }

        builder.Append(']');

        return true;
    }

    /// <summary>
    /// Attempts to append an object's type and selected instance fields.
    /// </summary>
    ///
    /// <param name="builder">The identity builder.</param>
    /// <param name="value">The object to append.</param>
    /// <param name="visited">The reference objects on the current recursion path.</param>
    ///
    /// <returns><c>true</c> if the object was appended successfully; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// Delegate fields are excluded from the identity.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static bool TryAppendObject(StringBuilder builder, object value, HashSet<object> visited)
    {
        Type type = value.GetType();

        builder.Append(type.AssemblyQualifiedName);
        builder.Append('{');

        foreach (FieldInfo field in GetIdentityFields(type))
        {
            if (typeof(Delegate).IsAssignableFrom(field.FieldType)) continue;

            builder.Append(field.Name);
            builder.Append('=');

            if (!TryAppendValue(builder, field.GetValue(value), visited))
                return false;

            builder.Append(';');
        }

        builder.Append('}');

        return true;
    }

    /// <summary>
    /// Retrieves instance fields throughout the type hierarchy.
    /// </summary>
    ///
    /// <param name="type">The type to inspect.</param>
    ///
    /// <returns>Instance fields ordered by declaring type and field name.</returns>
    ///
    /// <remarks>
    /// Includes non-public inherited fields and excludes fields named <c>_normalizedValues</c>.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static IEnumerable<FieldInfo> GetIdentityFields(Type type)
    {
        List<FieldInfo> fields = [];

        for (Type? current = type; current is not null; current = current.BaseType)
        {
            IEnumerable<FieldInfo> fieldInfo = current
                .GetFields( BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                .Where(field => field.Name is not "_normalizedValues");

            fields.AddRange(fieldInfo);
        }

        return fields
            .OrderBy(field => field.DeclaringType?.AssemblyQualifiedName, StringComparer.Ordinal)
            .ThenBy(field => field.Name, StringComparer.Ordinal);
    }

    /// <summary>
    /// Appends a quoted string with backslashes and quotation marks escaped.
    /// </summary>
    ///
    /// <param name="builder">The identity builder.</param>
    /// <param name="value">The literal value to append.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static void AppendLiteral(StringBuilder builder, string value)
    {
        builder.Append('"');
        builder.Append(value.Replace("\\", @"\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal));
        builder.Append('"');
    }
}
