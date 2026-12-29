namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Provides fluent file and image validation rules.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
public sealed partial class RuleBuilder<TRequest, TProperty> where TRequest : class
{
    /// <summary>
    /// Requires an uploaded file.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> File()
    {
        _propertyRule.AddRule(new TypeValidationRule<TRequest, TProperty>(TypeMode.File));

        return this;
    }

    /// <summary>
    /// Requires an uploaded file, or every file in a collection, to be non-empty.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <remarks>
    /// A zero-length file fails. Null values and empty collections pass.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Uploaded()
    {
        _propertyRule.AddRule(new FileConstraintValidationRule<TRequest, TProperty>(FileConstraintMode.Uploaded));

        return this;
    }

    /// <summary>
    /// Requires files to have an allowed extension.
    /// </summary>
    ///
    /// <param name="extensions">The allowed file extensions.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="extensions"/> is empty.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Extensions(params string[] extensions)
    {
        _propertyRule.AddRule(new FileConstraintValidationRule<TRequest, TProperty>(FileConstraintMode.Extensions, extensions));

        return this;
    }

    /// <summary>
    /// Requires files to have an allowed content type.
    /// </summary>
    ///
    /// <param name="mimes">The allowed MIME types or file extensions.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="mimes"/> is empty, or an extension has no known MIME type.
    /// </exception>
    ///
    /// <remarks>
    /// Values containing <c>/</c> are treated as MIME types.
    /// Other values are resolved as file extensions.
    /// Validation uses the reported content type rather than file contents.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Mimes(params string[] mimes)
    {
        _propertyRule.AddRule(new FileConstraintValidationRule<TRequest, TProperty>(FileConstraintMode.Mimes, mimes));

        return this;
    }

    /// <summary>
    /// Requires files to have an allowed MIME type.
    /// </summary>
    ///
    /// <param name="mimeTypes">The allowed MIME types.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="mimeTypes"/> is empty.
    /// </exception>
    ///
    /// <remarks>
    /// Validation uses the reported content type rather than file contents.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> MimeTypes(params string[] mimeTypes)
    {
        _propertyRule.AddRule(new FileConstraintValidationRule<TRequest, TProperty>(FileConstraintMode.MimeTypes, mimeTypes));

        return this;
    }

    /// <summary>
    /// Requires files to have a recognized image signature.
    /// </summary>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <remarks>
    /// Does not verify complete image integrity.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Image()
    {
        _propertyRule.AddRule(new FileConstraintValidationRule<TRequest, TProperty>(FileConstraintMode.Image));

        return this;
    }

    /// <summary>
    /// Requires images to match the specified width and height exactly.
    /// </summary>
    ///
    /// <param name="width">The required width in pixels.</param>
    /// <param name="height">The required height in pixels.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> Dimensions(int width, int height)
    {
        _propertyRule.AddRule(new FileConstraintValidationRule<TRequest, TProperty>(
            FileConstraintMode.Dimensions,
            null,
            new ImageDimensionConstraints(width, height)
        ));

        return this;
    }

    /// <summary>
    /// Requires images to meet the specified minimum dimensions.
    /// </summary>
    ///
    /// <param name="width">The minimum width in pixels.</param>
    /// <param name="height">The minimum height in pixels.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> MinDimensions(int width, int height)
    {
        _propertyRule.AddRule(new FileConstraintValidationRule<TRequest, TProperty>(
            FileConstraintMode.MinDimensions,
            null,
            new ImageDimensionConstraints(width, height)
        ));

        return this;
    }

    /// <summary>
    /// Requires images not to exceed the specified maximum dimensions.
    /// </summary>
    ///
    /// <param name="width">The maximum width in pixels.</param>
    /// <param name="height">The maximum height in pixels.</param>
    ///
    /// <returns>The current builder.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public RuleBuilder<TRequest, TProperty> MaxDimensions(int width, int height)
    {
        _propertyRule.AddRule(new FileConstraintValidationRule<TRequest, TProperty>(
            FileConstraintMode.MaxDimensions,
            null,
            new ImageDimensionConstraints(width, height)
        ));

        return this;
    }
}
