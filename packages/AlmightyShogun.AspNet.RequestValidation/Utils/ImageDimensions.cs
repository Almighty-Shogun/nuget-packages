namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Represents the dimensions of an image.
/// </summary>
///
/// <param name="Width">The image width in pixels.</param>
/// <param name="Height">The image height in pixels.</param>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed record ImageDimensions(int Width, int Height);
