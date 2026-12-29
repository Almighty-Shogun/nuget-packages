using System.Reflection;
using System.Collections.Concurrent;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Describes validation rules using attribute metadata.
/// </summary>
///
/// <remarks>
/// Rules configured through <see cref="Validator{TRequest}"/> are not included.
/// The descriptions may therefore represent only a subset of the enforced rules.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class ValidationRuleDescriber : IValidationRuleDescriber
{
    /// <summary>
    /// The cached rule descriptions keyed by request type.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly ConcurrentDictionary<Type, IReadOnlyDictionary<string, IReadOnlyList<ValidationRuleDescription>>> _descriptions =
        new();

    /// <inheritdoc />
    public IReadOnlyDictionary<string, IReadOnlyList<ValidationRuleDescription>> Describe<TRequest>() where TRequest : class
        => _descriptions.GetOrAdd(typeof(TRequest), BuildDescription);

    /// <summary>
    /// Builds validation rule descriptions for the public properties of a request type.
    /// </summary>
    ///
    /// <param name="requestType">The request type to inspect.</param>
    ///
    /// <returns>A case-insensitive dictionary of rules keyed by client-facing field name.</returns>
    ///
    /// <exception cref="InvalidOperationException">
    /// Multiple rule-bearing properties resolve to the same field name.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static IReadOnlyDictionary<string, IReadOnlyList<ValidationRuleDescription>> BuildDescription(Type requestType)
    {
        Dictionary<string, IReadOnlyList<ValidationRuleDescription>> descriptions = new(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, PropertyInfo> claimants = new(StringComparer.OrdinalIgnoreCase);

        foreach (PropertyInfo property in GetNearestDeclarations(requestType))
        {
            IReadOnlyList<ValidationRuleDescription> rules = DescribeProperty(property);

            if (rules.Count is 0) continue;

            string field = ValidationFieldName.FromProperty(property);

            if (claimants.TryGetValue(field, out PropertyInfo? claimant))
            {
                throw new InvalidOperationException(
                    $"'{requestType.Name}' declares rules on both '{ToQualifiedName(claimant)}' and '{ToQualifiedName(property)}', "
                    + $"which describe as the one field '{field}'. Give one of them a distinct name."
                );
            }

            claimants.Add(field, property);
            descriptions.Add(field, rules);
        }

        return descriptions;
    }

    /// <summary>
    /// Retrieves public instance properties, excluding base declarations hidden by derived properties of the same name.
    /// </summary>
    ///
    /// <param name="requestType">The request type to inspect.</param>
    ///
    /// <returns>The remaining property declarations in reflection order.</returns>
    ///
    /// <remarks>
    /// Attribute metadata from excluded base declarations is collected by
    /// <see cref="GetRuleAttributeData"/>.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static IEnumerable<PropertyInfo> GetNearestDeclarations(Type requestType)
    {
        PropertyInfo[] properties = requestType.GetProperties(BindingFlags.Instance | BindingFlags.Public);

        return properties.Where(property => !properties.Any(other =>
            other.Name == property.Name
            && other.DeclaringType != property.DeclaringType
            && property.DeclaringType?.IsAssignableFrom(other.DeclaringType) is true
        ));
    }

    /// <summary>
    /// Formats a property name with its declaring type.
    /// </summary>
    ///
    /// <param name="property">The property to name.</param>
    ///
    /// <returns>The declaring type and property name separated by a period.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static string ToQualifiedName(PropertyInfo property) => $"{property.DeclaringType?.Name}.{property.Name}";

    /// <summary>
    /// Describes a property's validation attributes, including those collected from base declarations.
    /// </summary>
    ///
    /// <param name="property">The property to inspect.</param>
    ///
    /// <returns>The validation rule descriptions for the property.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static IReadOnlyList<ValidationRuleDescription> DescribeProperty(PropertyInfo property) =>
    [
        .. GetRuleAttributeData(property)
            .Select(attributeData => new ValidationRuleDescription
            {
                Rule = GetRuleName(attributeData.AttributeType),
                Arguments = GetArguments(attributeData)
            })
    ];

    /// <summary>
    /// Collects validation attribute metadata from matching property names throughout the inheritance hierarchy.
    /// </summary>
    ///
    /// <param name="property">The property to inspect.</param>
    ///
    /// <returns>One metadata entry per attribute type, prioritizing the nearest declaration.</returns>
    ///
    /// <remarks>
    /// Attributes are not instantiated. Repeated attributes of the same type are
    /// omitted, including repeatable attributes declared on the same property.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static IEnumerable<CustomAttributeData> GetRuleAttributeData(PropertyInfo property)
    {
        HashSet<Type> declared = [];

        for (Type? type = property.DeclaringType; type is not null; type = type.BaseType)
        {
            PropertyInfo? candidate = type.GetProperty(
                property.Name,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly
            );

            if (candidate is null) continue;

            IEnumerable<CustomAttributeData> assignableAttributes = candidate.GetCustomAttributesData()
                .Where(attribute => typeof(ValidationRuleAttribute).IsAssignableFrom(attribute.AttributeType));

            foreach (CustomAttributeData attributeData in assignableAttributes.Where(attribute => declared.Add(attribute.AttributeType)))
            {
                yield return attributeData;
            }
        }
    }

    /// <summary>
    /// Derives a rule name by removing the attribute type's generic arity and trailing Attribute suffix, if present.
    /// </summary>
    ///
    /// <param name="attributeType">The validation attribute type.</param>
    ///
    /// <returns>The rule name.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static string GetRuleName(Type attributeType)
    {
        const string suffix = "Attribute";

        int arityIndex = attributeType.Name.IndexOf('`', StringComparison.Ordinal);
        string name = arityIndex >= 0 ? attributeType.Name[..arityIndex] : attributeType.Name;

        return name.EndsWith(suffix, StringComparison.Ordinal) ? name[..^suffix.Length] : name;
    }

    /// <summary>
    /// Extracts constructor argument values from attribute metadata.
    /// </summary>
    ///
    /// <param name="attributeData">The attribute metadata.</param>
    ///
    /// <returns>The argument values in constructor order.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static IReadOnlyList<object?> GetArguments(CustomAttributeData attributeData)
        => [.. attributeData.ConstructorArguments.Select(ToArgumentValue)];

    /// <summary>
    /// Converts an attribute metadata argument into its corresponding value.
    /// </summary>
    ///
    /// <param name="argument">The metadata argument.</param>
    ///
    /// <returns>The argument value, with arrays recursively converted and enum types preserved.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static object? ToArgumentValue(CustomAttributeTypedArgument argument)
    {
        if (argument.Value is IReadOnlyCollection<CustomAttributeTypedArgument> elements)
            return elements.Select(ToArgumentValue).ToArray();

        return argument.ArgumentType.IsEnum && argument.Value is not null
            ? Enum.ToObject(argument.ArgumentType, argument.Value)
            : argument.Value;
    }
}
