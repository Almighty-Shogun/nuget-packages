using System.Text.Json;
using System.Reflection;
using System.Text.Json.Serialization;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Resolves field names used in validation messages and responses.
/// </summary>
///
/// <remarks>
/// Uses camel case rather than the application's configured JSON naming policy.
/// Custom names must be specified using <see cref="JsonPropertyNameAttribute"/>.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal static class ValidationFieldName
{
    /// <summary>
    /// Resolves a property's validation field name.
    /// </summary>
    ///
    /// <param name="property">The property to resolve.</param>
    ///
    /// <returns>
    /// The explicit JSON property name if specified; otherwise, the camel-cased property name.
    /// </returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static string FromProperty(PropertyInfo property)
        => property.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name ?? FromDeclaredName(property.Name);

    /// <summary>
    /// Converts a declared name using <see cref="JsonNamingPolicy.CamelCase"/>.
    /// </summary>
    ///
    /// <param name="value">The declared name to convert.</param>
    ///
    /// <returns>The camel-cased name, or the original value if null or empty.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static string FromDeclaredName(string value)
        => string.IsNullOrEmpty(value) ? value : JsonNamingPolicy.CamelCase.ConvertName(value);
}
