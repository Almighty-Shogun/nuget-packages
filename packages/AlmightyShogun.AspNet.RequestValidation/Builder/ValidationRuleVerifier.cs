using System.Reflection;
using AlmightyShogun.Utils;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Verifies that attribute-based validation rules can be constructed.
/// </summary>
/// <remarks>
/// Not invoked automatically by the library. Validation rules are built lazily
/// by <see cref="ValidationRuleCache"/>.
/// </remarks>
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal static class ValidationRuleVerifier
{
    /// <summary>
    /// Constructs and discards attribute-based validation rules for discovered request types.
    /// </summary>
    /// <param name="assemblies">The assemblies to scan.</param>
    /// <remarks>
    /// Skips non-class types, generic type definitions, and types without validation attributes.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// A request type's validation rules could not be constructed during reflective invocation.
    /// </exception>
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public static void Verify(Assembly[] assemblies)
    {
        MethodInfo createRules = typeof(AttributeRuleFactory).GetMethod(nameof(AttributeRuleFactory.CreateRules))!;

        foreach (Type requestType in TypeDiscovery.FindAssignableTypes<object>(assemblies))
        {
            if (!requestType.IsClass || requestType.IsGenericTypeDefinition) continue;

            if (!AttributeRuleFactory.HasRules(requestType)) continue;

            try
            {
                createRules.MakeGenericMethod(requestType).Invoke(null, null);
            }
            catch (TargetInvocationException exception)
            {
                throw new InvalidOperationException(
                    $"The validation rules on '{requestType.Name}' could not be built.",
                    exception.InnerException
                );
            }
        }
    }
}
