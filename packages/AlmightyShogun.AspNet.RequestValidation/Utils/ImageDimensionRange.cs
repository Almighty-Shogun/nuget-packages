namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Represents the smallest and the largest width and height of the images in a file.
/// </summary>
///
/// <param name="MinWidth">The smallest image width in pixels.</param>
/// <param name="MinHeight">The smallest image height in pixels.</param>
/// <param name="MaxWidth">The largest image width in pixels.</param>
/// <param name="MaxHeight">The largest image height in pixels.</param>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
internal sealed record ImageDimensionRange(int MinWidth, int MinHeight, int MaxWidth, int MaxHeight)
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ImageDimensionRange"/> record for a file with one image size.
    /// </summary>
    ///
    /// <param name="dimensions">The image dimensions.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public ImageDimensionRange(ImageDimensions dimensions)
        : this(dimensions.Width, dimensions.Height, dimensions.Width, dimensions.Height) { }
}
