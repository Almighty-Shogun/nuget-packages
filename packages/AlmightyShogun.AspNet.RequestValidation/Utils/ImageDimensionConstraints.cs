namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Defines width and height constraints for image validation.
/// </summary>
///
/// <param name="width">The required width in pixels.</param>
/// <param name="height">The required height in pixels.</param>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class ImageDimensionConstraints(int width, int height)
{
    /// <summary>
    /// Checks whether both dimensions match the configured values.
    /// </summary>
    ///
    /// <param name="dimensions">The image dimensions to validate.</param>
    ///
    /// <returns><c>true</c> if both dimensions match exactly; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public bool MatchesExact(ImageDimensions dimensions) => dimensions.Width == width && dimensions.Height == height;

    /// <summary>
    /// Checks whether both dimensions meet the configured minimum.
    /// </summary>
    ///
    /// <param name="dimensions">The image dimensions to validate.</param>
    ///
    /// <returns><c>true</c> if both dimensions meet the minimum; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public bool MatchesMinimum(ImageDimensions dimensions) => dimensions.Width >= width && dimensions.Height >= height;

    /// <summary>
    /// Checks whether both dimensions respect the configured maximum.
    /// </summary>
    ///
    /// <param name="dimensions">The image dimensions to validate.</param>
    ///
    /// <returns><c>true</c> if neither dimension exceeds the maximum; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public bool MatchesMaximum(ImageDimensions dimensions) => dimensions.Width <= width && dimensions.Height <= height;
}
