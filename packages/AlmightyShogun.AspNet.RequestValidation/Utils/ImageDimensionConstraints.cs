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
    /// Checks whether every image of the file has the configured width and height.
    /// </summary>
    ///
    /// <param name="dimensions">The smallest and largest image dimensions to validate.</param>
    ///
    /// <returns><c>true</c> if the smallest and the largest dimensions both match exactly; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public bool MatchesExact(ImageDimensionRange dimensions)
    {
        bool hasWidth = dimensions.MinWidth == width && dimensions.MaxWidth == width;
        bool hasHeight = dimensions.MinHeight == height && dimensions.MaxHeight == height;

        return hasWidth && hasHeight;
    }

    /// <summary>
    /// Checks whether the smallest width and height meet the configured minimum.
    /// </summary>
    ///
    /// <param name="dimensions">The smallest and largest image dimensions to validate.</param>
    ///
    /// <returns><c>true</c> if both smallest dimensions meet the minimum; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public bool MatchesMinimum(ImageDimensionRange dimensions) => dimensions.MinWidth >= width && dimensions.MinHeight >= height;

    /// <summary>
    /// Checks whether the largest width and height respect the configured maximum.
    /// </summary>
    ///
    /// <param name="dimensions">The smallest and largest image dimensions to validate.</param>
    ///
    /// <returns><c>true</c> if neither largest dimension exceeds the maximum; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public bool MatchesMaximum(ImageDimensionRange dimensions) => dimensions.MaxWidth <= width && dimensions.MaxHeight <= height;
}
