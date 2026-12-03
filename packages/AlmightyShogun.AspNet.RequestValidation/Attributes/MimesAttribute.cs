using System.Reflection;

namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Requires a file's content type to match a configured MIME type or one resolved from a file extension.
/// Null and empty values pass validation. Use <see cref="RequiredAttribute"/> for mandatory fields.
/// </summary>
/// 
/// <param name="mimes">
/// The allowed MIME types or file extensions.
/// Values containing <c>/</c> are accepted as <c>type/subtype</c> content types.
/// Extensions may include a leading dot. Unrecognized extensions are ignored.
/// </param>
/// 
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
[AttributeUsage(AttributeTargets.Property)]
public sealed class MimesAttribute(params string[] mimes) : ValidationRuleAttribute
{
    /// <inheritdoc />
    internal override IPropertyValidationRule<TRequest, TProperty> CreateRule<TRequest, TProperty>(PropertyInfo property)
        => new FileConstraintValidationRule<TRequest, TProperty>(FileConstraintMode.Mimes, mimes);
}
