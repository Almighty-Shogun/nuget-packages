namespace AlmightyShogun.AspNet.RequestValidation;

/// <summary>
/// Defines file and image validation modes.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal enum FileConstraintMode
{
    /// <summary>
    /// Requires non-empty values to contain uploaded files.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Uploaded,

    /// <summary>
    /// Requires uploaded files to have recognized image signatures.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Image,

    /// <summary>
    /// Requires uploaded files to have allowed file extensions.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Extensions,

    /// <summary>
    /// Requires reported MIME types to match those resolved from configured extensions or MIME types.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Mimes,

    /// <summary>
    /// Requires reported MIME types to match the configured MIME types.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    MimeTypes,

    /// <summary>
    /// Requires uploaded images to match the configured dimensions exactly.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Dimensions,

    /// <summary>
    /// Requires uploaded images to meet the configured minimum dimensions.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    MinDimensions,

    /// <summary>
    /// Requires uploaded images to stay within the configured maximum dimensions.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    MaxDimensions
}
