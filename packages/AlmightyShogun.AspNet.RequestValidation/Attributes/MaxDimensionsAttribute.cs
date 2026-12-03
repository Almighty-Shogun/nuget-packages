using System.Reflection;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Requires an uploaded image not to exceed the specified width and height.
/// Null and empty values pass validation. Use <see cref="RequiredAttribute"/> for mandatory fields.
/// </summary>
/// 
/// <param name="width">The maximum image width in pixels.</param>
/// <param name="height">The maximum image height in pixels.</param>
/// 
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
[AttributeUsage(AttributeTargets.Property)]
public sealed class MaxDimensionsAttribute(int width, int height) : ValidationRuleAttribute
{
    /// <inheritdoc />
    internal override IPropertyValidationRule<TRequest, TProperty> CreateRule<TRequest, TProperty>(PropertyInfo property)
        => new FileConstraintValidationRule<TRequest, TProperty>(
            FileConstraintMode.MaxDimensions,
            dimensionConstraints: new ImageDimensionConstraints(width, height)
        );
}
